[CmdletBinding()]
param(
    [string] $Output,
    [string] $AvatarFolder,
    [switch] $IncludeVision,
    [string] $VisionPython,
    [switch] $Portable,
    [string] $Version = '0.3.0',
    [string] $VCRuntimeFolder,
    [string] $PythonArchive
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (!$Output) { $Output = Join-Path $root 'artifacts/desktop-win64' }
$Output = [IO.Path]::GetFullPath($Output)
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a numeric major.minor.patch version.' }
if ($Portable) {
    $IncludeVision = $true
    if (!$VCRuntimeFolder -or !(Test-Path -LiteralPath (Join-Path $VCRuntimeFolder 'msvcp140.dll') -PathType Leaf)) {
        throw 'Provide the licensed x64 Microsoft.VC143.CRT redistributable folder.'
    }
    $VCRuntimeFolder = (Resolve-Path -LiteralPath $VCRuntimeFolder).Path
    if ($PythonArchive) { $PythonArchive = (Resolve-Path -LiteralPath $PythonArchive).Path }
}
if ((Test-Path -LiteralPath $Output) -and (Get-ChildItem -LiteralPath $Output -Force | Select-Object -First 1)) {
    throw 'Select an empty output directory to avoid mixing release files.'
}
if (!$AvatarFolder) { $AvatarFolder = Join-Path $root 'artifacts/avatar-win64' }
if (Test-Path -LiteralPath $AvatarFolder) {
    $AvatarFolder = (Resolve-Path -LiteralPath $AvatarFolder).Path
    if (!(Test-Path -LiteralPath (Join-Path $AvatarFolder 'FocusAvatar.exe') -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $AvatarFolder 'FocusAvatar_Data') -PathType Container)) {
        throw 'AvatarFolder must contain a complete FocusAvatar Windows Player.'
    }
} elseif (!$Portable) {
    $AvatarFolder = $null
} else {
    throw 'A complete Windows Avatar Player is required for the portable build.'
}

Push-Location $root
try {
    # Keep project references in the generated deps.json in sync across incremental releases.
    $publish = @('-c', 'Release', '-p:RestoreLockedMode=true', "-p:Version=$Version", "-p:AssemblyVersion=$Version.0",
        "-p:FileVersion=$Version.0", "-p:InformationalVersion=$Version", '-o', $Output)
    if ($Portable) {
        $publish += @('-r', 'win-x64', '--self-contained', '-p:RuntimeFrameworkVersion=10.0.12',
            '-p:FocusPortableRelease=true', '-p:DebugType=None', '-p:DebugSymbols=false')
    }
    dotnet publish Focus.Desktop/Focus.Desktop.csproj @publish
    if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }
    foreach ($file in 'Browser/manifest.json', 'Browser/worker.js') {
        if (!(Test-Path -LiteralPath (Join-Path $Output $file) -PathType Leaf)) { throw "Missing $file" }
    }

    if ($AvatarFolder) {
        Copy-Item -LiteralPath $AvatarFolder -Destination (Join-Path $Output 'Avatar') -Recurse
    } else {
        Write-Warning 'No Unity Player was found. The desktop app can run without Avatar.'
    }

    if ($Portable) {
        $crt = Get-ChildItem -LiteralPath $VCRuntimeFolder -Filter '*.dll' -File
        Copy-Item -LiteralPath $crt.FullName -Destination (Join-Path $Output 'Avatar')
        Copy-Item -LiteralPath $crt.FullName -Destination $Output
    }

    if ($IncludeVision) {
        $vision = Join-Path $root 'Focus.Vision'
        $target = Join-Path $Output 'Vision'
        $null = New-Item -ItemType Directory -Path $target
        foreach ($name in 'vision.py','requirements.txt','model.json','install-model.ps1') {
            Copy-Item -LiteralPath (Join-Path $vision $name) -Destination $target
        }
        $manifest = Get-Content -LiteralPath (Join-Path $vision 'model.json') -Raw | ConvertFrom-Json
        $model = Join-Path (Join-Path $vision 'models') $manifest.name
        $license = Join-Path $vision 'models/YuNet-LICENSE.txt'
        if ((Test-Path -LiteralPath $model) -and (Test-Path -LiteralPath $license)) {
            if ((Get-FileHash -LiteralPath $model -Algorithm SHA256).Hash -ne $manifest.sha256) {
                throw 'The Vision model does not match model.json.'
            }
            $models = New-Item -ItemType Directory -Path (Join-Path $target 'models')
            Copy-Item -LiteralPath $model,$license -Destination $models.FullName
        } else {
            throw 'Install the pinned Vision model before building with -IncludeVision.'
        }
        if (!$VisionPython) { $VisionPython = (Get-Command python.exe).Source }
        if ($Portable) {
            Copy-Item -LiteralPath (Join-Path $vision 'requirements-portable-win-x64.txt') -Destination $target
            $visionInput = @{ Folder = $target; VCRuntimeFolder = $VCRuntimeFolder; BuildPython = $VisionPython; PythonArchive = $PythonArchive }
            & (Join-Path $PSScriptRoot 'install-portable-vision.ps1') @visionInput
        } else {
            & $VisionPython -c 'import sys; sys.exit(0 if sys.version_info[:2] == (3, 12) and sys.maxsize > 2**32 else 1)'
            if ($LASTEXITCODE -ne 0) { throw 'Vision requires Python 3.12 x64 for this build.' }
            $environment = Join-Path $target '.venv'
            & $VisionPython -m venv $environment
            if ($LASTEXITCODE -ne 0) { throw 'Could not create the Vision Python environment.' }
            $python = Join-Path $environment 'Scripts/python.exe'
            & $python -m pip install --disable-pip-version-check -r (Join-Path $target 'requirements.txt')
            if ($LASTEXITCODE -ne 0) { throw 'Could not install the pinned Vision dependencies.' }
        }
    }

    Write-Host "Open $(Join-Path $Output 'Focus.Desktop.exe') from Explorer."
}
finally { Pop-Location }
