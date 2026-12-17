# A real second co-op player on this PC (MOD7-T5): no second PC, no VM, no port forwarding.
#
# Makes (or refreshes) a second copy of BATTLETECH UCU beside the real one. The 35 GB of game data and ModSupport are
# linked (junctions), not copied; the small files and the Mods folder are real copies, so this copy's ModTek has its own
# one-game-per-folder lock and both games can run at once. coop-second-player.txt in its folder makes SeamlessCoop play
# it as another player (its own id and callsign, in memory only; it never saves the profile or a game: both copies share
# your save folder). Host co-op in the real game, then in this copy join by Direct Address 127.0.0.1 (port 16052): it
# never leaves the PC.
#
#   tools\second-player.ps1                     make or refresh the copy (run again after every deploy: it copies Mods)
#   tools\second-player.ps1 -Launch             ...and start it
#   tools\second-player.ps1 -Launch -AutoPlay   ...with the Auto.GamePlay bridge on ws://localhost:8081/agp
#   tools\second-player.ps1 -Remove             delete the copy (the links only; the real game is untouched)
#   tools\second-player.ps1 -CopyDir D:\Games\BATTLETECH-UCU-P3 -Name 'Player 3' -Launch -AutoPlay -AgpPort 8082
#                                               a third player (each copy its own folder, name and bridge port)
param(
    [string]$GameDir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU',
    [string]$CopyDir = 'D:\Games\BATTLETECH-UCU-P2',
    [string]$Name = 'Player 2',
    [switch]$Launch,
    [switch]$AutoPlay,
    [int]$AgpPort = 8081,
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'

if ($Remove) {
    if (Test-Path $CopyDir) {
        # Junctions first, without following them, so the real game data is never touched.
        Get-ChildItem $CopyDir -Recurse -Force -Attributes ReparsePoint -EA SilentlyContinue | ForEach-Object { [IO.Directory]::Delete($_.FullName) }
        Remove-Item $CopyDir -Recurse -Force
    }
    Write-Host "Removed $CopyDir"; exit 0
}

if (-not (Test-Path (Join-Path $GameDir 'BattleTech.exe'))) { throw "No BATTLETECH UCU at $GameDir" }
if ((Resolve-Path $GameDir).Path -eq [IO.Path]::GetFullPath($CopyDir)) { throw 'The copy must be another folder' }
$p2 = Get-Process BattleTech -EA SilentlyContinue | Where-Object { $_.Path -like "$CopyDir*" }
if ($p2) { throw "The second copy is running (pid $($p2.Id)): close it first" }
New-Item -ItemType Directory -Force $CopyDir | Out-Null

# The big, read-only folders: linked.
foreach ($big in 'BattleTech_Data', 'ModSupport') {
    $dst = Join-Path $CopyDir $big
    if (-not (Test-Path $dst)) { New-Item -ItemType Junction -Path $dst -Target (Join-Path $GameDir $big) | Out-Null }
}

# The small folders and the files beside the exe (doorstop, UnityPlayer, ...): copied.
foreach ($small in 'D3D12', 'MechPainter', 'MonoBleedingEdge') {
    $src = Join-Path $GameDir $small
    if (Test-Path $src) {
        robocopy $src (Join-Path $CopyDir $small) /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Copying $small failed (robocopy $LASTEXITCODE)" }
    }
}
Get-ChildItem $GameDir -File -Force | Where-Object { $_.Extension -notin '.log', '.old' } | Copy-Item -Destination $CopyDir -Force

# Mods: a real copy (this copy's own ModTek and lock), the junctions in it (the CAB packs) as junctions, its own .modtek.
$mods = Join-Path $GameDir 'Mods'; $modsCopy = Join-Path $CopyDir 'Mods'
robocopy $mods $modsCopy /MIR /XJ /XD (Join-Path $mods '.modtek') /XF *.log /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying Mods failed (robocopy $LASTEXITCODE)" }
Get-ChildItem $mods -Force -Attributes ReparsePoint | ForEach-Object {
    $dst = Join-Path $modsCopy $_.Name
    if (-not (Test-Path $dst)) { New-Item -ItemType Junction -Path $dst -Target ([string]$_.Target) | Out-Null }
}

Set-Content -LiteralPath (Join-Path $CopyDir 'coop-second-player.txt') -Value $Name -Encoding ascii
Write-Host "Second player copy ready: $CopyDir (plays as `"$Name`")"

if ($Launch) {
    $exe = Join-Path $CopyDir 'BattleTech.exe'
    $log = Join-Path $CopyDir 'Player-P2.log'
    if ($AutoPlay) { $env:BATTLETECHUCU_AGP = '1'; $env:BATTLETECHUCU_AGP_URL = "ws://localhost:$AgpPort/agp" }
    $proc = Start-Process $exe -WorkingDirectory $CopyDir -ArgumentList '-logFile', "`"$log`"" -PassThru
    Remove-Item Env:BATTLETECHUCU_AGP, Env:BATTLETECHUCU_AGP_URL -EA SilentlyContinue
    Write-Host "Started the second player (pid $($proc.Id)); its Unity log: $log"
}

exit 0
