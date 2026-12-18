# Build a separate Large-Address-Aware (4 GB VA) copy of xtop.exe without touching the original.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'i486_nt\obj\xtop.exe'
$target = Join-Path $root 'i486_nt\obj\xtop_laa.exe'

$expectedSrc = '1BE08AD9613359B5381CB1CB0575D6FF6CF69BE7B9B0AE7DF9559C9C8506672F'
if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $expectedSrc) {
    throw 'Unexpected build of xtop.exe.'
}

$bytes = [IO.File]::ReadAllBytes($source)
$peOff = [BitConverter]::ToInt32($bytes, 0x3C)
if ($peOff -ne 0x100) { throw ('Unexpected PE header offset: 0x{0:X}' -f $peOff) }
$charOff = $peOff + 22
$chars = [BitConverter]::ToUInt16($bytes, $charOff)
if ($chars -ne 0x010F) { throw ('Unexpected PE Characteristics: 0x{0:X4}' -f $chars) }

# Flip ONLY IMAGE_FILE_LARGE_ADDRESS_AWARE (0x0020): 0x010F -> 0x012F (zero code bytes changed).
[BitConverter]::GetBytes([uint16]($chars -bor 0x0020)).CopyTo($bytes, $charOff)

$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '') } finally { $sha.Dispose() }

if (Test-Path -LiteralPath $target) {
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $digest) {
        [IO.File]::WriteAllBytes($target, $bytes)
    }
} else {
    [IO.File]::WriteAllBytes($target, $bytes)
}
Write-Output "$digest  $target"
