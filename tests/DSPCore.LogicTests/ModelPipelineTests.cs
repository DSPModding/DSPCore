using System;
using System.IO;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ModelPipelineTests()
    {
        var a = DspCore.Bind("models.a", ModKind.Standard);
        var b = DspCore.Bind("models.b", ModKind.Standard);
        var shared = new Material("shared");
        ModelRuntime.MarkSharedMaterial(shared);
        var source = new ModelProto { ID = 100, prefabDesc = new PrefabDesc
        {
            modelIndex = 100, materials = [shared, shared], lodMaterials = [[shared]], lodBlueprintMaterials = [[shared]]
        } };
        var control = new ModelProto { ID = 101, prefabDesc = new PrefabDesc { modelIndex = 101 } };
        LDB.models.dataArray = [source, control];
        var file = Path.GetTempFileName();
        try
        {
            AssetBundle.RegisterTestAssets(file, new() { ["assets/models/tower.prefab"] = new GameObject("tower") });
            b.Resources.MountAssetBundle(file, "Assets/test/pipeline/", "assets/models/");
            int configured = 0;
            a.Data(phase => phase.RecolorModel("tower", 100, new Color32(12, 34, 56, 255)));
            b.Data(phase => phase.ImportModel("tower", "Assets/test/pipeline/tower").ConfigurePrefab(prefab =>
            {
                configured++;
                prefab.customValue = 73;
            }));
            Equal(2, LDB.models.dataArray.Length, "no eager model insertions");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            var data = a.GetData(CoreDataPhase.DataUpdates);
            var tinted = data.GetModel("tower")!;
            var imported = data.GetModel("models.b:tower")!;
            True(tinted.ID != imported.ID && tinted.ID != source.ID, "local keys have distinct owners");
            Equal(0, imported.PreloadCalls, "import waits until final preload");
            Reject<InvalidOperationException>(() => data.ImportModel("missing", "Assets/test/pipeline/missing"));
            Reject<ArgumentOutOfRangeException>(() => data.RecolorModel("invalid", 100, default, -1));
            Reject<ArgumentException>(() => data.CloneModel("models.b:foreign", 100));
            Reject<InvalidOperationException>(() => data.CloneModel("tower", 100));
            Reject<InvalidOperationException>(() => data.RecolorModel("no-slot", 100, default, 9));
            False(data.TryGetModelId("no-slot", out _), "unsupported material allocates no identity");
            False(data.TryGetModelId("missing", out _), "missing asset allocates no identity");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            True(ReferenceEquals(source, LDB.models.Select(100)), "stable clone preserves source identity");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            foreach (var model in new[] { tinted, imported, source, control })
            {
                True(ReferenceEquals(model, LDB.models.Select(model.ID)), "identity survives failed duplicate and rebuild");
                True(ReferenceEquals(model.prefabDesc, PlanetFactory.PrefabDescByModelIndex![model.ID]), "factory resolves the LDB variant");
                True(ReferenceEquals(model.prefabDesc, SpaceSector.PrefabDescByModelIndex![model.ID]), "space resolves the same variant");
            }
            Equal(4, LDB.models.dataArray.Length, "failed imports and repeated rebuilds create no ghost models");
            Equal(1, configured, "one configuration across cache rebuilds");
            Equal(1, imported.PreloadCalls, "one preload per mounted model");
            Equal(73, PlanetFactory.PrefabDescByModelIndex![imported.ID].customValue, "factory sees configured prefab");
            Equal(73, SpaceSector.PrefabDescByModelIndex![imported.ID].customValue, "space sees imported configuration");
            Equal(0, PlanetFactory.PrefabDescByModelIndex![101].customValue, "vanilla control retains original configuration");
            Equal("models.a", ProtoIds.GetSnapshot().Find(ProtoKind.Model, tinted.ID)!.OwnerModGuid, "clone snapshot owner");
            Equal("models.b", ProtoIds.GetSnapshot().Find(ProtoKind.Model, imported.ID)!.OwnerModGuid, "import snapshot owner");
            int color = Shader.PropertyToID("_Color");
            Equal((byte)12, tinted.prefabDesc!.materials![0].Colors[color].r, "base tint");
            Equal((byte)34, tinted.prefabDesc.lodMaterials![0][0].Colors[color].g, "LOD tint");
            Equal(0, shared.Colors.Count, "shared source unchanged");
            Equal(0, tinted.prefabDesc.materials[1].Colors.Count, "other slot unchanged");
            Equal(0, tinted.prefabDesc.lodBlueprintMaterials![0][0].Colors.Count, "blueprint unchanged");
            Reject<InvalidOperationException>(() => a.Data(phase => phase.CloneModel("late", 100)));
            Reject<InvalidOperationException>(() => data.CloneModel("late", 100));
            False(data.TryGetModelId("late", out _), "late declarations allocate no identity");
        }
        finally
        {
            VirtualIconRegistry.ResetForTests();
            AssetBundle.TestAssets.Remove(Path.GetFullPath(file));
            File.Delete(file);
        }
    }
}
