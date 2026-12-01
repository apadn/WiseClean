$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$dist = Join-Path $root 'dist'
if (!(Test-Path $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (!(Test-Path $csc)) { throw "csc.exe not found" }

Push-Location $root
try {
    $files = @(Get-ChildItem -Path $src -Recurse -Filter *.cs |
        Sort-Object FullName |
        ForEach-Object { $_.FullName.Substring($root.Length + 1) })
    if ($files.Count -eq 0) { throw "no source files" }

    $out = 'dist\WiseClean.exe'

    $cscArgs = @(
        '/nologo',
        '/target:winexe',
        '/platform:anycpu',
        '/optimize+',
        '/codepage:65001',
        "/out:$out",
        '/win32icon:assets\app.ico',
        '/win32manifest:assets\app.manifest',
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.Management.dll',
        '/r:System.Xml.dll'
    ) + $files

    Write-Host ("Building {0} source files ..." -f $files.Count)
    & $csc $cscArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host ("Build FAILED, exit code {0}" -f $LASTEXITCODE)
        exit $LASTEXITCODE
    }

    $fi = Get-Item (Join-Path $root $out)
    Write-Host ("Build OK: {0}  ({1:N0} KB)" -f $fi.FullName, ($fi.Length / 1KB))
}
finally {
    Pop-Location
}
