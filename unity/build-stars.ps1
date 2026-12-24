# Builds the star shader's bundles in Unity and installs them into GameData\PhoenixA\Shaders; or draws pictures with it.
#   .\unity\build-stars.ps1                                  (builds for every system Unity has build support for)
#   .\unity\build-stars.ps1 -Picture stars.png -Poses 'yellow:Yul:10:4','red:Rho:12:30:0.9'
# Needs Unity 2019.4.18f1, the version KSP 1.12.5 runs on, licensed once. Windows needs nothing more; for macOS and
# Linux add "Mac Build Support" and "Linux Build Support" to that Unity. Without them those systems are skipped, and
# the plugin draws the stars there without the shader.
param([string]$Unity, [string]$GameData, [string]$Picture, [string[]]$Poses, [int]$Width = 480, [int]$Height = 360)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path $here -Parent
if (-not $GameData) { $GameData = Join-Path $root 'GameData' }

if (-not $Unity) {
    $Unity = @("C:\Program Files\Unity\Hub\Editor\2019.4.18f1\Editor\Unity.exe", "C:\Program Files\Unity\Editor\Unity.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Unity -or -not (Test-Path $Unity)) { throw 'Unity.exe not found: install Unity 2019.4.18f1 or pass -Unity <path>' }

# the pictures are drawn with the plugin's own engine-free code, copied in fresh every time
$plugin = Join-Path $here 'Assets\Editor\Plugin'
Remove-Item $plugin -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $plugin | Out-Null
foreach ($file in 'SkyMath', 'SkyShapes', 'JetKnots', 'SkyTextures', 'SkyCorona', 'StarBuild', 'SkySurface', 'SkyWind', 'SkyGas', 'SkyEruptions', 'SkyActivity', 'SkyFlare', 'SkyArt', 'StarImpostor', 'StarOrder') {
    Copy-Item (Join-Path $root "src\plugin\$file.cs") $plugin
}
Copy-Item (Join-Path $root 'tests\RecordingMesh.cs') $plugin

$log = Join-Path $here 'build-stars.log'
$out = Join-Path $here 'Assets\Bundles\Stars'
$method = if ($Picture) { 'PhoenixStarKit.Preview' } else { 'PhoenixStarKit.Build' }
$arguments = @('-batchmode', '-quit', '-projectPath', "`"$here`"", '-executeMethod', $method, '-logFile', "`"$log`"")
if ($Picture) {
    if (Test-Path $Picture) { Remove-Item $Picture -Force }
    $Picture = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Picture)
    $arguments += '-phoenixPicture', "`"$Picture`"", '-phoenixPoses', "`"$($Poses -join ';')`"", '-phoenixWidth', $Width, '-phoenixHeight', $Height
} else {
    Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
}
# not Start-Process -Wait: that also waits for Unity's licensing helpers, which outlive the editor and hang the script
$p = Start-Process -FilePath $Unity -PassThru -ArgumentList $arguments
if (-not $p.WaitForExit(900000)) { $p.Kill(); throw "Unity did not finish within 15 minutes; read $log" }

$bad = Select-String -Path $log -Pattern 'Shader error|error CS\d+|Exception:' | Select-Object -First 8
if ($bad -or $p.ExitCode -ne 0) { $bad | ForEach-Object Line; throw "Unity failed (exit $($p.ExitCode)); read $log" }
if ($Picture) {
    if (-not (Test-Path $Picture)) { throw "no picture; read $log" }
    "picture: $Picture"
    return
}

Select-String -Path $log -Pattern '\[PhoenixStarKit\]' | ForEach-Object Line
$dest = Join-Path $GameData 'PhoenixA\Shaders'
New-Item -ItemType Directory -Force $dest | Out-Null
$built = 0
foreach ($system in 'windows', 'macosx', 'linux') {
    $bundle = Join-Path $out "$system\phoenixa-stars"
    $installed = Join-Path $dest "phoenixa-stars-$system.shaderbundle"
    if (Test-Path $bundle) {
        Copy-Item $bundle $installed -Force
        $built++
    } elseif (Test-Path $installed) {
        Write-Warning "$installed was not rebuilt: it may be older than the shader"
    }
}
if (-not $built) { throw "nothing was built; read $log" }
"installed $built shader bundle(s) into $dest"
