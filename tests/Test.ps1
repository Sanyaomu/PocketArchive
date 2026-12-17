$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$bin=Join-Path $root 'bin'
New-Item -ItemType Directory -Path $bin -Force|Out-Null
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:exe /platform:x86 /codepage:65001 "/out:$bin\SetupTests.exe" "/resource:$root\src\icon.png,archive.png" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$root\src\Setup.cs" "$PSScriptRoot\SetupTests.cs"
if($LASTEXITCODE){throw 'Setup test compile failed'}
& "$bin\SetupTests.exe"
if($LASTEXITCODE){throw 'Setup test failed'}
