$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll "/out:$PSScriptRoot\VerifyGeometry.exe" "$PSScriptRoot\..\Launcher.cs" "$PSScriptRoot\Verify.cs"
if($LASTEXITCODE -ne 0){ throw 'Test program compilation failed.' }
