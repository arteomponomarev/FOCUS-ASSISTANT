param(
    [Parameter(Mandatory)][string] $Folder,
    [Parameter(Mandatory)][string] $VCRuntimeFolder,
    [string] $BuildPython = 'python.exe',
    [string] $PythonArchive
)

$ErrorActionPreference = 'Stop'
$runtime = Join-Path $Folder 'Python'
$hash = '8766a8775746235e23cf5aee5027ab1060bb981d93110577adcf3508aa0cbd55'
$url = 'https://www.python.org/ftp/python/3.13.13/python-3.13.13-embed-amd64.zip'
$temporary = !$PythonArchive
if ($temporary) {
    $PythonArchive = Join-Path $Folder 'python-input.zip'
}
try {
    if ($temporary) {
        Invoke-WebRequest -UseBasicParsing $url -OutFile $PythonArchive
    }
    if ((Get-FileHash -LiteralPath $PythonArchive -Algorithm SHA256).Hash -ne $hash) {
        throw 'The CPython embeddable archive does not match the official SHA-256.'
    }
    Expand-Archive -LiteralPath $PythonArchive -DestinationPath $runtime
} finally {
    if ($temporary -and (Test-Path -LiteralPath $PythonArchive)) {
        Remove-Item -LiteralPath $PythonArchive
    }
}

$dependencies = Join-Path $runtime 'Lib/site-packages'
$lock = Join-Path $Folder 'requirements-portable-win-x64.txt'
$pip = @('-m', 'pip', 'install', '--disable-pip-version-check', '--platform', 'win_amd64', '--implementation', 'cp',
    '--python-version', '3.13', '--abi', 'cp313', '--only-binary=:all:', '--no-deps', '--require-hashes', '--no-compile')
& $BuildPython @pip --target $dependencies -r $lock
if ($LASTEXITCODE -ne 0) { throw 'Could not stage verified Python wheels.' }

Set-Content -LiteralPath (Join-Path $runtime 'python313._pth') -Encoding ascii -Value @(
    'python313.zip', '.', 'Lib\site-packages'
)
$crt = Get-ChildItem -LiteralPath $VCRuntimeFolder -File -Filter '*.dll'
Copy-Item -LiteralPath $crt.FullName -Destination $runtime -Force
& (Join-Path $runtime 'python.exe') -I -B -c 'import sys, cv2, numpy; assert sys.version_info[:3] == (3, 13, 13); print(cv2.__version__, numpy.__version__)'
if ($LASTEXITCODE -ne 0) { throw 'Packaged Vision cannot import OpenCV and NumPy.' }
