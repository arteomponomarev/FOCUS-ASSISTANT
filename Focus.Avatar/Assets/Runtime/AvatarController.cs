using System;
using Focus.Avatar.Animation;
using Focus.Avatar.Protocol;
using UnityEngine;

namespace Focus.Avatar
{
    [DisallowMultipleComponent]
    public sealed class AvatarController : MonoBehaviour
    {
        private WindowsOverlay overlay;
        private SessionController session;
        private AvatarView view;
        private Uri dashboard;
        private readonly AvatarAnimator animator = new AvatarAnimator();
        private AvatarPose pose;
        private AvatarMood mood;
        private bool settings;
        private bool reduceMotion;
        private bool systemMotion;
        private float nextMotionCheck;
        private const string ReduceMotionKey = "avatar.reduceMotion";
        private const string LayoutKey = "avatar.layout", XKey = "avatar.x", YKey = "avatar.y", TopmostKey = "avatar.topmost";
        private AvatarLayout layout;
        private int showRequest;
        private bool alwaysOnTop;
        private bool rememberPresentation = true;
        private bool manuallyHidden;

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 30;
            var args = Environment.GetCommandLineArgs();
            Guid.TryParse(Argument(args, "-focus-session"), out var id);
            dashboard = DashboardOrigin(Argument(args, "-focus-dashboard") ?? "http://127.0.0.1:5173/");
            session = new SessionController(id, Array.IndexOf(args, "-focus-desktop") >= 0,
                AvatarConnection.ExchangeAsync, JsonUtility.FromJson<AvatarMessage>);
            overlay = new WindowsOverlay();
            view = new AvatarView();
            layout = (AvatarLayout)Mathf.Clamp(PlayerPrefs.GetInt(LayoutKey, (int)AvatarLayout.Compact), 0, 2);
            if (Enum.TryParse<AvatarLayout>(Argument(args, "-focus-layout"), true, out var initialLayout) &&
                Enum.IsDefined(typeof(AvatarLayout), initialLayout))
            {
                layout = initialLayout;
                rememberPresentation = false;
            }
            alwaysOnTop = !rememberPresentation || PlayerPrefs.GetInt(TopmostKey, 1) != 0;
            if (rememberPresentation && PlayerPrefs.HasKey(XKey) && PlayerPrefs.HasKey(YKey))
                overlay.RestorePosition(PlayerPrefs.GetInt(XKey), PlayerPrefs.GetInt(YKey));
            reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) != 0;
            systemMotion = WindowsOverlay.AllowsAnimations();

            var camera = new GameObject("Overlay Camera").AddComponent<Camera>();
            camera.transform.SetParent(transform);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(255, 0, 255, 255);
            camera.cullingMask = 0;
            camera.allowHDR = false;
            camera.allowMSAA = false;
        }

        private void Update()
        {
            overlay.Initialize();
            var size = AvatarLayouts.Size(layout);
            overlay.Layout(size.Width, size.Height, alwaysOnTop);
            if (overlay.ConsumeToggle())
            {
                ChangeLayout(manuallyHidden || layout != AvatarLayout.Full ? AvatarLayout.Full : AvatarLayout.Compact);
                manuallyHidden = false;
            }
            var now = Time.realtimeSinceStartup;
            if (now >= nextMotionCheck)
            {
                systemMotion = WindowsOverlay.AllowsAnimations();
                nextMotionCheck = now + 3;
            }
            session.Tick(now);
            if (session.ShowRequest > 0 && session.ShowRequest != showRequest)
            {
                showRequest = session.ShowRequest;
                manuallyHidden = false;
            }
            mood = session.Mood(now);
            pose = animator.Sample(mood, now, reduceMotion || !systemMotion, session.Snapshot.intensity);
            overlay.SetMode(!manuallyHidden, !manuallyHidden);
        }

        private void OnGUI()
        {
            if (view == null || manuallyHidden)
                return;

            DragPanel();
            var action = view.Draw(session, pose, mood, layout, overlay.RecoveryShortcut, overlay.Transparent,
                dashboard != null, settings, reduceMotion, systemMotion, alwaysOnTop);
            switch (action)
            {
                case "close-panel":
                    ChangeLayout(AvatarLayout.Compact);
                    break;
                case "full":
                    ChangeLayout(AvatarLayout.Full);
                    break;
                case "minimal":
                    ChangeLayout(AvatarLayout.Minimal);
                    break;
                case "hide":
                    manuallyHidden = true;
                    break;
                case "topmost":
                    alwaysOnTop = !alwaysOnTop;
                    PlayerPrefs.SetInt(TopmostKey, alwaysOnTop ? 1 : 0);
                    PlayerPrefs.Save();
                    break;
                case "exit":
                    Application.Quit();
                    break;
                case "dashboard":
                    OpenWeb("dashboard");
                    break;
                case "web-settings":
                    OpenWeb("settings/appearance");
                    break;
                case "settings":
                    settings = !settings;
                    break;
                case "motion":
                    reduceMotion = !reduceMotion;
                    PlayerPrefs.SetInt(ReduceMotionKey, reduceMotion ? 1 : 0);
                    PlayerPrefs.Save();
                    break;
                case "finish":
                    OpenWeb($"sessions/{session.Session:D}");
                    break;
                case AvatarProtocol.Start:
                case AvatarProtocol.Pause:
                case AvatarProtocol.Resume:
                case AvatarProtocol.FinishSession:
                case AvatarProtocol.OpenDesktop:
                    session.Command(action);
                    break;
            }
        }

        private void ChangeLayout(AvatarLayout value)
        {
            layout = value;
            settings = false;
            if (!rememberPresentation)
                return;
            PlayerPrefs.SetInt(LayoutKey, (int)value);
            PlayerPrefs.Save();
        }

        private void DragPanel()
        {
            var input = Event.current;
            var scale = AvatarView.Scale(layout);
            var point = (input.mousePosition - AvatarView.Offset(layout)) / Mathf.Max(.01f, scale);
            if (input.type == EventType.MouseDown && input.button == 0 && AvatarView.DragArea(layout).Contains(point))
                overlay.BeginDrag();
            else if (input.type == EventType.MouseDrag && input.button == 0)
                overlay.Drag();
            else if (input.type == EventType.MouseUp && input.button == 0)
                SavePosition();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                SavePosition();
        }

        private void SavePosition()
        {
            if (overlay == null || !overlay.EndDrag(out var x, out var y) || !rememberPresentation)
                return;
            PlayerPrefs.SetInt(XKey, x);
            PlayerPrefs.SetInt(YKey, y);
            PlayerPrefs.Save();
        }

        private void OpenWeb(string route)
        {
            if (dashboard != null)
                Application.OpenURL(new Uri(dashboard, route).AbsoluteUri);
        }

        private static string Argument(string[] args, string name)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static Uri DashboardOrigin(string value)
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var origin) &&
                (origin.Scheme == Uri.UriSchemeHttps || origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback) &&
                origin.AbsolutePath == "/" && origin.UserInfo.Length == 0 && origin.Query.Length == 0 &&
                origin.Fragment.Length == 0)
                return origin;
            return null;
        }

        private void OnDestroy()
        {
            session?.Dispose();
            overlay?.Dispose();
            view?.Dispose();
        }
    }
}
