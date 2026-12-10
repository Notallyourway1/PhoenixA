# Build and test the Phoenix A pack with the C# compiler that ships with Windows.
#   .\build.ps1 test       run all tests
#   .\build.ps1 textures   regenerate the original textures
#   .\build.ps1 plugin     compile PhoenixSky.dll into GameData\PhoenixA\Plugins
#   .\build.ps1 stars      regenerate Configs\Stars.cfg from tools\make-stars.ps1
# The plugin is built against a KSP install: this folder's parent, or -Ksp <folder>, or the KSP_DIR variable.
param([ValidateSet('test', 'textures', 'plugin', 'stars', 'preview')][string]$Task = 'test', [string[]]$Poses, [string]$Only, [string]$Ksp)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not $Ksp) { $Ksp = if ($env:KSP_DIR) { $env:KSP_DIR } else { Split-Path $root -Parent } }
$managed = Join-Path $Ksp 'KSP_x64_Data\Managed'
$out = Join-Path $env:TEMP 'phoenixa-build'
New-Item -ItemType Directory -Force $out | Out-Null

function Invoke-Csc([string[]]$CscArgs) {
    & $csc /nologo @CscArgs
    if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
}

switch ($Task) {
    'stars' {
        & "$root\tools\make-stars.ps1"
    }
    'test' {
        $src = @(Get-ChildItem "$root\tests" -Filter *.cs | ForEach-Object FullName)
        $src += "$root\src\plugin\SkyMath.cs", "$root\src\plugin\SkyShapes.cs", "$root\src\plugin\SkyTextures.cs", "$root\src\plugin\SkyCorona.cs", "$root\src\plugin\SkyFlare.cs", "$root\src\plugin\SkyField.cs"
        $src += @(Get-ChildItem "$root\src\texgen" -Filter *.cs -ErrorAction SilentlyContinue | Where-Object Name -ne 'Program.cs' | ForEach-Object FullName)
        Invoke-Csc (@('/target:exe', "/out:$out\tests.exe", '/r:System.Drawing.dll', '/warn:4') + $src)
        & "$out\tests.exe" $root
        if ($LASTEXITCODE -ne 0) { throw 'tests failed' }
    }
    'preview' {
        # .\build.ps1 preview -Poses 3e15,0,20 1e16,90,0 : draws the sky from those camera spots to preview.png
        $src = @("$root\tools\preview\Preview.cs", "$root\tests\RecordingMesh.cs", "$root\src\plugin\SkyMath.cs", "$root\src\plugin\SkyShapes.cs", "$root\src\plugin\SkyTextures.cs", "$root\src\plugin\SkyCorona.cs", "$root\src\plugin\SkyFlare.cs", "$root\src\plugin\SkyField.cs", "$root\src\texgen\Noise.cs")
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
        if (-not (Test-Path "$managed\Assembly-CSharp.dll")) { throw "no KSP at '$Ksp': pass -Ksp <folder> or set KSP_DIR" }
        $dest = "$root\GameData\PhoenixA\Plugins"
        New-Item -ItemType Directory -Force $dest | Out-Null
        $refs = 'mscorlib', 'System', 'System.Core', 'netstandard', 'Assembly-CSharp', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.ImageConversionModule', 'UnityEngine.InputLegacyModule', 'UnityEngine.ParticleSystemModule', 'UnityEngine.MathematicsModule', 'UnityEngine.ManagedKernelModule', 'Unity.Mathematics' |
            Where-Object { Test-Path "$managed\$_.dll" } | ForEach-Object { "/r:$managed\$_.dll" }
        $src = @(Get-ChildItem "$root\src\plugin" -Filter *.cs | ForEach-Object FullName)
        Invoke-Csc (@('/target:library', "/out:$dest\PhoenixSky.dll", '/nostdlib+', '/noconfig', '/optimize+', '/warn:4') + $refs + $src)
        "built $dest\PhoenixSky.dll"
        # KSP 1.12.5 runs on Unity 2019.4: with that editor installed, check the plugin only uses what it has
        $unity = "$env:ProgramFiles\Unity\Hub\Editor\2019.4.18f1\Editor", "$env:ProgramFiles\Unity\Editor" |
            Where-Object { (Test-Path "$_\Unity.exe") -and (Get-Item "$_\Unity.exe").VersionInfo.ProductVersion -like '2019.4*' } | Select-Object -First 1
        if ($unity) {
            $mono = "$unity\Data\MonoBleedingEdge\lib\mono\4.7.1-api"
            $old = @("$mono\mscorlib.dll", "$mono\System.dll", "$mono\System.Core.dll", "$mono\Facades\netstandard.dll") +
                @(Get-ChildItem "$unity\Data\Managed\UnityEngine" -Filter 'UnityEngine*.dll' | ForEach-Object FullName) +
                "$managed\Assembly-CSharp.dll" | ForEach-Object { "/r:$_" }
            Invoke-Csc (@('/target:library', "/out:$out\check-2019.dll", '/nostdlib+', '/noconfig') + $old + $src)
            'also compiles against Unity 2019.4 (KSP 1.12.5)'
        }
        else { 'Unity 2019.4 not found: not checked against KSP 1.12.5' }
    }
}
