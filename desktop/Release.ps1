# Package a staged app folder: portable ZIP, one-file installer and checksums.
# App is the output of stage.py plus Build.ps1. See BUILD.md.
param([Parameter(Mandatory=$true)][string]$App,[Parameter(Mandatory=$true)][string]$Out,[string]$Version='0.7.1')
$ErrorActionPreference='Stop'
$App=[IO.Path]::GetFullPath($App);$Out=[IO.Path]::GetFullPath($Out)
New-Item -ItemType Directory -Force -Path $Out | Out-Null
foreach($need in 'Freefall.exe','runtime\python.exe','runtime\agent.py','runtime\speech.py','runtime\freefall-windows.exe'){
    if(!(Test-Path -LiteralPath (Join-Path $App $need))){throw "Missing $need"}
}
# Models are downloaded on the user's PC. Personal settings never ship.
foreach($no in 'microphone.txt','bar.txt','no-updates.txt','start-adaptive.txt','show-in-recordings.txt','runtime\speech\encoder.int8.onnx','runtime\speech\base.en.bin'){
    if(Test-Path -LiteralPath (Join-Path $App $no)){throw "Remove $no from the staged app first"}
}
$zip=Join-Path $Out "Freefall-$Version-win-x64.zip"
if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip}
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open($zip,'Create')
try{
    foreach($file in Get-ChildItem -LiteralPath $App -Recurse -File){
        if($file.FullName -match '\\__pycache__\\|\\site-packages\\(bin|Scripts|pythonwin)\\|\\site-packages\\.*\\tests?\\|PyWin32\.chm$'){continue}   # caches and library tests
        $name=$file.FullName.Substring($App.TrimEnd('\').Length+1).Replace('\','/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$name,'Optimal')
    }
}finally{$archive.Dispose()}
$framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319";$wpf="$framework\WPF"
$setup=Join-Path $Out 'Freefall-Setup.exe'   # fixed name, so the download link never changes
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/win32icon:$PSScriptRoot\..\assets\freefall.ico" `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll `
    "/resource:$PSScriptRoot\Setup.xaml,Setup.xaml" "/resource:$PSScriptRoot\..\assets\logo.png,logo.png" "/resource:$zip,app.zip" "/out:$setup" "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Version.cs"
if($LASTEXITCODE){throw 'Installer build failed'}
# Unpack with the installer itself and start what it installed, so a missing file never ships.
$check=Join-Path ([IO.Path]::GetTempPath()) ('ff-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$run=Start-Process $setup -ArgumentList '/check',"`"$check`"" -PassThru -Wait
if($run.ExitCode){throw 'The installer could not unpack the app'}
Push-Location "$check\runtime"
try{
    & .\python.exe -I -X utf8 -c "import sys;sys.path.insert(0,'.');import agent,bridge,speech,numpy,sherpa_onnx,httpx,mss,PIL,comtypes,websockets;d=agent.Desktop(lambda *a:False);d.setup();print('Installed copy starts')"
    if($LASTEXITCODE){throw 'The installed copy does not start'}
}finally{Pop-Location}
Get-ChildItem -LiteralPath $Out -File | Where-Object {$_.Extension -in '.zip','.exe'} | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower(),$_.Name
} | Set-Content -LiteralPath (Join-Path $Out 'SHA256SUMS.txt') -Encoding ascii
Get-ChildItem -LiteralPath $Out | Select-Object Name,@{n='MB';e={[math]::Round($_.Length/1MB,1)}}
