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
            int configured = 0, buildingConfigured = 0, preloadsDuringData = -1;
            int failures = 0, dependentCalls = 0;
            bool checkedDeclarations = false;
            ProtoPhaseContext data = null!;
            a.CreateProtos(phase =>
            {
                data = phase;
                phase.RecolorModel("tower", 100, new Color32(12, 34, 56, 255));
                Reject<InvalidOperationException>(() => phase.ImportModel("missing", "Assets/test/pipeline/missing"));
                Reject<ArgumentOutOfRangeException>(() => phase.RecolorModel("invalid", 100, default, -1));
                Reject<ArgumentException>(() => phase.CloneModel("models.b:foreign", 100));
                Reject<InvalidOperationException>(() => phase.CloneModel("tower", 100));
                Reject<InvalidOperationException>(() => phase.RecolorModel("no-slot", 100, default, 9));
                checkedDeclarations = true;
            });
            b.CreateProtos(phase =>
            {
                const string path = "Assets/test/pipeline/tower";
                phase.CreateBuilding("press", path, 50, "press.png", "press", 3101).ConfigurePrefab(prefab =>
                {
                    buildingConfigured++;
                    prefab.assemblerSpeed = 20000;
                    prefab.portIds = [7];
                });
                phase.CloneBuilding("press-copy", "press").ConfigurePrefab(prefab =>
                {
                    prefab.assemblerSpeed += 5000;
                    prefab.portIds![0] = 9;
                });
                var model = phase.ImportModel("tower", path, [shared]).ConfigurePrefab(prefab =>
                {
                    configured++;
                    prefab.customValue = 73;
                });
                var firstCopy = phase.CloneModel("copy", model.ID).ConfigurePrefab(prefab => prefab.customValue++);
                phase.RecolorModel("blue", firstCopy.ID, new Color32(0, 0, 210, 255));
                var failing = phase.ImportModel("failing", path).ConfigurePrefab(prefab =>
                {
                    failures++;
                    prefab.customValue = 99;
                    throw new InvalidOperationException("incomplete prefab");
                });
                phase.CloneModel("dependent", failing.ID).ConfigurePrefab(_ => dependentCalls++);
                preloadsDuringData = model.PreloadCalls;
            });
            Equal(2, LDB.models.dataArray.Length, "no eager model insertions");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            True(checkedDeclarations, "all declaration failures checked in the owner's Data callback");
            Equal(0, preloadsDuringData, "declaring a chain of clones does not preload its source");
            var tinted = data.GetModel("tower");
            var imported = data.GetModel("models.b:tower");
            var copy = data.GetModel("models.b:copy");
            var blue = data.GetModel("models.b:blue");
            var press = data.GetModel(data.GetItem("models.b:press").ModelIndex);
            var pressCopy = data.GetModel(data.GetItem("models.b:press-copy").ModelIndex);
            True(tinted.ID != imported.ID && tinted.ID != source.ID, "local keys have distinct owners");
            Equal(73, imported.prefabDesc!.customValue, "first initialization configures imports before DataUpdates");
            Equal(74, copy.prefabDesc!.customValue, "clone configuration follows source configuration");
            Equal(25000, pressCopy.prefabDesc!.assemblerSpeed, "building clone inherits the configured speed before its override");
            Reject<InvalidOperationException>(() => data.CloneModel("retained", 100));
            False(data.TryGetModelId("retained", out _), "retained Data context cannot allocate a model");
            False(data.TryGetModelId("no-slot", out _), "unsupported material allocates no identity");
            False(data.TryGetModelId("missing", out _), "missing asset allocates no identity");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            True(ReferenceEquals(source, LDB.models.Select(100)), "stable clone preserves source identity");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            foreach (var model in new[] { tinted, imported, copy, blue, press, pressCopy, source, control })
            {
                True(ReferenceEquals(model, LDB.models.Select(model.ID)), "identity survives failed duplicate and rebuild");
                True(ReferenceEquals(model.prefabDesc, PlanetFactory.PrefabDescByModelIndex![model.ID]), "factory resolves the LDB variant");
                True(ReferenceEquals(model.prefabDesc, SpaceSector.PrefabDescByModelIndex![model.ID]), "space resolves the same variant");
            }
            Equal(10, LDB.models.dataArray.Length, "only successfully registered models retain IDs across rebuilds");
            var dependent = data.GetModel("models.b:dependent");
            Equal(1, failures, "a failed source callback is not retried");
            Equal(0, dependentCalls, "the copy cannot consume a partially configured source");
            True(dependent.prefabDesc == null && dependent.PreloadCalls == 0, "rebuild never substitutes the raw prefab for a failed copy");
            Equal(1, buildingConfigured, "cloning a building does not replay its source callback");
            Equal(20000, press.prefabDesc!.assemblerSpeed, "building source keeps its speed");
            Equal(7, press.prefabDesc.portIds![0], "building source keeps its port");
            Equal(9, PlanetFactory.PrefabDescByModelIndex![pressCopy.ID].portIds![0], "factory uses the clone's private ports");
            Equal(74, SpaceSector.PrefabDescByModelIndex![blue.ID].customValue, "second generation inherits the configured copy");
            foreach (var clone in new[] { copy, blue, pressCopy })
            {
                Equal(0, clone.PreloadCalls, "a clone never loads a second raw prefab");
                Equal(clone.ID, clone.prefabDesc!.modelIndex, "each copied prefab uses its assigned model ID");
            }
            Equal(1, configured, "one configuration across cache rebuilds");
            Equal(1, imported.PreloadCalls, "one preload per mounted model");
            Equal(73, PlanetFactory.PrefabDescByModelIndex![imported.ID].customValue, "factory sees configured prefab");
            Equal(73, SpaceSector.PrefabDescByModelIndex![imported.ID].customValue, "space sees imported configuration");
            Equal(0, PlanetFactory.PrefabDescByModelIndex![101].customValue, "vanilla control retains original configuration");
            Equal("models.a", ProtoIds.GetSnapshot().Find(ProtoKind.Model, tinted.ID)!.OwnerModGuid, "clone snapshot owner");
            Equal("models.b", ProtoIds.GetSnapshot().Find(ProtoKind.Model, imported.ID)!.OwnerModGuid, "import snapshot owner");
            int color = Shader.PropertyToID("_Color");
            True(ReferenceEquals(shared, copy.prefabDesc!.materials![0]), "a clone inherits mounted materials");
            Equal((byte)210, blue.prefabDesc!.materials![0].Colors[color].b, "deferred tint uses inherited materials");
            Equal((byte)12, tinted.prefabDesc!.materials![0].Colors[color].r, "base tint");
            Equal((byte)34, tinted.prefabDesc.lodMaterials![0][0].Colors[color].g, "LOD tint");
            Equal(0, shared.Colors.Count, "shared source unchanged");
            Equal(0, tinted.prefabDesc.materials[1].Colors.Count, "other slot unchanged");
            Equal(0, tinted.prefabDesc.lodBlueprintMaterials![0][0].Colors.Count, "blueprint unchanged");
            Reject<InvalidOperationException>(() => a.CreateProtos(phase => phase.CloneModel("late", 100)));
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
