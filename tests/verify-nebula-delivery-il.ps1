# Exercise the adapter against a local Nebula master build without launching either game peer.
param([string]$NebulaDir = "$PSScriptRoot/../../nebula/dist/release/nebula-NebulaMultiplayerMod",
      [ValidateSet("Release", "Debug")][string]$Configuration = "Release")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Write-Output "Checking $Configuration DSPCore and Nebula adapter"
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
$core = Join-Path $paths.ProfileDir 'BepInEx/core'
$managed = Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed'
foreach ($lib in 'Mono.Cecil','MonoMod.Utils','MonoMod.RuntimeDetour','0Harmony','BepInEx') { [void][Reflection.Assembly]::LoadFrom("$core/$lib.dll") }
foreach ($lib in 'UnityEngine.CoreModule','UnityEngine','Assembly-CSharp') { [void][Reflection.Assembly]::LoadFrom("$managed/$lib.dll") }
[void][Reflection.Assembly]::LoadFrom("$root/DSPCore/bin/$Configuration/DSPCore.dll")
[void][Reflection.Assembly]::LoadFrom("$NebulaDir/NebulaAPI.dll")
$model = [Reflection.Assembly]::LoadFrom("$NebulaDir/NebulaModel.dll")
$adapter = [Reflection.Assembly]::LoadFrom("$root/DSPCore.NebulaAdapter/bin/$Configuration/DSPCore.NebulaAdapter.dll")
$bridge = $adapter.GetType('DSPCore.NebulaAdapter.DeliverySnapshotBridge', $true)
$rewrite = $bridge.GetMethod('AppendReceipts', [Reflection.BindingFlags]'Static,NonPublic')
$read = [HarmonyLib.PatchProcessor].GetMethod('GetOriginalInstructions', [type[]]@([Reflection.MethodBase],[Reflection.Emit.ILGenerator]))
$mecha = $model.GetType('NebulaModel.DataStructures.MechaData', $true)
$packet = $model.GetType('NebulaModel.Packets.Players.PlayerMechaData', $true)
[void]$bridge.GetMethod('CreateSender', [Reflection.BindingFlags]'Static,NonPublic').MakeGenericMethod($packet).Invoke($null, $null)
foreach ($pair in 'Serialize Write Export','Deserialize Read Import') {
    $method,$helper,$end = $pair.Split(' ')
    $original = $mecha.GetMethod($method)
    $ops = $read.Invoke($null, @($original, $null))
    $result = $rewrite.Invoke($null, @($ops, $original))
    $calls = @($result | Where-Object { $_.operand -is [Reflection.MethodInfo] -and $_.operand.DeclaringType.FullName -eq 'DSPCore.DeliveryReceipts' -and $_.operand.Name -eq $helper })
    if ($calls.Count -ne 1 -or $result.Count -ne $ops.Count + 4) { throw "Unexpected $method patch" }
    $i = $result.IndexOf($calls[0])
    if ($result[$i-4].operand.Name -ne $end -or $result[$i-1].operand.Name -ne 'get_Inventory' -or
        $result[$i-3].opcode -ne $result[$i-5].opcode -or $result[$i-3].operand -ne $result[$i-5].operand) { throw "Wrong $method stream" }
    Write-Output "[PASS] $method uses the same mecha stream and inventory for $helper"
}

$network = [Mono.Cecil.ModuleDefinition]::ReadModule("$NebulaDir/NebulaNetwork.dll")
try {
    if ($network.GetType('NebulaNetwork.Client').Fields.Name -notcontains 'serverConnection' -or
        $network.GetType('NebulaNetwork.Server').Properties.Name -notcontains 'Players') { throw 'Nebula roster contract changed' }
    foreach ($scope in 'Planet','Star') {
        $type = $network.GetType("NebulaNetwork.PacketProcessors.Routers.${scope}BroadcastProcessor")
        $handlers = @($type.Methods | Where-Object Name -eq 'ProcessPacket')
        $calls = $handlers.Body.Instructions.Operand.FullName -join "`n"
        if ($handlers.Count -ne 1 -or $handlers[0].Parameters.Count -ne 2 -or
            $calls -notmatch "(?s)${scope}BroadcastPacket::get_PacketObject\(\).*::EnqueuePacketForProcessing\(System.Byte\[\],System.Object\)") {
            throw "Nebula $scope forwarding contract changed"
        }
        Write-Output "[PASS] Nebula $scope native forwarding and roster dependencies"
    }
} finally { $network.Dispose() }
