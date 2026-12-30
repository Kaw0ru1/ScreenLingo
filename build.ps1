param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$winmd = Join-Path $env:WINDIR 'System32\WinMetadata'
$compiler = Join-Path $fx 'csc.exe'
if (-not (Test-Path $compiler)) { throw "Requires Windows x64 and .NET Framework 4.8" }
New-Item -ItemType Directory -Force -Path build | Out-Null
$refs = @('System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime',
    'System.Net.Http','System.Web.Extensions','System.Xaml','System.Drawing','System.Windows.Forms',
    'WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') |
    ForEach-Object { "/reference:$fx\$_.dll" }
$refs += @('Windows.Foundation','Windows.Media','Windows.Globalization','Windows.Graphics','Windows.Storage') |
    ForEach-Object { "/reference:$winmd\$_.winmd" }
$files = @(Get-ChildItem src -Filter *.cs | Select-Object -ExpandProperty FullName)
$common = @('/nologo','/utf8output','/optimize+','/platform:x64','/codepage:65001','/warn:4','/warnaserror+') + $refs
if (Test-Path src\Window.xaml) { $common += '/resource:src\Window.xaml,ScreenLingo.Window.xaml' }
if (Test-Path src\app.manifest) { $common += '/win32manifest:src\app.manifest' }
if ($Test) {
    & $compiler @common /target:exe /out:build\Checks.exe /main:ScreenLingo.Checks @files tests\Checks.cs tests\DesktopCheck.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & .\build\Checks.exe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
} else {
    & $compiler @common /target:winexe /out:build\ScreenLingo.exe @files
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Get-Item build\ScreenLingo.exe | Select-Object Name,Length
}
