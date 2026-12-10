# Runs the plugin's DecoratorAnchor inside Unity and fails if a prefab does not stay where it is put.
#   .\unity\check-placement.ps1
# Needs the same Unity as build-bundles.ps1. Works in a throwaway project in %TEMP%; nothing is written to GameData.
param([string]$Unity)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path $here -Parent
if (-not $Unity) {
    $Unity = @("C:\Program Files\Unity\Hub\Editor\2019.4.18f1\Editor\Unity.exe", "C:\Program Files\Unity\Editor\Unity.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Unity -or -not (Test-Path $Unity)) { throw 'Unity.exe not found: install Unity 2019.4.18f1 or pass -Unity <path>' }

$project = Join-Path $env:TEMP 'phoenixa-placement'
$editor = Join-Path $project 'Assets\Editor'
New-Item -ItemType Directory -Force $editor | Out-Null
Copy-Item "$here\checks\PlacementCheck.cs", "$root\src\plugin\DecoratorAnchor.cs", "$root\src\plugin\SkyMath.cs" $editor -Force
$log = Join-Path $project 'check.log'
Remove-Item $log -ErrorAction SilentlyContinue
# not Start-Process -Wait: that also waits for Unity's licensing helper processes
$p = Start-Process -FilePath $Unity -PassThru -ArgumentList @('-batchmode', '-nographics', '-projectPath', "`"$project`"", '-executeMethod', 'PlacementCheck.Run', '-logFile', "`"$log`"")
if (-not $p.WaitForExit(600000)) { $p.Kill(); throw "Unity did not finish within 10 minutes; read $log" }
Select-String -Path $log -Pattern '^PLACEMENT|error CS|Exception:|No valid Unity Editor license' | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { throw "placement check failed (exit $($p.ExitCode)); read $log" }
