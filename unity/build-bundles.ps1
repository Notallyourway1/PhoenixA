# Builds the ScaledDecorator prefabs in Unity and installs them into GameData\PhoenixA.
#   .\unity\build-bundles.ps1                 (finds Unity 2019.4.18f1 in the usual places)
#   .\unity\build-bundles.ps1 -Unity "D:\Unity\Editor\Unity.exe"
# Needs Unity 2019.4.18f1 (the version KSP 1.12.5 runs on: a bundle from any other version can crash the game),
# signed in and licensed once through the editor or Unity Hub. Nothing is written into GameData unless the build works.
param([string]$Unity, [string]$GameData)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path $here -Parent
if (-not $GameData) { $GameData = Join-Path (Split-Path $root -Parent) 'GameData' }

if (-not $Unity) {
    $Unity = @("C:\Program Files\Unity\Hub\Editor\2019.4.18f1\Editor\Unity.exe", "C:\Program Files\Unity\Editor\Unity.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Unity -or -not (Test-Path $Unity)) { throw 'Unity.exe not found: install Unity 2019.4.18f1 or pass -Unity <path>' }

# the prefabs are sized from the sky's own settings, so they stay the same size as the jets the plugin draws
$sky = Join-Path $root 'GameData\PhoenixA\Configs\Sky.cfg'
function Get-SkyNumber([string]$Key) {
    $m = Select-String -Path $sky -Pattern "^\s*$Key\s*=\s*([0-9.eE+\-]+)" | Select-Object -First 1
    if (-not $m) { throw "Sky.cfg has no $Key" }
    $m.Matches[0].Groups[1].Value
}
$sizes = @('-phoenixHorizon', (Get-SkyNumber 'horizonRadius'), '-phoenixNorth', (Get-SkyNumber 'northJetLength'),
           '-phoenixSouth', (Get-SkyNumber 'southJetLength'), '-phoenixOpening', (Get-SkyNumber 'jetOpening'),
           '-phoenixWobble', (Get-SkyNumber 'jetWobble'))

$log = Join-Path $here 'build.log'
Remove-Item (Join-Path $here 'Assets\Bundles') -Recurse -Force -ErrorAction SilentlyContinue
# not Start-Process -Wait: that also waits for Unity's licensing helper processes, which outlive the editor and hang the script
$p = Start-Process -FilePath $Unity -PassThru -ArgumentList (@('-batchmode', '-quit', '-projectPath', "`"$here`"", '-executeMethod', 'PhoenixBundleBuilder.Build', '-logFile', "`"$log`"") + $sizes)
if (-not $p.WaitForExit(900000)) { $p.Kill(); throw "Unity did not finish within 15 minutes; read $log" }
$bundle = Join-Path $here 'Assets\Bundles\phoenixa.unity3d'
if ($p.ExitCode -ne 0 -or -not (Test-Path $bundle)) { throw "Unity build failed (exit $($p.ExitCode)); read $log" }

$dest = Join-Path $GameData 'PhoenixA\ScaledDecorator'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item $bundle (Join-Path $dest 'phoenixa.unity3d') -Force
foreach ($prefab in 'PhoenixA_Jets', 'PhoenixA_Dust') {
    # the config is only written once the bundle is in place: ScaledDecorator fails on a missing bundle.
    # It also needs the black hole itself: without Singularity or KopernicusExpansion the body PhoenixA does not exist.
    @"
ScaledDecoratorObject:NEEDS[ScaledDecorator,Singularity,KopernicusExpansion]
{
	assetBundle = PhoenixA/ScaledDecorator/phoenixa.unity3d
	prefab = $prefab
	parent = PhoenixA
	rotatesWithParent = false
	localPosition = 0,0,0
	scale = 1,1,1
}
"@ | Set-Content -Path (Join-Path $dest "$prefab.cfg") -Encoding UTF8
}
"installed bundle and 2 configs into $dest"
