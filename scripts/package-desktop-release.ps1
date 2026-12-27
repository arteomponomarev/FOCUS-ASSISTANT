param(
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $AvatarFolder,
    [Parameter(Mandatory)][string] $VCRuntimeFolder,
    [Parameter(Mandatory)][string] $Output,
    [string] $PythonArchive,
    [string] $BuildPython = 'python.exe',
    [string] $InnoCompiler
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a numeric major.minor.patch version.' }
$Output = [IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $Output) -and (Get-ChildItem -LiteralPath $Output -Force | Select-Object -First 1)) {
    throw 'Select an empty release directory.'
}
$package = Join-Path $Output "FocusAssistant-$Version-win-x64"
$build = @{
    Output = $package; AvatarFolder = $AvatarFolder; Portable = $true; VCRuntimeFolder = $VCRuntimeFolder
    Version = $Version; PythonArchive = $PythonArchive; VisionPython = $BuildPython
}
& (Join-Path $PSScriptRoot 'build-desktop.ps1') @build

$licenseFolder = New-Item -ItemType Directory -Path (Join-Path $package 'Licenses')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../docs/desktop/third-party-notices.txt') -Destination $licenseFolder.FullName
$nuget = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
foreach ($id in 'microsoft.netcore.app.runtime.win-x64', 'microsoft.windowsdesktop.app.runtime.win-x64') {
    $runtime = Join-Path $nuget "$id/10.0.12"
    $notices = @(Get-ChildItem -LiteralPath $runtime -File | Where-Object Name -Match '^(license|thirdpartynotices|notice)')
    if (!$notices) { throw "Missing runtime notices for $id." }
    foreach ($notice in $notices) {
        Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenseFolder.FullName "$id-$($notice.Name)")
    }
}

$required = @(
    'Focus.Desktop.exe', 'Focus.Agent.exe', 'Focus.Agent.dll', 'coreclr.dll', 'PresentationFramework.dll',
    'Avatar/FocusAvatar.exe', 'Avatar/UnityPlayer.dll', 'Avatar/FocusAvatar_Data',
    'Vision/Python/python.exe', 'Vision/Python/LICENSE.txt', 'Vision/Python/Lib/site-packages/cv2',
    'Vision/Python/Lib/site-packages/numpy', 'Vision/models/YuNet-LICENSE.txt'
)
foreach ($name in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $package $name))) { throw "Missing portable component: $name" }
}
$application = Join-Path $package 'Focus.Desktop.exe'
$probe = Start-Process -FilePath $application -ArgumentList '--verify-package' -WorkingDirectory $Output -PassThru -WindowStyle Hidden
try {
    if (!$probe.WaitForExit(20000)) {
        $probe.Kill()
        throw 'Portable Desktop startup verification timed out.'
    }
    if ($probe.ExitCode -ne 0) { throw 'Portable Desktop startup verification failed.' }
} finally {
    $probe.Dispose()
}

$source = (git -C (Split-Path $PSScriptRoot -Parent) rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Could not identify the source checkout.' }
$dirty = @(git -C (Split-Path $PSScriptRoot -Parent) status --porcelain).Count -ne 0
@{ version = $Version; sourceSha = $source; workingTreeModified = $dirty; configuration = 'win-x64' } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $package 'release.json') -Encoding ascii
@(
    'Focus Assistant for Windows 11 x64'
    'Extract this complete folder. Exit any old instance from the Windows system tray.'
    'Open Focus.Desktop.exe, then sign in. Local data collection requires your consent.'
    'This package is unsigned. Verify the ZIP checksum and distribution source.'
) | Set-Content -LiteralPath (Join-Path $package 'START.txt') -Encoding ascii

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$package.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($package, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
$digest = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$digest  $(Split-Path -Leaf $zip)" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Get-Item -LiteralPath $zip,"$zip.sha256"
if ($InnoCompiler) {
    & (Join-Path $PSScriptRoot 'build-installer.ps1') -Package $package -Version $Version -Compiler $InnoCompiler
}
