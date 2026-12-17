# Builds this mod (and installs it into the game), then runs its tests: the rule tests, every patch target checked
# against UCU's Assembly-CSharp.dll, and the package checks (versions, dist zip).
# Then the checks against UCU's code once more against UCU 3.x (Game3Dir, when installed; MOD7-T101): the same DLL runs on both.
# Usage: .\test.ps1   or   .\test.ps1 -GameDir "E:\Games\BATTLETECH-UCU" [-Game3Dir "E:\Games\BATTLETECH-UCU-U7" | -Game3Dir '']
param([string]$GameDir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU',
      [string]$Game3Dir = 'D:\Games\Steam\steamapps\common\BATTLETECH-UCU-U7',
      [switch]$NoDeploy)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') -GameDir $GameDir -Game3Dir $Game3Dir -NoPause -NoDeploy:$NoDeploy
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$shared = Join-Path (Split-Path $PSScriptRoot -Parent) 'Mods.BattletechUCU.Shared'
& (Join-Path $shared 'tools\test-mod.ps1') -ModDir $PSScriptRoot -GameDir $GameDir
$code = $LASTEXITCODE
if ($Game3Dir -and (Test-Path -LiteralPath (Join-Path $Game3Dir 'Managed\Assembly-CSharp.dll'))) {
    Write-Host "Checking against UCU 3.x: $Game3Dir"
    $before = $env:UCU_DIR
    $env:UCU_DIR = $Game3Dir
    dotnet test (Join-Path $PSScriptRoot 'tests') -nologo --filter "FullyQualifiedName~PatchTargetTests|FullyQualifiedName~InviteFlowTests"
    if ($LASTEXITCODE -ne 0 -and $code -eq 0) { $code = $LASTEXITCODE }
    $env:UCU_DIR = $before
}
exit $code
