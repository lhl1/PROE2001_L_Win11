#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot\BuildNms.ps1"
& "$PSScriptRoot\BuildXtopLaa.ps1"
& "$PSScriptRoot\glcompat\BuildGlCompat.ps1"
foreach ($record in Get-Content -LiteralPath "$PSScriptRoot\core.sha256" -Encoding UTF8) {
    $name = $record.Substring(66)
    if ((Get-FileHash -LiteralPath "$root\$name" -Algorithm SHA256).Hash -ne $record.Substring(0,64)) {throw "File differs: $name"}
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/win32icon:$root\i486_nt\obj\proe.ico" "/out:$root\ProE2001-Win10.exe" "$PSScriptRoot\Launcher.cs" "$PSScriptRoot\Run.cs"
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Get-FileHash -LiteralPath "$root\ProE2001-Win10.exe" -Algorithm SHA256
