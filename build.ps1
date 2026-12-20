# Builds this mod and installs it into UCU's Mods folder, in its own folder (Mods\<mod name>).
# Run: right-click > Run with PowerShell, or in a terminal:  .\build.ps1
# Other UCU folder:  .\build.ps1 -GameDir "E:\SteamLibrary\steamapps\common\BATTLETECH-UCU"
# UCU 3.x elsewhere:  .\build.ps1 -Game3Dir "E:\SteamLibrary\steamapps\common\BATTLETECH-UCU-U7" (default: tools\deploy.ps1's)
# -NoPause skips the "Press Enter" prompt; -NoDeploy only builds (and writes dist\).
# The build uses the BattletechUCU Shared repo beside this one; it is cloned there if missing.
param(
    [string]$GameDir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU',
    [string]$Game3Dir,
    [switch]$NoDeploy,
    [switch]$NoPause
)
$ErrorActionPreference = 'Stop'
$shared = Join-Path (Split-Path $PSScriptRoot -Parent) 'Mods.BattletechUCU.Shared'
if (-not (Test-Path (Join-Path $shared 'tools\build-mod.ps1'))) {
    Write-Host "Getting BattletechUCU Shared into $shared"
    git clone https://github.com/mindattic/Mods.BattletechUCU.Shared.git $shared
    if ($LASTEXITCODE -ne 0) { Write-Host 'Could not get Shared. Install git, or clone it beside this folder.' -ForegroundColor Red; exit 1 }
}
# Shared's build-mod.ps1 hands it to the Deploy target (MBUS-T19). -Game3Dir '' leaves UCU 3.x out: sent as 'none', since an
# empty one isn't passed on at all and deploy.ps1 would install into its default UCU 3.x folder.
$more = @{}; if ($PSBoundParameters.ContainsKey('Game3Dir')) { $more.Game3Dir = $(if ($Game3Dir) { $Game3Dir } else { 'none' }) }
& (Join-Path $shared 'tools\build-mod.ps1') -ModDir $PSScriptRoot -GameDir $GameDir -NoDeploy:$NoDeploy -NoPause:$NoPause @more
exit $LASTEXITCODE
