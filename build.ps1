$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$cc=(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
New-Item -ItemType Directory -Path bin -Force | Out-Null
$opt=@('/nologo','/noconfig','/nostdlib+','/optimize+','/target:winexe','/platform:x64','/win32icon:frost.ico','/out:bin\Shuangling-Life.exe','/langversion:latest','/utf8output')
foreach($f in @('mscorlib','System','System.Core','System.Xaml','System.Web.Extensions','System.Drawing','System.Windows.Forms','Microsoft.CSharp','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')){$opt+="/r:$fx\$f.dll"}
Get-ChildItem store -Filter *.seq | ForEach-Object {$opt+="/resource:store\$($_.Name),a$($_.BaseName)"}
$sources=Get-ChildItem src -Filter *.cs | ForEach-Object FullName
dotnet $cc @opt @sources
if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
Get-Item bin\Shuangling-Life.exe | Select-Object Name,Length
