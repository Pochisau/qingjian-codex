param([switch]$Check,[switch]$IconOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$flags=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.dll','/r:System.Core.dll','/r:System.Xml.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll")
foreach ($folder in '..\app','..\check') { if (-not (Test-Path -LiteralPath $folder)) { New-Item -Path $folder -ItemType Directory | Out-Null } }
& "$fx\csc.exe" @flags /define:MAKEICON /target:exe /out:..\check\MakeMark.exe Art.cs InkRaft.cs
if($LASTEXITCODE -ne 0){throw 'Icon build failed'}
& ..\check\MakeMark.exe
if($LASTEXITCODE -ne 0){throw 'Icon failed'}
if($IconOnly){return}
$flags+='/resource:Main.xaml,Main.xaml','/win32icon:QingJian.ico'
$files=@('Core.cs','Art.cs','InkRaft.cs','Main.cs','Chat.cs','Ui.cs','Render.cs','Dialogs.cs','Bridge.cs','Meter.cs','Appearance.cs','Theme.cs')
if($Check){$flags+='/define:CHECK','/target:exe','/out:..\check\TestPanel.exe',"/r:$fx\WPF\UIAutomationProvider.dll","/r:$fx\WPF\UIAutomationTypes.dll";$files+='..\check\Tests.cs','..\check\AppearanceTests.cs','..\check\ThemeTests.cs'}
else {$flags+='/target:winexe','/out:..\app\QingJian.exe'}
& "$fx\csc.exe" @flags @files
if($LASTEXITCODE -ne 0){throw 'Build failed'}
if(-not $Check){Get-Item -LiteralPath ..\app\QingJian.exe | Select-Object FullName,Length}

