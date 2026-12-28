param([string]$Shortcut,[switch]$Offline)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.IO.Compression.FileSystem
$root=Split-Path -Parent $PSScriptRoot
$files=@('QingJian.exe','使用说明.txt')
$dir=Join-Path $root 'app'
if(!$Offline -and (Get-Process -Name QingJian -ErrorAction SilentlyContinue)){throw 'Please close QingJian before running this test or use -Offline.'}
if(!$Shortcut){
    $version=[Version](Get-Item -LiteralPath (Join-Path $dir $files[0])).VersionInfo.FileVersion
    $package=Join-Path $root ('dist\青笺Codex-'+$version.ToString(2)+'-win-x64.zip')
    $scratch=Join-Path $PSScriptRoot ('release-test-'+[Guid]::NewGuid().ToString('N'))
    $archive=[IO.Compression.ZipFile]::OpenRead($package)
    try {
        if($archive.Entries.Count -ne $files.Count){throw 'Unexpected files'}
        foreach($name in $files){
            if(!$archive.GetEntry('青笺Codex/'+$name)){throw 'Unexpected folder structure'}
        }
    }finally{$archive.Dispose()}
    [IO.Compression.ZipFile]::ExtractToDirectory($package,$scratch)
    $dir=Join-Path $scratch '青笺Codex'
    foreach($name in $files){
        $actual=(Get-FileHash -LiteralPath (Join-Path $dir $name)).Hash
        $expected=(Get-FileHash -LiteralPath (Join-Path $root ('app\'+$name))).Hash
        if($actual -ne $expected){throw 'Extracted content differs'}
        Write-Output ("Extracted and verified "+$name)
    }
    $launch=Join-Path $dir $files[0]
}else{
    $shell=New-Object -ComObject WScript.Shell
    $link=$shell.CreateShortcut($Shortcut)
    if(!(Test-Path -LiteralPath $Shortcut) -or $link.TargetPath -ne (Join-Path $dir $files[0]) -or $link.WorkingDirectory -ne $dir -or $link.Arguments){throw 'Unexpected shortcut settings'}
    $launch=$Shortcut
}
$expectedExe=(Get-Item -LiteralPath (Join-Path $dir $files[0])).FullName
if($Offline){
    # Load the exact release bytes in an isolated STA test process without invoking Main.
    try{
        Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase,System.Xaml
        $binary=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($expectedExe))
        $paths=$binary.GetType('QingJian.Paths')
        $isolated=Join-Path $PSScriptRoot ('unused-'+[Guid]::NewGuid().ToString('N'))
        foreach($field in 'Tool','Data','Vendor'){$paths.GetField($field).SetValue($null,$isolated)}
        $type=$binary.GetType('QingJian.PanelApp')
        $instance=[Activator]::CreateInstance($type)
        $panelWindow=$type.GetField('win','NonPublic,Instance').GetValue($instance)
        $panelWindow.Content.Measure([Windows.Size]::new(1170,790))
        $panelWindow.Content.Arrange([Windows.Rect]::new(0,0,1170,790))
        $open=$panelWindow.FindName('Appearance')
        $open.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        $layer=$panelWindow.FindName('AppearanceLayer')
        $image=$panelWindow.FindName('RailPhoto')
        if($layer.Visibility -ne 'Visible' -or !$image.Background.ImageSource){throw 'Could not open wallpaper editor'}
        $panelWindow.FindName('BackgroundFade').Value=65
        $panelWindow.FindName('FrostRadius').Value=18
        if([Math]::Abs($image.Opacity-.35) -gt .001 -or $image.Effect.Radius -ne 18){throw 'Preview is disconnected'}
        $panelWindow.FindName('ThemeTab').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        $panelWindow.FindName('ThemeHex').Text='#8F467A'
        $newChat=$panelWindow.FindName('NewChat')
        if($newChat.Background.Color.ToString() -ne '#FF8F467A' -or $panelWindow.FindName('ThemePage').Visibility -ne 'Visible'){throw 'Theme preview is disconnected'}
        $panelWindow.FindName('CancelAppearance').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        if($layer.Visibility -ne 'Collapsed' -or $image.Effect.Radius -ne 7 -or $newChat.Background.Color.ToString() -ne '#FF087B6B'){throw 'Cancel failed'}
        Add-Type -AssemblyName System.Drawing
        $icon=[Drawing.Icon]::ExtractAssociatedIcon($expectedExe)
        $bitmap=$icon.ToBitmap()
        try{
            $ink=0
            for($y=0;$y -lt $bitmap.Height;$y++){for($x=0;$x -lt $bitmap.Width;$x++){
                $pixel=$bitmap.GetPixel($x,$y)
                if($pixel.A -lt 16){continue}
                if($pixel.R -ne $pixel.G -or $pixel.G -ne $pixel.B){throw 'Colour found in app icon'}
                if($pixel.R -lt 110){$ink++}
            }}
            if($ink -lt 12){throw 'No ink found in app icon'}
            Write-Output ('PASS monochrome embedded icon, '+$bitmap.Width+'px')
        }finally{$bitmap.Dispose();$icon.Dispose()}
        Write-Output ('PASS offline release UI '+$binary.GetName().Version+' '+$expectedExe)
    }finally{
        if($scratch){
            foreach($name in $files){[IO.File]::Delete((Join-Path $dir $name))}
            [IO.Directory]::Delete($dir)
            [IO.Directory]::Delete($scratch)
        }
    }
    return
}
$start=Get-Date
$process=Start-Process -FilePath $launch -WorkingDirectory $dir -WindowStyle Hidden -PassThru
if(!$process -and $Shortcut){
    Start-Sleep -Milliseconds 1000
    $process=Get-Process -Name QingJian | Where-Object { $_.Path -eq $expectedExe -and $_.StartTime -ge $start } | Select-Object -First 1
}
if(!$process -or $process.Path -ne $expectedExe){throw 'Unexpected launch target'}
$element=[System.Windows.Automation.AutomationElement]
$scope=[System.Windows.Automation.TreeScope]
function Find-QingJianControl($parent,[string]$controlName) {
    $filter=[System.Windows.Automation.PropertyCondition]::new($element::AutomationIdProperty,$controlName)
    return $parent.FindFirst($scope::Descendants,$filter)
}
try {
    $ready=$false
    $filter=[System.Windows.Automation.PropertyCondition]::new($element::ProcessIdProperty,[int]$process.Id)
    $until=(Get-Date).AddSeconds(32)
    do{
        Start-Sleep -Milliseconds 400
        $process.Refresh()
        if($process.HasExited){throw ('Early exit '+$process.ExitCode)}
        $window=$element::RootElement.FindFirst($scope::Children,$filter)
        if(!$window){continue}
        $status=Find-QingJianControl $window 'Connection'
        $compose=Find-QingJianControl $window 'Input'
        $new=Find-QingJianControl $window 'NewChat'
        $rounds=Find-QingJianControl $window 'RoundCount'
        if($status -and $status.Current.Name -like '已连接*' -and $compose.Current.IsEnabled -and $new.Current.IsEnabled -and $rounds){
            $ready=$true
            break
        }
    }while((Get-Date) -lt $until)
    if(!$ready){throw ("Startup did not complete. Visible="+[bool]$window+" Status="+$status.Current.Name+" Input="+[bool]$compose+" New="+[bool]$new+" Count="+[bool]$rounds)}
    Write-Output ("PASS "+$window.Current.Name+" | "+$status.Current.Name+" | "+$rounds.Current.Name+" | input enabled | no message sent")
}finally{
    if(!$process.HasExited){
        if(!$process.CloseMainWindow() -and $window){
            $pattern=$window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
            $pattern.Close()
        }
        if(!$process.WaitForExit(10000)){throw 'Test instance did not shut down'}
    }
    if($scratch -and $process.HasExited){
        foreach($name in $files){[IO.File]::Delete((Join-Path $dir $name))}
        [IO.Directory]::Delete($dir)
        [IO.Directory]::Delete($scratch)
    }
}
if($process.ExitCode -ne 0){throw ('Unexpected exit code '+$process.ExitCode)}
Write-Output 'PASS normal exit'
