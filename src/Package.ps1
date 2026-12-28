param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$app=Join-Path $root 'app'
$outDir=Join-Path $root 'dist'
$exe=Join-Path $app 'QingJian.exe'
$guide=Join-Path $app '使用说明.txt'
$items=@($exe,$guide)
Push-Location -LiteralPath $root
try {
    & (Join-Path $PSScriptRoot 'Build.ps1')
    $version=[Version](Get-Item -LiteralPath $exe).VersionInfo.FileVersion
    $name='青笺Codex-'+$version.ToString(2)+'-win-x64'
    [IO.Directory]::CreateDirectory($outDir) | Out-Null
    $zip=Join-Path $outDir ($name+'.zip')
    $temp=Join-Path $outDir ($name+'-'+[Guid]::NewGuid().ToString('N')+'.tmp')
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $archive=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($file in $items){
            $entry='青笺Codex/'+[IO.Path]::GetFileName($file)
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file,$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
    $archive=[IO.Compression.ZipFile]::OpenRead($temp)
    try {
        if($archive.Entries.Count -ne $items.Count){throw 'Unexpected entries found'}
        foreach($file in $items){
            $entry=$archive.GetEntry('青笺Codex/'+[IO.Path]::GetFileName($file))
            $data=$entry.Open()
            try { $hash=(Get-FileHash -Algorithm SHA256 -InputStream $data).Hash }
            finally { $data.Dispose() }
            if($hash -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash){throw ('Invalid entry: '+$file)}
            Write-Output ('Verified '+$entry.FullName+' '+$entry.Length)
        }
    } finally { $archive.Dispose() }
    # Windows PowerShell binds $null to an invalid empty backup path here.
    if([IO.File]::Exists($zip)){[IO.File]::Replace($temp,$zip,[System.Management.Automation.Language.NullString]::Value)}
    else {[IO.File]::Move($temp,$zip)}
    Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List Path,Hash
} finally { Pop-Location }
