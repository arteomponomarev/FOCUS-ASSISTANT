# Windows package and release procedure

The sign-in screen and workspace link to **Download for Windows**. The browser reads the latest stable GitHub Release. It prefers `FocusAssistantSetup.exe` when the installer and its SHA-256 file are both uploaded. A versioned portable ZIP with its checksum remains available as a fallback. GitHub serves both files directly.

## Install

On Windows 11 x64, verify the SHA-256 file, close older portable copies from the system tray and run the installer. Choose whether to create a desktop shortcut. The Start menu entry opens Focus Assistant. The installer uses the current user's `%LOCALAPPDATA%/Programs/Focus Assistant` directory and does not request administrator privileges or automatic startup. For a portable release, extract the whole ZIP and open `Focus.Desktop.exe`.

Run a newer installer to update. Save any open review first. If Desktop is running, the wizard asks before requesting a graceful shutdown. Desktop stops its workers and Player, and the server session remains open. If the app is busy, exit it from the tray and retry. Close independently launched Agent or Avatar processes manually. Silent setup requires the app to be closed. For removal, select **Focus Assistant** in **Settings → Apps → Installed apps**. The uninstaller removes installed files and shortcuts. Local preferences, remembered login and pending uploads under `%LOCALAPPDATA%/FocusAssistant` remain. Sign out first to remove the remembered login. Account history stays on the server.

The folder includes the WPF app, self-contained .NET 10.0.12, the existing Agent, the Unity Windows Player and local Vision. Vision includes an isolated Python 3.13.13 executable, version- and hash-pinned Windows wheels, YuNet and its license. MSVC DLLs are staged from the licensed x64 Visual Studio redistributable directory. No development tools, global Python installation or Unity Editor are required on the target machine. Windows 11 N may require the Windows Media Feature Pack for camera capture. This package is unsigned. Use Windows security prompts as intended and verify the source before opening it.

## Build a candidate

Prepare [Unity 6000.6.2f1 with Windows support](../../Focus.Avatar/README.md#build-a-windows-x64-player), the SDK in [global.json](../../global.json), a build Python with pip, and the x64 `Microsoft.VC143.CRT` folder from a licensed Visual Studio installation. Build the Windows Player from the same checkout. The local 0.4.0 candidate used 6000.6.10f1 in an isolated copy. Install Inno Setup 7.1.1 for the installer. Then run the following from the repository root in PowerShell.

```powershell
& .\Focus.Vision\install-model.ps1
$iscc = Read-Host 'Absolute path to ISCC.exe'
$crt = Read-Host 'Absolute path to the licensed x64 Microsoft.VC143.CRT folder'
& .\scripts\package-desktop-release.ps1 -Version 0.4.0 -AvatarFolder artifacts/avatar-win64 -VCRuntimeFolder $crt -Output artifacts/desktop-release-0.4.0 -InnoCompiler $iscc
Get-FileHash artifacts/desktop-release-0.4.0/FocusAssistantSetup.exe -Algorithm SHA256
```

[Inno Setup](../../scripts/FocusAssistant.iss) consumes the same verified folder as the ZIP. [The build script](../../scripts/build-installer.ps1) checks the version, required files and excluded private artifacts. The package script checks the embedded Python and model hashes, validates imports and launches a headless self-check of the WPF executable from a different working directory. It preserves native and Python third-party notices and writes a source/version manifest plus an external SHA-256 file. A clean-checkout build is reproducible with the documented inputs. Unity and ZIP timestamps can differ between builds. Inspect the resulting archive, validate it on a clean Windows 11 x64 machine and check the release evidence before promotion.

The manual [packaging workflow](../../.github/workflows/package-desktop.yml) uses a dedicated licensed Windows runner labeled `focus-unity`. Configure a `desktop-packaging` environment limited to the reviewed main branch and set the variables `UNITY_EDITOR` `VC_RUNTIME_DIRECTORY` and `INNO_COMPILER` to the local tool paths. It builds and uploads the installer, ZIP and both SHA-256 files as GitHub Actions artifacts. It does not publish a release or deploy Render.

## Local 0.4.0 verification

The installer and ZIP were built in `artifacts/desktop-040-candidate` from a modified working tree. This is a local candidate. The installer is unsigned and Windows SmartScreen may show a warning. A developer-machine test verified installation, the Start menu shortcut, the uninstall entry, the self-contained runtime, OpenCV imports, repeat installation, file hashes, removal and unchanged local preferences. A clean machine and an upgrade while Desktop is running still need verification.

## Publish a reviewed candidate

1. Use a clean committed SHA with passing CI. Review `release.json` in the ZIP and confirm its source SHA and `workingTreeModified: false`.
2. Verify login, native Avatar modes, DPI, theme synchronization and opt-in camera behavior on a clean test machine. Check the SHA-256 against the ZIP and review third-party licenses.
3. After approval, create a GitHub Release draft with tag `desktop-v0.4.0` pointing to the verified SHA. Attach `FocusAssistantSetup.exe`, `FocusAssistantSetup.exe.sha256`, `FocusAssistant-0.4.0-win-x64.zip` and `FocusAssistant-0.4.0-win-x64.zip.sha256`. Review the notes and keep the release in draft until the API and website are ready.
4. Deploy the reviewed web/API changes through the existing production procedure. Apply the additive `AddSessionTitle` migration before upgrading the API. Verify the upgraded API and Web before publishing the Windows release. Publish the release as latest. Confirm the download page in a signed-out browser and the account theme workflow. Keep the installer and ZIP out of Git and the web container.

See the [Windows guide](README.md), [design system](../design/design-system.md), [API contract](../api/openapi.json) and [third-party notices](third-party-notices.txt).

## Compatibility and local artifact inventory

The December audit recorded 0.4.0 as the public Windows release. These hashes identify
local files only. Verify release checksums independently before any distribution.

| Source | Artifact | SHA-256 |
|---|---|---|
| artifacts/desktop-040-candidate | FocusAssistantSetup.exe | 3847b7f08a8d8cbc502ccbe0a33a59ab024907fe4152fc598b85da259c860387 |
| artifacts/desktop-040-candidate | FocusAssistant-0.4.0-win-x64.zip | 51ace2b853fc82cb9b0f3a9452d2e5564265d684af9c29fe0e433fd7e3ba586b |
| artifacts/improvements-1798571511252/desktop | Focus.Desktop.exe | 8fbfad44580e3d25a0f3cd46fb46cdfabc541300a23acd5e901ecd6e2ab0166f |
| artifacts/improvements-1798571511252/desktop | Focus.Agent.exe | 4e143095498ef7c253766f1c7f2d6aad6759088e561921693aa4616dd53d6509 |

The 0.4.1 development build uses the working tree on 7957e0f and includes Vision and
the browser extension. It requires a local compatible API and has no current Player.
Before a separately approved release, rehearse AddWebsiteAndReading and
AddReportingSafeguards on a disposable copy. Verify previous clients against the new
API, consent, duplicate replay and website/gaze batches. Rebuild the Player and package
from the same reviewed revision. Prepare a draft and exercise a clean install. Apply
the reviewed database changes and release the compatible API and Web first. Verify
readiness and activity round trips. Only then authorize Windows distribution. Keep
the previous client available. A rollback to a server with the old contract requires
pausing the newer client rollout and preserving unacknowledged telemetry. Review consent
and the 24-hour upload window before replay.
