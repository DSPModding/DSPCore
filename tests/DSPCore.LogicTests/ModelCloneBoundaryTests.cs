using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static string PrivateModelPath(ModelProto model, string fieldName) =>
        (string)typeof(ModelProto).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;

    private static void SetPrivateModelPath(ModelProto model, string fieldName, string value) =>
        typeof(ModelProto).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, value);

    private static void ModelCloneRegistrationValidation()
    {
        LDB.models.dataArray = [new ModelProto { ID = 100, prefabDesc = new PrefabDesc { modelIndex = 100 } }];

        Reject<ArgumentNullException>(() => DspCore.Models.Register(null!));
        Reject<ArgumentNullException>(() => DspCore.Models.Register(new ModelDescriptor(null!, 100, 200)));
        Reject<InvalidDataException>(() => DspCore.Models.Register(new ModelDescriptor(" ", 100, 200)));
        Reject<InvalidDataException>(() => DspCore.Models.Register(new ModelDescriptor("bad\u0001mod", 100, 200)));
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 100, 0)));
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 100, 2048)));
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 0, 200)));
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", -1, 200)));
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 2048, 200)));
        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 200, 200)));
        Reject<InvalidDataException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 200, new string('x', 1025))));
        Equal(0, DspCore.Models.GetAll().Count, "invalid model declarations are not recorded");

        DspCore.Models.Register(new ModelDescriptor("mod.a", 100, 201, configurePrefab: prefab => prefab.customValue = 11));
        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("mod.b", 100, 201, configurePrefab: prefab => prefab.customValue = 22)));
        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("mod.a", 101, 201, configurePrefab: prefab => prefab.customValue = 33)));
        Equal(1, DspCore.Models.GetAll().Count, "conflicting cross-mod claims leave the first descriptor only");
        Equal("mod.a", DspCore.Models.GetAll()[0].OwnerModGuid, "original owner keeps the model index");
        Equal(100, DspCore.Models.GetAll()[0].SourceModelIndex, "original source stays on the descriptor");

        DspCore.Models.Register(new ModelDescriptor("mod.b", 100, 202, configurePrefab: prefab => prefab.customValue = 22));
        ModelRuntime.Apply();
        Equal(11, LDB.models.Select(201)!.prefabDesc!.customValue, "first mod model applies");
        Equal(22, LDB.models.Select(202)!.prefabDesc!.customValue, "second mod model applies on a free index");

        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("mod.b", 100, 203)));
        Equal(2, DspCore.Models.GetAll().Count, "late model declaration is rejected without changing the registry");
        True(LDB.models.Select(203) == null, "late model declaration is not applied");
    }

    private static void ModelCloneIsolationAndUnityIdentity()
    {
        var sourceMaterial = new Material("source");
        var lodMaterial = new Material("lod");
        var blueprintMaterial = new Material("blueprint");
        var starmapMaterial = new Material("starmap");
        var sharedPrefab = new GameObject("prefab");
        var sharedMesh = new Mesh();
        var lod = new VertaBuffer();
        var map = new VertaBuffer();
        var sharedPort = new GameObject("port");
        var source = new ModelProto
        {
            ID = 100,
            Name = "source",
            PrefabPath = "Prefabs/source",
            prefabDesc = new PrefabDesc
            {
                modelIndex = 100,
                customData = new(System.StringComparer.OrdinalIgnoreCase) { ["key"] = 1 },
                materials = new[] { sourceMaterial, sourceMaterial },
                lodMaterials = new[] { new[] { lodMaterial } },
                lodBlueprintMaterials = new[] { new[] { blueprintMaterial } },
                prefab = sharedPrefab,
                mesh = sharedMesh,
                lodMeshes = [sharedMesh],
                lodVertas = [lod],
                starmapVerta = map,
                starmapMaterial = starmapMaterial,
                fleetPorts = new object[] { sharedPort },
                portIds = new[] { 1, 2, 3 }
            }
        };
        SetPrivateModelPath(source, "_colliderPath", "Prefabs/source-cl");
        SetPrivateModelPath(source, "_ruinPath", "Prefabs/Ruins/source-ruins");
        SetPrivateModelPath(source, "_wreckagePath", "Prefabs/Wreckages/source-wreckages");

        var inheritedOverride = new Material("inherited");
        var overrideSource = new ModelProto
        {
            ID = 101,
            PrefabPath = "Prefabs/override-source",
            prefabDesc = new PrefabDesc
            {
                modelIndex = 101,
                materials = new[] { new Material("override-base") }
            }
        };
        overrideSource.OverridePrefabMaterials(new PrefabMaterialOverride(0, inheritedOverride));
        LDB.models.dataArray = new[] { source, overrideSource };

        var directOverride = new Material("direct");
        DspCore.Models.Register(new ModelDescriptor("mod.a", 100, 200, configurePrefab: prefab =>
        {
            prefab.materials![0].name = "mutated";
            prefab.materials[0].Animated = false;
            prefab.lodMaterials![0]![0]!.name = "mutated-lod";
            prefab.lodBlueprintMaterials![0]![0]!.name = "mutated-blueprint";
            prefab.portIds![0] = 9;
            prefab.customData!["KEY"] = 2;
        }));
        DspCore.Models.Register(new ModelDescriptor("mod.a", 101, 201, configurePrefab: prefab => prefab.customValue = 6));
        DspCore.Models.Register(new ModelDescriptor("mod.a", 100, 202, configureModel: null,
            configurePrefab: prefab => prefab.customValue = 7,
            materialOverrides: new[] { new PrefabMaterialOverride(0, directOverride) }));

        ModelRuntime.Apply();

        var clone = LDB.models.Select(200)!;
        Equal("Prefabs/source-cl", PrivateModelPath(clone, "_colliderPath"), "collider private path copied");
        Equal("Prefabs/Ruins/source-ruins", PrivateModelPath(clone, "_ruinPath"), "ruin private path copied");
        Equal("Prefabs/Wreckages/source-wreckages", PrivateModelPath(clone, "_wreckagePath"), "wreckage private path copied");
        False(ReferenceEquals(source.prefabDesc.materials, clone.prefabDesc!.materials), "base material array is cloned");
        False(ReferenceEquals(sourceMaterial, clone.prefabDesc.materials![0]), "cloned model gets an independent material");
        True(ReferenceEquals(clone.prefabDesc.materials[0], clone.prefabDesc.materials[1]), "duplicate source material maps to one clone material");
        Equal("mutated", clone.prefabDesc.materials[0].name, "clone callback changes cloned material");
        Equal("source", sourceMaterial.name, "source material name stays untouched");
        True(sourceMaterial.Animated, "source material state stays untouched");
        False(ReferenceEquals(source.prefabDesc.lodMaterials![0], clone.prefabDesc.lodMaterials![0]), "LOD material row is cloned");
        False(ReferenceEquals(lodMaterial, clone.prefabDesc.lodMaterials![0]![0]), "LOD material instance is cloned");
        Equal(1, (int)source.prefabDesc.customData!["key"], "injected source dictionary isolated");
        Equal(2, (int)clone.prefabDesc.customData!["key"], "injected dictionary comparer preserved");
        Equal("mutated-lod", clone.prefabDesc.lodMaterials[0]![0]!.name, "clone LOD material changed");
        Equal("lod", lodMaterial.name, "source LOD material untouched");
        False(ReferenceEquals(blueprintMaterial, clone.prefabDesc.lodBlueprintMaterials![0]![0]), "blueprint LOD material instance is cloned");
        Equal("mutated-blueprint", clone.prefabDesc.lodBlueprintMaterials![0]![0]!.name, "clone blueprint material changed");
        Equal("blueprint", blueprintMaterial.name, "source blueprint material untouched");
        False(ReferenceEquals(source.prefabDesc.portIds, clone.prefabDesc.portIds), "numeric array is cloned");
        Equal(9, clone.prefabDesc.portIds![0], "clone numeric array updated");
        Equal(1, source.prefabDesc.portIds![0], "source numeric array untouched");
        True(ReferenceEquals(sharedPrefab, clone.prefabDesc.prefab), "prefab Unity reference identity preserved");
        True(ReferenceEquals(sharedMesh, clone.prefabDesc.mesh), "mesh Unity reference identity preserved");
        True(ReferenceEquals(starmapMaterial, clone.prefabDesc.starmapMaterial), "scalar material reference identity preserved");
        True(ReferenceEquals(sharedPort, clone.prefabDesc.fleetPorts![0]), "nested Unity reference identity preserved");
        False(ReferenceEquals(source.prefabDesc.fleetPorts, clone.prefabDesc.fleetPorts), "object reference array is cloned");

        var privateMesh = new Mesh();
        var privateBuffer = new VertaBuffer();
        var copy = clone.prefabDesc;
        copy.lodMeshes = [privateMesh, sharedMesh];
        copy.lodVertas = [map, privateBuffer, lod];
        ModelRuntime.DetachBorrowedResources(copy);
        True(copy.lodMeshes[1] == null, "clone Free must not destroy a borrowed LOD mesh");
        True(copy.lodVertas[0] == null && copy.lodVertas[2] == null && copy.starmapVerta == null, "borrowed buffers survive reorder and aliasing");
        True(ReferenceEquals(privateMesh, copy.lodMeshes[0]) && ReferenceEquals(privateBuffer, copy.lodVertas[1]), "replacement resources remain owned by clone");
        ModelRuntime.DetachBorrowedResources(source.prefabDesc);
        True(ReferenceEquals(sharedMesh, source.prefabDesc.lodMeshes![0]) && ReferenceEquals(lod, source.prefabDesc.lodVertas![0]) && ReferenceEquals(map, source.prefabDesc.starmapVerta), "source remains responsible for its resources");

        var inheritedClone = LDB.models.Select(201)!;
        True(ReferenceEquals(inheritedOverride, inheritedClone.prefabDesc!.materials![0]), "inherited override material keeps its Unity identity");
        var directClone = LDB.models.Select(202)!;
        True(ReferenceEquals(directOverride, directClone.prefabDesc!.materials![0]), "declared override material keeps its Unity identity");
        False(ReferenceEquals(sourceMaterial, directClone.prefabDesc.materials[1]), "remaining source material is still isolated");
        Equal(7, directClone.prefabDesc.customValue, "declared override clone configured");
        Equal(6, inheritedClone.prefabDesc.customValue, "inherited override clone configured");
    }

    private static void ModelCloneFailureAndLateRegistration()
    {
        LDB.models.dataArray = [new ModelProto { ID = 100, prefabDesc = new PrefabDesc { modelIndex = 100, materials = new[] { new Material("base") } } }];
        int failures = 0, successes = 0;
        DspCore.Models.Register(new ModelDescriptor("mod.failing", 100, 201, configurePrefab: prefab =>
        {
            failures++;
            prefab.customValue = 97;
            prefab.materials![0] = new Material("aborted");
            throw new InvalidOperationException("configure failure");
        }));
        var sourceMaterial = LDB.models.Select(100)!.prefabDesc!.materials![0];
        DspCore.Models.Register(new ModelDescriptor("mod.valid", 100, 202, configurePrefab: prefab =>
        {
            successes++;
            prefab.customValue += 42;
        }));

        ModelRuntime.Apply();
        Equal(1, DspCore.Errors.Reports.Count, "failing descriptor reports once");
        Equal("configure failure", DspCore.Errors.Reports[0].Message, "failure report carries the callback error");
        True(LDB.models.Select(201) == null, "failed clone is not inserted into LDB");
        Equal(42, LDB.models.Select(202)!.prefabDesc!.customValue, "other mod descriptor still applies");
        Equal(2, LDB.models.dataArray.Length, "source plus one valid clone remain");
        Equal(2, DspCore.Models.GetAll().Count, "declarations remain recorded for diagnostics");

        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("mod.late", 100, 203)));
        Equal(2, DspCore.Models.GetAll().Count, "late declaration leaves count unchanged");
        True(LDB.models.Select(203) == null, "late declaration not visible");

        var published = LDB.models.Select(202);
        ModelRuntime.Apply();
        Equal(2, LDB.models.dataArray.Length, "second apply is idempotent");
        Equal((1, 1), (failures, successes), "neither callback is replayed");
        True(ReferenceEquals(published, LDB.models.Select(202)), "existing consumers keep their model");
        var original = LDB.models.Select(100)!.prefabDesc!;
        Equal(0, original.customValue, "aborted configuration cannot affect source");
        True(ReferenceEquals(sourceMaterial, original.materials![0]), "failed clone cannot replace source material slot");
        Equal(1, DspCore.Errors.Reports.Count, "second apply does not retry the failed descriptor");
    }
}
