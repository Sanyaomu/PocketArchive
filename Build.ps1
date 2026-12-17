param([string]$GameDir,[switch]$Probe)
$ErrorActionPreference='Stop'
$v=Join-Path $PSScriptRoot 'bin'
$vs=Join-Path $PSScriptRoot 'src'
New-Item -Path $v -ItemType Directory -Force | Out-Null
if(!$GameDir){throw 'Use .\Build.ps1 -GameDir "YOUR STEAM GAME FOLDER"'}
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path
$exe=Join-Path $GameDir 'Terraria.exe'
if((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne 'B328576BADF48C4247D2C841DBCE2C69F768D5E85491D21F72FC36C2D2D3BB01'){throw 'Unsupported game build.'}
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$refs=@("/r:$exe","/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/r:System.IO.Compression.dll","/r:System.IO.Compression.FileSystem.dll")
$refs+=Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_32\Microsoft.Xna*" -Recurse -Filter '*.dll'|ForEach-Object {"/r:$($_.FullName)"}
function Build-Archive([string]$name,[switch]$testMode){
$a=@('/nologo','/target:winexe','/platform:x86','/optimize+','/codepage:65001',"/out:$v\$name.exe","/resource:$vs\icon.png,archive.png")
if($testMode){$a+='/define:TEST'}
$files=@((Get-ChildItem "$vs\*.cs").FullName)
if($testMode){
    $files+=Join-Path $PSScriptRoot 'tests\Probe.cs'
    [IO.File]::WriteAllText("$v\probe-game.txt",$exe)
}
 & $compiler @a @refs @files
if($LASTEXITCODE){throw 'Build failed'}
# Enable large address support only on our new launcher, as required by the 32-bit game.
$app="$v\$name.exe"
$bytes=[IO.File]::ReadAllBytes($app)
$info=[BitConverter]::ToInt32($bytes,60)+22
$bytes[$info]=$bytes[$info] -bor 32
[IO.File]::WriteAllBytes($app,$bytes)}

if($Probe){Build-Archive ArchiveProbe -testMode}
else{Build-Archive PocketArchive}
