# Build only the separate 2001280 name service. Do not overwrite any supplied tool.
$ErrorActionPreference = 'Stop'
$source = Join-Path (Split-Path $PSScriptRoot -Parent) 'i486_nt\nms\nmsd.exe'
$target = Join-Path $PSScriptRoot 'nmsd_2001280.exe'
if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne '97A0770B3819A50FC5E2B4A5A27CB497061FB2C2A03EB37DC6A1A479358ADAB8') { throw 'Unexpected build of nmsd.exe.' }
$bytes = [IO.File]::ReadAllBytes($source)
if ([BitConverter]::ToString($bytes,0xe51f,5) -ne '68-00-00-00-40') { throw 'Unexpected wait argument.' }
# Change only the old wait argument. Neither the system clock nor the CAD process is modified.
[BitConverter]::GetBytes([int]604800).CopyTo($bytes,0xe520)
$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','') } finally { $sha.Dispose() }
if ($digest -ne '16C68DBF1251F215AD7DA1F1443245357A8646074D8F02F1BC54712D588F8502') { throw 'Unexpected output.' }
if (Test-Path -LiteralPath $target) {
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $digest) { throw 'Existing file differs.' }
} else {
    $out = [IO.File]::Open($target, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try { $out.Write($bytes,0,$bytes.Length) } finally { $out.Dispose() }
}
Write-Output "$digest  $target"
