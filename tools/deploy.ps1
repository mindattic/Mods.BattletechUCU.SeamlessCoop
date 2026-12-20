# /deploy for SeamlessCoop (owner, 2026-12-12, MOD7-T46: "make it dist\ zip this and then put it in the Mods folder
# unzipped"; "make sure it deletes the old folder before it extracts the new folder"; "so there is no possibility of
# conflict"). The game gets exactly what dist\ holds, and nothing left over from an earlier build.
#
#   1. Builds the mod (Release; skipped with -NoBuild, as the csproj's Deploy target calls it). The csproj's CoopPackage
#      writes dist\Mods.BattletechUCU.SeamlessCoop.v<build>.zip holding the folder Mods.BattletechUCU.SeamlessCoop (MOD7-T47).
#   2. Every other folder of this mod in Mods\ (Mods.BattletechUCU.SeamlessCoop.<release> from before MOD7-T47, and the
#      old mods it replaces and the short-lived SeamlessCoop folder: OldModFolders in the csproj) hands its player data to the new folder and is removed (Shared's
#      adopt-mod-folders.ps1).
#   3. The zip is extracted into a work folder in Mods\ first; then Mods\Mods.BattletechUCU.SeamlessCoop is deleted and the new folder put in its place. The player's own data in it is put back:
#      modstate.json (ModTek's on/off for the mod) and imported\.
#   4. Checks the installed files are byte for byte the zip's.
# Steps 2-4 run for each UCU install (MOD7-T101, owner 2026-12-16: "always maintain both versions"): GameDir (UCU 2.x)
# and Game3Dir (UCU 3.x, Unity 7), the same zip in both; an install that isn't there is skipped; -Game3Dir '' leaves 3.x out.
#
# The games must be closed (they hold the DLL open). Run:  powershell -File tools\deploy.ps1 [-GameDir <UCU 2.x folder>] [-Game3Dir <UCU 3.x folder>] [-NoBuild]
param([string]$GameDir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU',
      [string]$Game3Dir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU-U7',
      [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
if ($Game3Dir -eq 'none') { $Game3Dir = '' } # build.ps1 -Game3Dir '': UCU 3.x left out
$repo = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $repo 'Mods.BattletechUCU.SeamlessCoop.csproj'
[xml]$xml = Get-Content -LiteralPath $proj
$modName = @($xml.Project.PropertyGroup.ModName | Where-Object { $_ })[0]
$oldNames = @(@($xml.Project.PropertyGroup.OldModFolders | Where-Object { $_ })[0] -split ';' | Where-Object { $_ })
$folder = $modName # the folder is always the mod's name, as its DLL (owner, 2026-12-12)

if (Get-Process BattleTech -ErrorAction SilentlyContinue) { Write-Host 'BattleTech is running: close the game first (it holds the mod DLL open).' -ForegroundColor Red; exit 1 }

if ($NoBuild) { Write-Host '1. Built already (-NoBuild)' }
else {
    Write-Host "1. Building $modName"
    & dotnet build $proj -c Release -nologo -v q -p:GameDir="$GameDir"
    if ($LASTEXITCODE -ne 0) { Write-Host 'Build failed: nothing installed.' -ForegroundColor Red; exit 1 }
}
$zips = @(Get-ChildItem -LiteralPath (Join-Path $repo 'dist') -Filter "$modName.v*.zip")
if ($zips.Count -ne 1) { Write-Host "dist\ should hold exactly one $modName.v<build>.zip; it holds $($zips.Count)" -ForegroundColor Red; exit 1 }
$zip = $zips[0].FullName
Write-Host "   $zip"

# The zip's version.csv (header SeamlessCoop,UCU2.x,UCU3.x, then v122,2.4.10-5B,3.0.5-1B; MOD7-T106): the releases it was
# checked against, compared with each game's own BattleTech_Data\build-label.txt below, so a UCU update isn't missed.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$csvZip = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entry = $csvZip.GetEntry("$folder/version.csv")
    $csvRows = if ($entry) { $r = New-Object IO.StreamReader($entry.Open()); try { @($r.ReadToEnd() -split "`r?`n" | Where-Object { $_ }) } finally { $r.Dispose() } } else { @() }
} finally { $csvZip.Dispose() }
$csv = if ($csvRows.Count -ge 2) { $csvRows[1].Split(',') } else { @() }

function Install-Into([string]$Game) {
$mods = Join-Path $Game 'Mods'
$target = Join-Path $mods $folder
Write-Host "== $Game"
$is3 = (Test-Path -LiteralPath (Join-Path $Game 'Managed')) -and (Test-Path -LiteralPath (Join-Path $Game 'CoreCLR'))
$label = Join-Path $Game 'BattleTech_Data\build-label.txt'
$installed = if (Test-Path -LiteralPath $label) { (Get-Content -LiteralPath $label -TotalCount 1).Trim() } else { '' }
$checked = if ($csv.Count -ge 3) { $csv[$(if ($is3) { 2 } else { 1 })].Trim() } else { '' }
if ($installed -and $checked -and $installed -ne $checked) {
    Write-Host ("   UCU here is $installed, but this build was checked against $checked (TARGET_VERSION.txt line " + $(if ($is3) { 2 } else { 1 }) + "): check the mod against $installed, then update TARGET_VERSION.txt (NOTES.md)") -ForegroundColor Yellow
}
Write-Host '2. Other folders of this mod'
$adopt = Join-Path $repo '..\Mods.BattletechUCU.Shared\tools\adopt-mod-folders.ps1'
foreach ($name in @($oldNames) + $modName) { & $adopt -ModsDir $mods -ModName $name -Keep $folder }

Write-Host "3. Replacing $target"
# A work folder in Mods\ itself: on the game's drive, so folders are moved there, never across drives (Windows
# PowerShell refuses to move a folder to another drive, and TEMP may be elsewhere). The zip is extracted into it first,
# so a bad zip or a full disk stops before the installed mod is touched; then the old folder is deleted and the new one
# put in its place, still nothing left over from an earlier build.
$work = Join-Path $mods ('.seamlesscoop-deploy-' + [guid]::NewGuid().ToString('N'))
$keep = Join-Path $work 'keep'
New-Item -ItemType Directory $keep | Out-Null
try {
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $work 'new') -Force
    $fresh = Join-Path $work "new\$folder"
    if (-not (Test-Path -LiteralPath $fresh)) { throw "the zip did not hold the folder $folder" }
    Write-Host '   zip extracted'
    foreach ($item in 'modstate.json', 'imported') {
        $p = Join-Path $target $item
        if (Test-Path -LiteralPath $p) { Move-Item -LiteralPath $p -Destination (Join-Path $keep $item); Write-Host "   kept $item" }
    }
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force; Write-Host '   old folder deleted' }
    Move-Item -LiteralPath $fresh -Destination $target
}
finally {
    foreach ($item in Get-ChildItem -LiteralPath $keep -Force) {
        New-Item -ItemType Directory -Force $target | Out-Null
        Move-Item -LiteralPath $item.FullName -Destination (Join-Path $target $item.Name) -Force
    }
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host '4. Checking'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
$bad = 0
try {
    foreach ($entry in $archive.Entries | Where-Object { $_.Name }) {
        $installed = Join-Path $mods ($entry.FullName -replace '/', '\')
        $stream = $entry.Open()
        try { $sha = [Security.Cryptography.SHA256]::Create(); $want = [BitConverter]::ToString($sha.ComputeHash($stream)) } finally { $stream.Dispose() }
        $have = if (Test-Path -LiteralPath $installed) { (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -replace '(..)(?!$)', '$1-' } else { '' }
        if ($have -ne $want) { Write-Host "   differs: $($entry.FullName)" -ForegroundColor Red; $bad++ }
    }
}
finally { $archive.Dispose() }
if ($bad -gt 0) { return $false }
Write-Host "Deployed: $target is $($zips[0].Name)'s $folder" -ForegroundColor Green
return $true
}

$failed = 0; $done = 0
foreach ($game in @($GameDir, $Game3Dir) | Where-Object { $_ } | Select-Object -Unique) {
    if (-not (Test-Path -LiteralPath (Join-Path $game 'Mods'))) { Write-Host "== $game`n   no UCU install with a Mods folder here: skipped"; continue }
    if ((Install-Into $game | Select-Object -Last 1) -ne $true) { $failed++ } else { $done++ } # the function's last output is its result
}
if ($done -eq 0 -and $failed -eq 0) { Write-Host "No Mods folder in $GameDir or $Game3Dir" -ForegroundColor Red; exit 1 }
if ($failed -gt 0) { exit 1 }
