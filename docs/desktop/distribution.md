# Windows package and release procedure

The public sign-in screen and the signed-in workspace link to **Download for Windows**. The download page reads the latest stable release from this repository and verifies that the versioned Windows ZIP and its checksum are both published. GitHub serves the large assets directly. The page shows an unavailable state if a stable desktop release has not been published or GitHub cannot be reached.

## Install

Use Windows 11 x64. Download the ZIP, check its SHA-256 against the companion file, extract the complete ZIP into a new folder, and open `Focus.Desktop.exe`. To switch from an earlier version, use **Exit application** in its system tray menu first. The window title shows the version. Sign in with an existing Focus Assistant account and choose or start a session. Camera and activity capture still require their respective opt-ins.

The folder includes the WPF app, self-contained .NET 10.0.12, the existing Agent, the Unity Windows Player and local Vision. Vision includes an isolated Python 3.13.13 executable, version- and hash-pinned Windows wheels, YuNet and its license. MSVC DLLs are staged from the licensed x64 Visual Studio redistributable directory. No development tools, global Python installation or Unity Editor are required on the target machine. Windows 11 N may require the Windows Media Feature Pack for camera capture. This package is unsigned. Use Windows security prompts as intended and verify the source before opening it.

## Build a candidate

Prepare [Unity 6000.6.2f1 with Windows support](../../Focus.Avatar/README.md#build-a-windows-x64-player), the SDK in [global.json](../../global.json), a build Python with pip, and the x64 `Microsoft.VC143.CRT` folder from a licensed Visual Studio installation. Build the Windows Player from the same checkout. Then run the following from the repository root in PowerShell.

```powershell
& .\Focus.Vision\install-model.ps1
$crt = Read-Host 'Absolute path to the licensed x64 Microsoft.VC143.CRT folder'
& .\scripts\package-desktop-release.ps1 -Version 0.3.1 -AvatarFolder artifacts/avatar-win64 -VCRuntimeFolder $crt -Output artifacts/desktop-release-0.3.1
Get-FileHash artifacts/desktop-release-0.3.1/FocusAssistant-0.3.1-win-x64.zip -Algorithm SHA256
```

The package script checks the embedded Python and model hashes, validates imports and launches a headless self-check of the WPF executable from a different working directory. It preserves native and Python third-party notices and writes a source/version manifest plus an external SHA-256 file. A clean-checkout build is reproducible with the documented inputs. Unity and ZIP timestamps can differ between builds. Inspect the resulting archive, validate it on a clean Windows 11 x64 machine and check the release evidence before promotion.

The manual [packaging workflow](../../.github/workflows/package-desktop.yml) uses a dedicated licensed Windows runner labeled `focus-unity`. Configure a `desktop-packaging` environment limited to the reviewed main branch and set the variables `UNITY_EDITOR` and `VC_RUNTIME_DIRECTORY` to the local tool paths. It builds and uploads the ZIP and SHA-256 as GitHub Actions artifacts. It does not publish a release or deploy Render.

## Publish a reviewed candidate

1. Use a clean committed SHA with passing CI. Review `release.json` in the ZIP and confirm its source SHA and `workingTreeModified: false`.
2. Verify login, native Avatar modes, DPI, theme synchronization and opt-in camera behavior on a clean test machine. Check the SHA-256 against the ZIP and review third-party licenses.
3. After approval, create a GitHub Release draft with tag `desktop-v0.3.1` pointing to the verified SHA. Attach `FocusAssistant-0.3.1-win-x64.zip` and `FocusAssistant-0.3.1-win-x64.zip.sha256`. Review the notes and publish as the latest stable release. The website ignores drafts and prereleases.
4. Deploy the reviewed web/API changes through the existing production procedure. Apply the additive appearance migration before upgrading the API. Confirm the download page in a signed-out browser and the account theme workflow. Keep versioned ZIPs out of Git and out of the web container.

See the [Windows guide](README.md), [design system](../design/design-system.md), [API contract](../api/openapi.json) and [third-party notices](third-party-notices.txt).
