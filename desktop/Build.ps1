param([Parameter(Mandatory=$true)][string]$Destination, [switch]$Checks)
$ErrorActionPreference = 'Stop'
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$framework\WPF"
$dest = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Force -Path "$dest\runtime\fonts" | Out-Null
Copy-Item "$PSScriptRoot\fonts\*" "$dest\runtime\fonts"
Copy-Item "$PSScriptRoot\bridge.py","$PSScriptRoot\agent.py","$PSScriptRoot\speech.py" "$dest\runtime\"
$common = @('/nologo',"/win32icon:$PSScriptRoot\..\assets\freefall.ico",'/platform:x64','/codepage:65001','/optimize+',"/r:$wpf\System.Speech.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Xaml.dll','/r:System.Web.Extensions.dll',"/resource:$PSScriptRoot\Main.xaml,Main.xaml","$PSScriptRoot\Freefall.cs","$PSScriptRoot\Voice.cs")
$common = @("/r:$wpf\UIAutomationClient.dll","/r:$wpf\UIAutomationTypes.dll","/r:System.Windows.Forms.dll") + $common + @("$PSScriptRoot\Desktop.cs","$PSScriptRoot\HandsFree.cs")
$common += @("$PSScriptRoot\Grid.cs","$PSScriptRoot\Microphone.cs","$PSScriptRoot\LiveSpeech.cs","$PSScriptRoot\Assistant.cs","$PSScriptRoot\Agent.cs","$PSScriptRoot\Update.cs","$PSScriptRoot\Version.cs","/resource:$PSScriptRoot\AgentBar.xaml,AgentBar.xaml","/resource:$PSScriptRoot\ListeningBar.xaml,ListeningBar.xaml")
& "$framework\csc.exe" /target:winexe "/out:$dest\Freefall.exe" @common
if ($LASTEXITCODE) { throw 'Windows build failed' }
if ($Checks) {
    & "$framework\csc.exe" /main:SpeechCheck "/out:$dest\SpeechCheck.exe" @common "$PSScriptRoot\SpeechCheck.cs"
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & "$dest\SpeechCheck.exe"
    if ($LASTEXITCODE) { throw 'Voice test failed' }
    & "$framework\csc.exe" /define:PREVIEW /main:Preview "/out:$dest\Preview.exe" @common "$PSScriptRoot\Preview.cs"
    if ($LASTEXITCODE) { throw 'Preview build failed' }
    New-Item -ItemType Directory -Force -Path "$dest\captures" | Out-Null
    & "$dest\Preview.exe" "$dest\captures"
    if ($LASTEXITCODE) { throw 'Preview failed' }
}
