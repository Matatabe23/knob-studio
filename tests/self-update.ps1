$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\dist'
$dir = Join-Path $root ('Test update ' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$flags = @('/nologo','/r:System.Web.Extensions.dll',"$PSScriptRoot\..\windows\Updater.cs","$PSScriptRoot\SelfUpdate.cs")
Push-Location $dir
try {
    & $compiler '/out:My local copy.exe' @flags
    if ($LASTEXITCODE) {throw 'Failed to build old version'}
    & $compiler /define:NEXT /out:KnobStudio.exe @flags
    if ($LASTEXITCODE) {throw 'Failed to build new version'}
    $old = (Get-FileHash 'My local copy.exe').Hash
    & '.\My local copy.exe' corrupt
    if ($LASTEXITCODE -or (Get-FileHash 'My local copy.exe').Hash -ne $old) {throw 'Tampering not blocked'}
    New-Item -Path refuse -ItemType File | Out-Null
    & '.\My local copy.exe' reject
    if ($LASTEXITCODE -or (Get-FileHash 'My local copy.exe').Hash -ne $old) {throw 'Rollback failed'}
    Rename-Item -LiteralPath refuse -NewName refused
    & '.\My local copy.exe'
    if ($LASTEXITCODE) {throw 'Installation failed'}
    for($i=0; $i -lt 100 -and !(Test-Path restarted); $i++){Start-Sleep -Milliseconds 100}
    if (!(Test-Path restarted) -or (Get-Content restarted) -ne (Resolve-Path 'My local copy.exe').Path) {throw 'Restart failed'}
    if ((Get-FileHash 'My local copy.exe').Hash -ne (Get-FileHash KnobStudio.exe).Hash) {throw 'Unexpected file installed'}
    if (Get-ChildItem -Filter '*.old') {throw 'Unexpected backup'}
    Write-Output 'Passed real EXE replacement, restart, digest rejection, rollback and cleanup'
} finally {Pop-Location}
