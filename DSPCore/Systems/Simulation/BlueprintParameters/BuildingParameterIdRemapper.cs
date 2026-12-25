using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal enum ParameterKind : byte { None, Station, Storage, BattleBase, Splitter, Monitor, Belt, Marker, Receiver }

// 保存来源布局。还原时本机同一数字可能已经对应另一种建筑。
internal readonly record struct BuildingParameterIdRemapper(ParameterKind Kind, int Slots = 0, int Fighters = 0)
{
    internal static BuildingParameterIdRemapper From(BlueprintBuilding b) => From(b.itemId, b.modelIndex);

    internal static BuildingParameterIdRemapper From(int itemId, int modelIndex)
    {
        var p = LDB.models.Select(modelIndex)?.prefabDesc ?? LDB.items.Select(itemId)?.prefabDesc;
        if (p == null) return default;
        if (p.isBattleBase)
        {
            int fighters = LDB.fleets.Select(p.combatModuleFleetProtoId)?.prefabDesc?.fleetPorts?.Length ?? 0;
            return new(ParameterKind.BattleBase, Math.Min(60, p.storageCol * p.storageRow), Math.Min(33, fighters));
        }
        if (p.isStorage) return new(ParameterKind.Storage, Math.Min(short.MaxValue, p.storageCol * p.storageRow));
        if (p.isStation) return new(ParameterKind.Station, 32);
        if (p.isSplitter) return new(ParameterKind.Splitter);
        if (p.isMonitor) return new(ParameterKind.Monitor);
        if (p.isBelt) return new(ParameterKind.Belt);
        if (p.isMarker) return new(ParameterKind.Marker);
        return p.gammaRayReceiver ? new(ParameterKind.Receiver) : default;
    }

    internal void Map(int[] p, Func<ProtoKind, int, int> map)
    {
        void Item(int i) { if (i < p.Length && p[i] > 0) p[i] = map(ProtoKind.Item, p[i]); }
        void Signal(int i) { if (i < p.Length) p[i] = ProtoIdRemapTable.MapSignal(p[i], map); }
        if (Slots is < 0 or > short.MaxValue || (Kind == ParameterKind.BattleBase && Slots > 60) || Fighters is < 0 or > 33) throw new InvalidDataException("Invalid blueprint parameter layout.");
        switch (Kind)
        {
            case ParameterKind.None: break;
            case ParameterKind.Station:
                for (int i = 0; i < Math.Min(32, Slots); i++) Item(6 * i);
                break;
            case ParameterKind.Storage:
            case ParameterKind.BattleBase:
                bool filtered = p.Length > 1 && p[1] > 0;
                if (filtered) for (int i = 0; i < Slots && i + 10 < p.Length; i++) Item(10 + i);
                if (Kind == ParameterKind.BattleBase)
                    for (int i = 0; i < Fighters; i++) Item((filtered ? 77 : 17) + i);
                break;
            case ParameterKind.Splitter: Item(5); break;
            case ParameterKind.Monitor: Item(14); Signal(17); break;
            case ParameterKind.Belt: Signal(0); break;
            case ParameterKind.Marker: Signal(5); break;
            case ParameterKind.Receiver: Item(0); break;
            default: throw new InvalidDataException("Unknown blueprint parameter layout.");
        }
    }

    internal static int[] MapBlocks(int[] source, Func<ProtoKind, int, int> map)
    {
        var blocks = BuildingParameterRuntime.ReadBlocks(source);
        if (blocks.Count == 0) throw new InvalidDataException("Malformed DSPCore blueprint parameter blocks.");
        var mapped = new List<BuildingParameterBlock>(blocks.Count);
        foreach (var block in blocks)
        {
            var result = block;
            if (DspCore.Blueprints.TryGet(block.BlockId, out var descriptor) && descriptor.RemapIds != null)
            {
                var data = block.Data == null ? Array.Empty<int>() : (int[])block.Data.Clone();
                // A provider error is isolated, but a missing identity must abort the enclosing import.
                Exception? mappingFailure = null;
                int MapRequired(ProtoKind kind, int id)
                {
                    try { return map(kind, id); }
                    catch (Exception ex) { mappingFailure = ex; throw; }
                }
                try
                {
                    descriptor.RemapIds(data, MapRequired);
                    if (mappingFailure != null) throw new InvalidDataException("Blueprint ID mapping failed.", mappingFailure);
                    result = block with { Data = data };
                }
                catch (Exception ex) when (mappingFailure == null)
                {
                    // Keep the original block data so one failing mod does not corrupt sharing or import.
                    DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
                }
            }
            mapped.Add(result);
        }
        return BuildingParameterRuntime.AppendBlocks(source, mapped);
    }
}
