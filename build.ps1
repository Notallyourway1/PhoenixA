# Build and test the Phoenix A pack with the C# compiler that ships with Windows.
#   .\build.ps1 test       run all tests
#   .\build.ps1 textures   regenerate the original textures
#   .\build.ps1 plugin     compile PhoenixSky.dll into GameData\PhoenixA\Plugins
#   .\build.ps1 stars      regenerate Configs\Stars.cfg from tools\make-stars.ps1
# The plugin is built against a KSP install: this folder's parent, or -Ksp <folder>, or the KSP_DIR variable. If that
# game was upgraded and keeps its 1.12.5 files in .retooled\original, those are used: it has to run on both.
param([ValidateSet('test', 'textures', 'plugin', 'stars', 'preview')][string]$Task = 'test', [string[]]$Poses, [string]$Only, [string]$Ksp)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not $Ksp) { $Ksp = if ($env:KSP_DIR) { $env:KSP_DIR } else { Split-Path $root -Parent } }
$managed = Join-Path $Ksp 'KSP_x64_Data\Managed'
$stock = Join-Path $Ksp '.retooled\original\KSP_x64_Data\Managed'       # the oldest game the plugin has to run on
if (-not (Test-Path "$stock\Assembly-CSharp.dll")) { $stock = $managed }
$out = Join-Path $env:TEMP 'phoenixa-build'
New-Item -ItemType Directory -Force $out | Out-Null

function Invoke-Csc([string[]]$CscArgs) {
    & $csc /nologo @CscArgs
    if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
}

# Compiling is not enough: every call in the built file has to exist in each game it is meant for
function Test-Bindings([string]$Dll) {
    foreach ($game in @($stock, $managed) | Select-Object -Unique) {
        if (-not (Test-Path "$game\Assembly-CSharp.dll")) { "plugin calls not checked: no game at $game"; continue }
        & "$root\tools\check-bindings.ps1" -Dll $Dll -Managed $game
        if ($LASTEXITCODE -eq 1) { throw "the plugin calls something this game lacks: $game" }
    }
}

switch ($Task) {
    'stars' {
        & "$root\tools\make-stars.ps1"
    }
    'test' {
        $src = @(Get-ChildItem "$root\tests" -Filter *.cs | ForEach-Object FullName)
        $src += "$root\src\plugin\SkyMath.cs", "$root\src\plugin\SkyShapes.cs", "$root\src\plugin\SkyTextures.cs", "$root\src\plugin\SkyCorona.cs", "$root\src\plugin\StarBuild.cs", "$root\src\plugin\SkyFlare.cs", "$root\src\plugin\SkyField.cs", "$root\src\plugin\SkySurface.cs", "$root\src\plugin\SkyGate.cs", "$root\src\plugin\SkyWind.cs", "$root\src\plugin\SkyGas.cs", "$root\src\plugin\SkyEruptions.cs", "$root\src\plugin\SkyActivity.cs", "$root\src\plugin\SkyStream.cs", "$root\src\plugin\SkyShatter.cs", "$root\src\plugin\RubbleShade.cs", "$root\src\plugin\Tremors.cs", "$root\src\plugin\FarShape.cs", "$root\src\plugin\SkyEvents.cs", "$root\src\plugin\SkyRoutes.cs", "$root\src\plugin\StarImpostor.cs", "$root\src\plugin\StarOrder.cs", "$root\src\plugin\MapMemory.cs", "$root\src\plugin\StellarMath.cs", "$root\src\plugin\JetKnots.cs"
        $src +=@(Get-ChildItem "$root\src\texgen" -Filter *.cs -ErrorAction SilentlyContinue | Where-Object Name -ne 'Program.cs' | ForEach-Object FullName)
        Invoke-Csc (@('/target:exe', "/out:$out\tests.exe", '/r:System.Drawing.dll', '/warn:4') + $src)
        & "$out\tests.exe" $root
        if ($LASTEXITCODE -ne 0) { throw 'tests failed' }
        Test-Bindings "$root\GameData\PhoenixA\Plugins\PhoenixSky.dll"
    }
    'preview' {
        # .\build.ps1 preview -Poses 3e15,0,20 1e16,90,0 : draws the sky from those camera spots to preview.png
        $src = @("$root\tools\preview\Preview.cs", "$root\tests\RecordingMesh.cs", "$root\src\plugin\SkyMath.cs", "$root\src\plugin\SkyShapes.cs", "$root\src\plugin\SkyTextures.cs", "$root\src\plugin\SkyCorona.cs", "$root\src\plugin\StarBuild.cs", "$root\src\plugin\SkyFlare.cs", "$root\src\plugin\SkyField.cs", "$root\src\plugin\SkySurface.cs", "$root\src\plugin\SkyGate.cs", "$root\src\plugin\SkyWind.cs", "$root\src\plugin\SkyGas.cs", "$root\src\plugin\SkyEruptions.cs", "$root\src\plugin\SkyActivity.cs", "$root\src\plugin\SkyStream.cs", "$root\src\plugin\SkyShatter.cs", "$root\src\plugin\RubbleShade.cs", "$root\src\plugin\Tremors.cs", "$root\src\plugin\FarShape.cs", "$root\src\plugin\SkyEvents.cs", "$root\src\plugin\SkyRoutes.cs", "$root\src\plugin\StarImpostor.cs", "$root\src\plugin\StarOrder.cs", "$root\src\plugin\MapMemory.cs", "$root\src\plugin\JetKnots.cs", "$root\src\texgen\Noise.cs")
        Invoke-Csc (@('/target:exe', "/out:$out\preview.exe", '/r:System.Drawing.dll', '/optimize+') + $src)
        $png = Join-Path $out 'preview.png'
        & "$out\preview.exe" $png @Poses
        if ($LASTEXITCODE -ne 0) { throw 'preview failed' }
        "picture: $png"
    }
    'textures' {
        $src = @(Get-ChildItem "$root\src\texgen" -Filter *.cs | ForEach-Object FullName)
        Invoke-Csc (@('/target:exe', "/out:$out\texgen.exe", '/r:System.Drawing.dll', '/optimize+') + $src)
        # writes every map and Configs\Planets.cfg; -Only Name,Name limits it to those worlds (the config is always written)
        $texArgs = @("$root\GameData\PhoenixA\Textures\PluginData", "$root\GameData\PhoenixA\Configs")
        if ($Only) { $texArgs += $Only }
        & "$out\texgen.exe" @texArgs
        if ($LASTEXITCODE -ne 0) { throw 'texture generation failed' }
    }
    'plugin' {
        if (-not (Test-Path "$stock\Assembly-CSharp.dll")) { throw "no KSP at '$Ksp': pass -Ksp <folder> or set KSP_DIR" }
        $dest = "$root\GameData\PhoenixA\Plugins"
        New-Item -ItemType Directory -Force $dest | Out-Null
        $refs = 'mscorlib', 'System', 'System.Core', 'netstandard', 'Assembly-CSharp', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.AssetBundleModule', 'UnityEngine.ImageConversionModule', 'UnityEngine.InputLegacyModule', 'UnityEngine.ParticleSystemModule', 'UnityEngine.MathematicsModule', 'UnityEngine.ManagedKernelModule', 'Unity.Mathematics',
            'UnityEngine.IMGUIModule', 'UnityEngine.TextRenderingModule', 'UnityEngine.AnimationModule', 'UnityEngine.PhysicsModule', 'UnityEngine.UI' |
            Where-Object { Test-Path "$stock\$_.dll" } | ForEach-Object { "/r:$stock\$_.dll" }
        $src = @(Get-ChildItem "$root\src\plugin" -Filter *.cs | ForEach-Object FullName)
        Invoke-Csc (@('/target:library', "/out:$dest\PhoenixSky.dll", '/nostdlib+', '/noconfig', '/optimize+', '/warn:4') + $refs + $src)
        "built $dest\PhoenixSky.dll against $stock"
        Test-Bindings "$dest\PhoenixSky.dll"
    }
}
