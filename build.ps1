param([string]$Source="$PSScriptRoot\source",[string]$Build="$PSScriptRoot\build")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("FH6-payload-"+[guid]::NewGuid()))
$radio=New-Item -ItemType Directory -Path "$stage\fh6-radio"
New-Item -ItemType Directory -Path "$radio\assets" | Out-Null
Copy-Item "$Build\version.dll" $stage
Copy-Item "$Build\fh6-radio-worker.exe" $radio
Copy-Item "$Source\config.example.toml" "$radio\config.toml"
Copy-Item "$Source\assets\default_artwork.png" "$radio\assets"
Copy-Item "$Source\ui\dist" "$radio\ui" -Recurse
Copy-Item "$Source\LICENSE" "$radio\LICENSE-FH6-Radio.txt"
$zip="$stage.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage.FullName,$zip)
$csc=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /codepage:65001 /platform:x64 /target:winexe /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll /reference:System.IO.Compression.dll "/resource:$zip,Radio.zip" "/out:$PSScriptRoot\NetEaseRadio.exe" "$PSScriptRoot\Launcher.cs" "$PSScriptRoot\Setup.cs" "$PSScriptRoot\RadioInstall.cs"
if($LASTEXITCODE -ne 0){throw 'C# build failed.'}
