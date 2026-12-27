param(
    [Parameter(Mandatory)][string] $Package,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Compiler
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version.' }
$Package = (Resolve-Path -LiteralPath $Package).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$metadata = Get-Content -LiteralPath (Join-Path $Package 'release.json') -Raw | ConvertFrom-Json
if ($metadata.version -ne $Version) { throw 'Package version mismatch.' }
$target = Split-Path $Package -Parent
$installer = Join-Path $target 'FocusAssistantSetup.exe'
if (Test-Path -LiteralPath $installer) { throw 'Use an empty output directory.' }
$files = Get-ChildItem -LiteralPath $Package -File -Recurse -Force
$private = $files | Where-Object Name -Match '(^\.env|\.(pfx|pem|key|log|sql|tmp|pdb)$|^calibration\.local\.json$)'
if ($private) { throw 'The input contains private or debug files.' }
foreach ($name in 'Focus.Desktop.exe','Focus.Agent.dll','Avatar/FocusAvatar.exe','Vision/Python/python.exe','Vision/vision.py','Licenses') {
    if (!(Test-Path -LiteralPath (Join-Path $Package $name))) { throw "Missing $name" }
}
& $Compiler "/DVersion=$Version" "/DPackage=$Package" "/O$target" (Join-Path $PSScriptRoot 'FocusAssistant.iss')
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $installer)) { throw 'Installer build failed.' }
$digest = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
"$digest  FocusAssistantSetup.exe" | Set-Content -LiteralPath "$installer.sha256" -Encoding ascii
Get-Item -LiteralPath $installer,"$installer.sha256"
