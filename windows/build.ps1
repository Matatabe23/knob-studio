$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $output = Join-Path $PSScriptRoot '..\dist'
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $flags = @('/nologo','/codepage:65001','/optimize+','/platform:anycpu')
    $testExe = Join-Path $output 'Simulation.exe'
    & $compiler @flags "/out:$testExe" /r:System.Web.Extensions.dll Model.cs Portable.cs Tools.cs PcAction.cs Updater.cs ..\tests\Simulation.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Protocol simulation failed' }
    $sources = 'Hid.cs','Model.cs','Ui.cs','Actions.cs','Main.cs','PcAction.cs','Runtime.cs','PcEditor.cs','Volume.cs','Clicker.cs','Startup.cs','Updater.cs','DeviceWatcher.cs','Presets.cs','Portable.cs','Memory.cs','Audio.cs','Tools.cs','ToolRunner.cs','ToolEditor.cs'
    $refs = '/r:PresentationCore.dll,WindowsBase.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Security.dll,System.Web.Extensions.dll'
    $smoke = Join-Path $output 'EditorSmoke.exe'
    & $compiler @flags /target:exe "/out:$smoke" /main:EditorSmoke "/lib:$framework\WPF" $refs @sources ..\tests\EditorSmoke.cs ..\tests\ToolTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Editor test compilation failed' }
    & $smoke
    if ($LASTEXITCODE -ne 0) { throw 'Offline editor check failed' }
    $app = Join-Path $output 'KnobStudio.exe'
    & $compiler @flags /target:winexe "/out:$app" /win32manifest:manifest.xml /win32icon:studio.ico "/lib:$framework\WPF" $refs @sources
    if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed' }
    Get-Item -LiteralPath $app
} finally {
    Pop-Location
}
