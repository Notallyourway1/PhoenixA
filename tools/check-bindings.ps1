# Checks that every type and method the built plugin calls exists in a given game. Compiling the source against an
# older engine is not enough: a plugin built on a newer one can be bound to a newer overload of the same call.
#   .\tools\check-bindings.ps1 -Dll <plugin.dll> -Managed <KSP_x64_Data\Managed>
# Needs Mono.Cecil, which the Unity editor ships. Exit code: 0 all found, 1 something missing, 2 could not check.
param([Parameter(Mandatory)][string]$Dll, [Parameter(Mandatory)][string]$Managed)
$ErrorActionPreference = 'Stop'
$cecil = "$env:ProgramFiles\Unity\Editor\Data\Managed\Unity.Cecil.dll",
         "$env:ProgramFiles\Unity\Hub\Editor\2019.4.18f1\Editor\Data\Managed\Unity.Cecil.dll" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $cecil) { 'Mono.Cecil not found (it comes with the Unity editor): bindings not checked'; exit 2 }
Add-Type -Path $cecil
# .NET does not follow PowerShell's current folder: hand it full paths
$Dll = (Resolve-Path $Dll).Path
$Managed = (Resolve-Path $Managed).Path

$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
foreach ($d in @($resolver.GetSearchDirectories())) { $resolver.RemoveSearchDirectory($d) }
$resolver.AddSearchDirectory($Managed)
$reader = New-Object Mono.Cecil.ReaderParameters
$reader.AssemblyResolver = $resolver
$module = [Mono.Cecil.ModuleDefinition]::ReadModule($Dll, $reader)

$missing = @()
foreach ($ref in @($module.GetTypeReferences()) + @($module.GetMemberReferences())) {
    # the methods of a two-dimensional array are made by the runtime: no file declares them
    if ($ref.DeclaringType -is [Mono.Cecil.ArrayType]) { continue }
    try { if (-not $ref.Resolve()) { $missing += $ref.FullName } }
    catch { $missing += "$($ref.FullName) (assembly not found)" }
}
$module.Dispose()
if ($missing.Count) { $missing | ForEach-Object { "not in this game: $_" }; exit 1 }
"every call found in $Managed"
exit 0
