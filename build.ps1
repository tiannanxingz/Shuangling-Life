param([switch]$Harness)
$filename=if ($Harness) {'Shuangling-Harness.exe'} else {'Shuangling-Life.exe'}
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$cc=(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
New-Item -ItemType Directory -Path bin -Force | Out-Null
$opt=@('/nologo','/noconfig','/nostdlib+','/optimize+','/target:winexe','/platform:x64','/win32icon:frost.ico',"/out:bin\$filename",'/langversion:latest','/utf8output')
foreach($f in @('mscorlib','System','System.Core','System.Xaml','System.Web.Extensions','System.Drawing','System.Windows.Forms','Microsoft.CSharp','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')){$opt+="/r:$fx\$f.dll"}
Get-ChildItem store -Filter *.seq | ForEach-Object {$opt+="/resource:store\$($_.Name),a$($_.BaseName)"}
$sources=Get-ChildItem src -Filter *.cs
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
    $checks=@($opt | Where-Object {$_ -notmatch '^/(resource:(store|THIRD)|out:|target:|win32icon:|r:.*\\WPF\\)'})
    $checks+='/target:exe','/out:bin\SessionFormatTests.exe'
    $testSources=@('src\TaskModel.cs','tests\SessionFormatTests.cs') + @(Get-ChildItem harness -Filter *.cs | ForEach-Object FullName)
    dotnet $cc @checks @testSources
    if ($LASTEXITCODE -ne 0) {throw 'Session test compilation failed'}
    & "$PSScriptRoot\bin\SessionFormatTests.exe"
    if ($LASTEXITCODE -ne 0) {throw 'Harness session tests failed'}
}
$sources=$sources | ForEach-Object FullName
dotnet $cc @opt @sources
if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
Get-Item "bin\$filename" | Select-Object Name,Length
