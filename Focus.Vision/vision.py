"""Local YuNet observations. The worker output is a fixed vocabulary of coarse codes."""

import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import sys
import threading
import time

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
MODEL = HERE / "models" / "face_detection_yunet_2023mar.onnx"
MANIFEST = HERE / "model.json"
CALIBRATION = HERE / "calibration.local.json"
FACE_TEMPLATE = np.array([[-31, -25, 22], [31, -25, 22], [0, 0, 0],
                          [-24, 26, 18], [24, 26, 18]], dtype=np.float64)


def orientation(angles, neutral=(0, 0, 0)):
    yaw, pitch, roll = (value - center for value, center in zip(angles, neutral))
    if not all(math.isfinite(value) for value in (yaw, pitch, roll)) or abs(roll) > 27:
        return "UNKNOWN"
    if abs(yaw) >= 24 and abs(yaw) >= abs(pitch):
        return "TURNED_LEFT" if yaw < 0 else "TURNED_RIGHT"
    if abs(pitch) >= 24:
        return "LOOKING_UP_ESTIMATE" if pitch > 0 else "LOOKING_DOWN_ESTIMATE"
    if abs(yaw) <= 14 and abs(pitch) <= 14:
        return "SCREEN_FACING_ESTIMATE"
    return "UNKNOWN"


def pose(points, width, height):
    points = np.asarray(points, dtype=np.float64).reshape(5, 2)
    eye_span = np.linalg.norm(points[1] - points[0])
    if not np.isfinite(points).all() or eye_span < 16:
        return None
    focal = max(width, height)
    camera = np.array([[focal, 0, width / 2], [0, focal, height / 2], [0, 0, 1]], dtype=np.float64)
    success, rotation, translation = cv2.solvePnP(
        FACE_TEMPLATE, points, camera, None, flags=cv2.SOLVEPNP_EPNP)
    if not success:
        return None
    rotation, translation = cv2.solvePnPRefineLM(FACE_TEMPLATE, points, camera, None, rotation, translation)
    if translation[2, 0] <= 0:
        return None
    projected, _ = cv2.projectPoints(FACE_TEMPLATE, rotation, translation, camera, None)
    error = np.linalg.norm(projected.reshape(5, 2) - points, axis=1).mean() / eye_span
    if not np.isfinite(error) or error > .12:
        return None
    matrix = cv2.Rodrigues(rotation)[0]
    pitch, yaw, roll = cv2.RQDecomp3x3(matrix)[0]
    return (yaw, pitch, roll) if max(abs(yaw), abs(pitch), abs(roll)) < 85 else None


def pupil_offset(gray, eye, axis, span):
    """Find a dark iris-sized region in an eye-aligned patch, in units of eye separation."""
    if span < 60:
        return None
    normal = np.array([-axis[1], axis[0]])
    transform = np.column_stack((axis * span / 100, normal * span / 100,
                                eye - span * (.26 * axis + .15 * normal)))
    patch = cv2.warpAffine(gray, transform, (53, 31), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP)
    if patch.mean() < 45:
        return None
    y, x = np.indices(patch.shape)
    aperture = ((x - 26) / 23) ** 2 + ((y - 15) / 11) ** 2 <= 1
    values = patch[aperture]
    dark, bright = np.percentile(values, [10, 85])
    if bright - dark < 35:
        return None
    mask = (aperture & (patch < dark + .30 * (bright - dark))).astype(np.uint8)
    count, _, stats, centers = cv2.connectedComponentsWithStats(mask)
    if count < 2:
        return None
    largest = 1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])
    _, _, width, height, area = stats[largest]
    cx, cy = centers[largest]
    if not (45 <= area <= 310 and .55 <= width / height <= 2.0 and abs(cy - 15) < 8):
        return None
    if area < .6 * mask.sum():
        return None
    return np.array([cx - 26, cy - 15]) / 100


class GazeTracker:
    """A session-only relative estimate. Never export eye features or a calibration image."""
    def __init__(self, ready_at=0):
        self.ready_at = ready_at
        self.samples = []
        self.center = None
        self.head = None
        self.previous = None
        self.since = 0

    def observe(self, frame, points, angles, now):
        if now < self.ready_at:
            return "K"
        offsets = None
        if points is not None and angles is not None:
            landmarks = np.asarray(points, dtype=np.float64).reshape(5, 2)
            eyes = landmarks[:2]
            delta = eyes[1] - eyes[0]
            span = np.linalg.norm(delta)
            if span >= 60 and delta[0] > 0 and abs(delta[1]) < span * .35:
                gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
                offsets = [pupil_offset(gray, eye, delta / span, span) for eye in eyes]
                if all(value is not None for value in offsets):
                    # YuNet's eye centers can follow the pupil. Anchor vertical movement to
                    # the mouth midpoint, projected onto the normal of the mouth line.
                    mouth = landmarks[4] - landmarks[3]
                    mouth_span = np.linalg.norm(mouth)
                    if mouth_span < span * .5:
                        return self.classify(None, None, now)
                    normal = np.array([-mouth[1], mouth[0]]) / mouth_span
                    anchor = (eyes.mean(axis=0) - landmarks[3:].mean(axis=0)) @ normal
                    for offset in offsets:
                        offset[1] = (offset[1] * span + anchor) / mouth_span
        return self.classify(offsets, angles, now)

    def classify(self, offsets, angles, now):
        if offsets is None or any(value is None for value in offsets):
            self.samples.clear()
            self.previous = None
            return "?" if self.center is not None else "K"
        offsets = np.asarray(offsets)
        if self.center is None:
            self.samples.append((offsets, angles))
            if len(self.samples) < 10:
                return "K"
            observations, heads = zip(*self.samples)
            if np.max(np.std(observations, axis=0)) > .022 or np.max(np.std(heads, axis=0)) > 5:
                self.samples.pop(0)
                return "K"
            self.center = np.median(observations, axis=0)
            self.head = np.median(heads, axis=0)
            self.samples.clear()
        shift = offsets - self.center
        x, y = shift.mean(axis=0)
        if np.max(np.abs(angles - self.head)) > 10 or np.max(np.abs(shift[0] - shift[1])) > .055:
            direction = "?"
        elif abs(x) > .055 and abs(x) > abs(y) * 1.4:
            # DirectShow frames are unmirrored. Image right is the user's left.
            direction = "L" if x > 0 else "R"
        elif abs(y) > .045 and abs(y) > abs(x) * 1.4:
            direction = "D" if y > 0 else "U"
        elif abs(x) < .035 and abs(y) < .018:
            direction = "C"
        else:
            direction = "?"
        if direction != self.previous:
            self.since = now
            self.previous = direction
        return direction if now - self.since >= .35 else "?"


class Detector:
    def __init__(self, model=MODEL):
        expected = json.loads(MANIFEST.read_text(encoding="utf-8"))["sha256"]
        with model.open("rb") as contents:
            if hashlib.file_digest(contents, "sha256").hexdigest() != expected:
                raise ValueError("Unexpected YuNet model digest")
        cv2.setNumThreads(1)
        self.model = cv2.FaceDetectorYN.create(str(model), "", (320, 240), .60, .30, 16,
                                               cv2.dnn.DNN_BACKEND_OPENCV, cv2.dnn.DNN_TARGET_CPU)

    def observe(self, frame, gaze=None):
        original = frame
        height, width = frame.shape[:2]
        if width > 320:
            frame = cv2.resize(frame, (320, max(1, round(height * 320 / width))), interpolation=cv2.INTER_AREA)
        height, width = frame.shape[:2]
        gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
        faces = None
        result = ("UNKNOWN", None)
        if usable(gray):
            self.model.setInputSize((width, height))
            _, faces = self.model.detect(frame)
            result = observation(faces, width, height)
        if gaze is None:
            return result
        points = None
        if result[0] == "PRESENT":
            scale = np.array([original.shape[1] / width, original.shape[0] / height])
            points = faces[0, 4:14].reshape(5, 2) * scale
        return result, gaze.observe(original, points, result[1], time.monotonic())


def usable(gray):
    return 35 <= float(gray.mean()) <= 220 and float(gray.std()) >= 14


def observation(faces, width, height):
    if faces is None or len(faces) == 0:
        return "NOT_DETECTED", None
    if len(faces) != 1 or faces[0, 14] < .85 or min(faces[0, 2:4]) < 40:
        return "UNKNOWN", None
    return "PRESENT", pose(faces[0, 4:14], width, height)


def read_calibration(path, index):
    if not path.is_file() or path.stat().st_size > 512:
        return None
    try:
        saved = json.loads(path.read_text(encoding="utf-8"))
        angles = tuple(float(value) for value in saved["neutral"])
        if saved["device"] == index and len(angles) == 3 and all(abs(value) <= 35 for value in angles):
            return angles
    except (OSError, KeyError, ValueError, TypeError):
        return None
    return None


def coarse(presence, angles, neutral):
    if presence == "NOT_DETECTED":
        return "N"
    if presence != "PRESENT":
        return "U"
    # A head facing an uncalibrated camera is not evidence of facing the screen.
    if angles is None or neutral is None:
        return "P"
    head = orientation(angles, neutral)
    return "F" if head == "SCREEN_FACING_ESTIMATE" else "P" if head == "UNKNOWN" else "A"


def open_camera(index, gaze=False):
    camera = cv2.VideoCapture(index, cv2.CAP_DSHOW if sys.platform == "win32" else cv2.CAP_ANY)
    if camera.isOpened():
        camera.set(cv2.CAP_PROP_FRAME_WIDTH, 640 if gaze else 320)
        camera.set(cv2.CAP_PROP_FRAME_HEIGHT, 480 if gaze else 240)
    return camera


def emit(code):
    print(code, flush=True)


def run_capture(camera, detector, calibration, fps, stopped, send=emit, gaze=None):
    try:
        while not stopped.is_set() and camera.isOpened():
            began = time.monotonic()
            ok, frame = camera.read()
            if not ok or frame is None or stopped.is_set():
                return
            if gaze is None:
                code = coarse(*detector.observe(frame), calibration)
            else:
                result, direction = detector.observe(frame, gaze)
                code = coarse(*result, calibration)
                if code in "PFA":
                    code += direction
            del frame
            send(code)
            stopped.wait(max(0.0, 1 / fps - (time.monotonic() - began)))
    finally:
        camera.release()


def worker(index, fps, gaze=False):
    detector = Detector()
    calibration = read_calibration(CALIBRATION, index)
    stopped = threading.Event()
    disposed = threading.Event()
    pulse = [time.monotonic()]

    def read_lease():
        while sys.stdin.readline(16) == "KEEP\n":
            pulse[0] = time.monotonic()
        stopped.set()

    def enforce_lease():
        while not stopped.wait(.25) and time.monotonic() - pulse[0] < 2.75:
            pass
        stopped.set()
        if not disposed.wait(.8):
            # Native camera calls may block. Windows releases process-owned handles on exit.
            os._exit(0)

    threading.Thread(target=read_lease, daemon=True).start()
    threading.Thread(target=enforce_lease, daemon=True).start()
    try:
        while not stopped.is_set():
            run_capture(open_camera(index, gaze), detector, calibration, fps, stopped,
                        gaze=GazeTracker(time.monotonic() + 1.5) if gaze else None)
            if not stopped.is_set():
                emit("X")
                stopped.wait(2)
    finally:
        disposed.set()


def calibrate(index):
    detector = Detector()
    camera = open_camera(index)
    angles = []
    print("Camera active for calibration. Look at your usual screen position.")
    try:
        for _ in range(35):
            ok, frame = camera.read()
            if not ok:
                break
            presence, result = detector.observe(frame)
            if presence == "PRESENT" and result is not None:
                angles.append(result)
            time.sleep(.18)
    finally:
        camera.release()
    median = np.median(angles, axis=0) if len(angles) >= 15 else None
    if median is None or np.max(np.abs(median)) > 35 or np.max(np.std(angles, axis=0)) > 8:
        print("Calibration failed. Use one face with stable lighting and a steady posture.")
        return 1
    neutral = [int(round(value / 5) * 5) for value in median]
    temp = CALIBRATION.with_suffix(".tmp")
    temp.write_text(json.dumps({"device": index, "neutral": neutral}), encoding="utf-8")
    temp.replace(CALIBRATION)
    print("Coarse neutral angle offsets saved locally.")
    return 0


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["worker", "list", "calibrate", "clear-calibration"])
    parser.add_argument("--camera", type=int, choices=range(0, 16), default=0)
    parser.add_argument("--fps", type=int, choices=range(1, 11), default=5)
    parser.add_argument("--gaze", action="store_true", help="Experimental local eye direction in worker mode")
    args = parser.parse_args()
    try:
        if args.mode == "worker":
            # Only the Agent's redirected private subprocess pipes are supported.
            if sys.stdin.isatty() or sys.stdout.isatty() or sys.stdin.readline(32).strip() != "START_SESSION":
                return 2
            sys.stdout.reconfigure(newline="\n")
            worker(args.camera, args.fps, args.gaze)
        elif args.mode == "clear-calibration":
            CALIBRATION.unlink(missing_ok=True)
        elif args.mode == "list":
            if not sys.stdin.isatty() or input("Type PROBE to briefly open local camera devices: ") != "PROBE":
                return 2
            for index in range(6):
                camera = open_camera(index)
                try:
                    if camera.isOpened():
                        print(f"Available index: {index}")
                finally:
                    camera.release()
        elif sys.stdin.isatty() and input("Type CALIBRATE to enable the camera temporarily: ") == "CALIBRATE":
            return calibrate(args.camera)
        else:
            return 2
    except (OSError, ValueError, cv2.error):
        print("Vision initialization or camera processing failed.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
