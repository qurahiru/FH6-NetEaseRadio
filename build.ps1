$ErrorActionPreference = 'Stop'
$csc=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /codepage:65001 /platform:x64 /target:winexe /optimize+ /reference:System.Windows.Forms.dll "/out:$PSScriptRoot\NetEaseRadio.exe" "$PSScriptRoot\Launcher.cs"
if($LASTEXITCODE -ne 0){throw 'C# build failed.'}

