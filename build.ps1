param([switch]$Harness, [switch]$Voice)
if ($Voice -and $Harness) { throw 'Choose the standalone voice editor or the Harness app.' }
$filename=if ($Voice) {'Shuangling-Voice.exe'} elseif ($Harness) {'Shuangling-Harness.exe'} else {'Shuangling-Life.exe'}
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$cc=(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
New-Item -ItemType Directory -Path bin -Force | Out-Null
$opt=@('/nologo','/noconfig','/nostdlib+','/optimize+','/target:winexe','/platform:x64','/win32icon:frost.ico',"/out:bin\$filename",'/langversion:latest','/utf8output')
foreach($f in @('mscorlib','System','System.Core','System.Xaml','System.Web.Extensions','System.Drawing','System.Windows.Forms','Microsoft.CSharp','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')){$opt+="/r:$fx\$f.dll"}
$opt+='/resource:src\VoiceWindow.xaml,VoiceWindow.xaml'
$sources=Get-ChildItem src -Filter *.cs
if($Voice){
    $sources=$sources | Where-Object {$_.Name -in 'Actions.cs','VoiceWindow.cs','VoiceSettings.cs'}
    $packer=@($opt | Where-Object {$_ -notmatch '^/(out:|target:|win32icon:)'})
    $packer+='/target:exe','/out:bin\VoiceTests.exe'
    $testSources=@($sources.FullName)+@('tests\VoiceTests.cs')
    dotnet $cc @packer @testSources
    if ($LASTEXITCODE) {throw 'Voice test compilation failed'}
    & "$PSScriptRoot\bin\VoiceTests.exe" --pack
    if ($LASTEXITCODE) {throw 'Voice image extraction failed'}
    $opt+='/define:VOICE_ONLY'
    1..29 | ForEach-Object { $n=$_.ToString('00'); $opt+="/resource:bin\voice\$n.png,a$n" }
    $checks=@($opt | Where-Object {$_ -notmatch '^/(out:|target:|win32icon:)'})
    $checks+='/target:exe','/out:bin\VoiceTests.exe','/main:VoiceTests'
    dotnet $cc @checks @testSources
    if ($LASTEXITCODE) {throw 'Voice test compilation failed'}
    & "$PSScriptRoot\bin\VoiceTests.exe"
    if ($LASTEXITCODE) {throw 'Voice checks failed'}
}else{
    $watch=@($opt | Where-Object {$_ -notmatch '^/(resource:|out:|target:|r:.*\\WPF\\)'})
    dotnet $cc @watch /target:exe /main:FollowTests /out:bin\FollowTests.exe follow\Link.cs follow\Watcher.cs tests\FollowTests.cs
    if ($LASTEXITCODE) {throw 'Follow test compilation failed'}
    & "$PSScriptRoot\bin\FollowTests.exe"
    if ($LASTEXITCODE) {throw 'Follow state tests failed'}
    dotnet $cc @watch /deterministic+ /target:winexe /out:bin\Shuangling-Follow.exe follow\Link.cs follow\Watcher.cs
    if ($LASTEXITCODE) {throw 'Watcher build failed'}
    $opt+='/resource:bin\Shuangling-Follow.exe,follow.exe'
    $opt+='/resource:src\LifeWindow.xaml,LifeWindow.xaml'
    $sources+=Get-Item -LiteralPath follow\Link.cs
    Get-ChildItem store -Filter *.seq | ForEach-Object {$opt+="/resource:store\$($_.Name),a$($_.BaseName)"}
}
if($Harness){
    $opt+='/define:HARNESS'
    $opt+="/r:$fx\System.Runtime.Serialization.dll"
    $sources=@($sources | Where-Object {$_.Name -notin 'TaskFeed.cs','Usage.cs'}) + @(Get-ChildItem harness -Filter *.cs)
    # Keep the desktop app self-contained. Restore only pinned, hash-checked packages.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $deps=New-Item -ItemType Directory -Path bin\deps -Force
    foreach($dep in Import-Csv -LiteralPath "$PSScriptRoot\dependencies.csv"){
        $name=$dep.Package
        $ver=$dep.Version
        $cache=Join-Path $deps.FullName "$name.nupkg"
        if(!(Test-Path -LiteralPath $cache) -or (Get-FileHash -LiteralPath $cache).Hash -ne $dep.SHA256){
            Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/$name/$ver/$name.$ver.nupkg" -OutFile $cache
        }
        if((Get-FileHash -LiteralPath $cache).Hash -ne $dep.SHA256){throw "Unexpected package hash for $name"}
        $zip=[IO.Compression.ZipFile]::OpenRead($cache)
        try {
            $entry=$zip.GetEntry($dep.Assembly)
            $dll=Join-Path $deps.FullName $entry.Name
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dll,$true)
            $opt+="/r:$dll"
            $opt+="/resource:$dll,lib.$($entry.Name)"
        } finally { $zip.Dispose() }
    }
    $opt+='/resource:THIRD-PARTY-NOTICES.txt,licenses'
    # Verify the reader on generated fixtures, without launching the WPF pet.
    $checks=@($opt | Where-Object {$_ -notmatch '^/(resource:(store|THIRD|src|bin)|out:|target:|win32icon:|r:.*\\WPF\\)'})
    $checks+='/target:exe','/out:bin\SessionFormatTests.exe'
    $testSources=@('src\TaskModel.cs','tests\SessionFormatTests.cs') + @(Get-ChildItem harness -Filter *.cs | ForEach-Object FullName)
    dotnet $cc @checks @testSources
    if ($LASTEXITCODE -ne 0) {throw 'Session test compilation failed'}
    & "$PSScriptRoot\bin\SessionFormatTests.exe"
    if ($LASTEXITCODE -ne 0) {throw 'Harness session tests failed'}
}
$sources=$sources | ForEach-Object FullName
if(!$Voice -and !$Harness){
    # Simulated clock and task events. Render the panel off screen without opening a desktop pet.
    $checks=@($opt | Where-Object {$_ -notmatch '^/(out:|target:|win32icon:)'})
    $checks+='/target:exe','/out:bin\LifeTests.exe','/main:LifeTests'
    dotnet $cc @checks @sources tests\LifeTests.cs tests\MotionTests.cs tests\ChoreographyTests.cs
    if ($LASTEXITCODE) {throw 'Companion test compilation failed'}
    & "$PSScriptRoot\bin\LifeTests.exe"
    if ($LASTEXITCODE) {throw 'Companion checks failed'}
}
dotnet $cc @opt @sources
if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
Get-Item "bin\$filename" | Select-Object Name,Length
