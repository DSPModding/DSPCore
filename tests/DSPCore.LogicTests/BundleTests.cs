using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void BundleTests()
    {
        VirtualIconRegistry.ResetForTests();
        ModelRuntime.ResetForTests();
        var root = Path.Combine(AppContext.BaseDirectory, "dspcore-bundle-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var bundlePath = Path.Combine(root, "models.bundle");
        File.WriteAllBytes(bundlePath, new byte[] { 1 });
        var prefab = new GameObject("machine");
        var glow = new Material("glow");
        var lodReplacement = new Material("lod");
        var baseMaterial = new Material("base");
        var replaceMe = new Material("replace-me");
        var hidden = new Material("hidden");
        AssetBundle.RegisterTestAssets(bundlePath, new Dictionary<string, UnityEngine.Object>
        {
            ["assets/models/machine.prefab"] = prefab,
            ["assets/models/glow.mat"] = glow,
            ["assets/models/lit.shader"] = new Shader(),
            ["assets/other/hidden.mat"] = hidden
        });
        try
        {
            const string owner = "mod.bundle";
            const string prefix = "Assets/test/bundle/";
            var pack = ModResources.Pack(owner, root, typeof(Program).Assembly);
            var mount = pack.MountAssetBundle("models.bundle", prefix, "assets/models/");
            Equal(0, mount.IconPaths.Count, "prefab-only bundle needs no icon");
            Equal(owner, VirtualIcons.GetMounts().Single().OwnerModGuid, "bundle owner");
            Equal(1, VirtualIcons.GetMounts().Count, "bundle prefix");

            void CheckOriginalMount()
            {
                True(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefix + "machine", typeof(GameObject), out var instance)
                    && ReferenceEquals(prefab, instance), "the original prefab is reachable through the game hook");
                True(VirtualIconRegistry.TryResolveAsset(prefix + "glow", typeof(Material), out var material)
                    && ReferenceEquals(glow, material), "mounted material comes from the selected folder");
                False(VirtualIconRegistry.TryResolveAsset(prefix + "hidden", typeof(Material), out _), "assets outside the source folder are hidden");
            }
            CheckOriginalMount();
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefix + "lit", typeof(Shader), out _), "mounted shader");
            False(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefix + "machine", typeof(Material), out _), "wrong requested type does not alias another asset");
            BundleThrows<InvalidOperationException>(() => ModResources.Pack("mod.other").MountAssetBundle(bundlePath, prefix, "assets/models/"));
            Equal(1, VirtualIcons.GetMounts().Count, "conflicting owner does not replace the mount");
            CheckOriginalMount();
            pack.MountAssetBundle("models.bundle", prefix, "assets/other/");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefix + "hidden", typeof(Material), out var revealed)
                && ReferenceEquals(hidden, revealed), "remount invalidates a cached miss");
            False(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefix + "machine", typeof(GameObject), out _),
                "a previously cached prefab outside the new source folder disappears");
            BundleThrows<InvalidDataException>(() => pack.MountAssetBundle("models.bundle", prefix, "missing/"));
            True(VirtualIconRegistry.TryResolveAsset(prefix + "hidden", typeof(Material), out var kept)
                && ReferenceEquals(hidden, kept), "failed replacement preserves the working mount");
            pack.MountAssetBundle("models.bundle", prefix, "assets/models/");
            Equal(1, VirtualIcons.GetMounts().Count, "same owner can replace its mount");
            CheckOriginalMount();
            BundleThrows<ArgumentException>(() => pack.MountAssetBundle("models.bundle", "Assets/no-trailing"));
            BundleThrows<InvalidDataException>(() => pack.MountAssetBundle("models.bundle", "Assets/test/none/", "missing/"));
            BundleThrows<FileNotFoundException>(() => pack.MountAssetBundle("missing.bundle", "Assets/test/missing/"));

            False(VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/not-mounted/missing", typeof(GameObject), out _), "unmounted path is a miss");
            False(VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/test/bundle/machine", typeof(Material), out _), "cached wrong-type miss");
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++)
            {
                VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/not-mounted/missing", typeof(GameObject), out _);
                VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/test/bundle/machine", typeof(Material), out _);
                VirtualIconRegistry.TryResolveAsset("Assets/not-mounted/missing", typeof(Material), out _);
                VirtualIconRuntimePatches.TryResolveVirtualAsset(null, typeof(Material), out _);
            }

            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, "mounted bundle misses allocate nothing");

            ModResources.Pack(owner).MountAssetBundle(bundlePath, "Assets/file/", "assets/models/", [glow]);
            True(VirtualIconRegistry.TryResolveAsset("Assets/file/machine", typeof(GameObject), out var fromFile)
                && ((GameObject)fromFile).renderer.sharedMaterials[0] == glow, "file overload applies materials");
            var loaded = AssetBundle.LoadFromFile(bundlePath)!;
            pack.MountAssetBundle(loaded, "Assets/overrides/", "assets/models", [glow]);
            True(VirtualIconRegistry.TryResolveAsset("Assets/overrides/Machine", typeof(GameObject), out var copy), "mounted in-memory prefab");
            True(((GameObject)copy).renderer.sharedMaterials[0] == glow && prefab.renderer.sharedMaterials.Length == 0, "override isolated from bundle");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/overrides/machine", typeof(GameObject), out var repeated)
                && ReferenceEquals(copy, repeated) && !ReferenceEquals(copy, prefab), "prefab consumers share the isolated override copy");
            var source = new ModelProto
            {
                ID = 100,
                Name = "source",
                PrefabPath = "Prefabs/source",
                prefabDesc = new PrefabDesc
                {
                    modelIndex = 100,
                    customValue = 1,
                    materials = new[] { baseMaterial, replaceMe },
                    lodMaterials = new[] { new[] { replaceMe } },
                    lodBlueprintMaterials = new[] { new[] { replaceMe } }
                }
            };
            var pending = new ModelProto { ID = 101, PrefabPath = prefix + "machine" };
            LDB.models.dataArray = new[] { source, pending };
            source.OverridePrefabMaterials(new PrefabMaterialOverride(0, hidden));
            ModelRuntime.OnPrefab(pending, desc => desc.customValue = 17);
            DspCore.Models.Register(new ModelDescriptor(owner, 101, 202));
            DspCore.Models.Register(new ModelDescriptor(
                sourceModelIndex: 100,
                modelIndex: 200,
                ownerModGuid: owner,
                configureModel: null,
                configurePrefab: prefabDesc => prefabDesc.customValue = 9,
                materialOverrides: new[]
                {
                    new PrefabMaterialOverride(1, "Assets/test/bundle/glow"),
                    new PrefabMaterialOverride(0, lodReplacement, lod: 0),
                    new PrefabMaterialOverride(0, "Assets/test/bundle/glow", lod: 0, blueprint: true)
                }));

            var overrides = new[] { glow };
            DspCore.Models.Register(new ModelDescriptor(owner, 201, prefix + "machine", overrides, configurePrefab: desc => desc.customValue = 42));
            overrides[0] = hidden;
            ModelRuntime.Apply();
            var model = LDB.models.Select(201)!;
            Equal(42, model.prefabDesc!.customValue, "mounted prefab configured after preload");
            True(model.prefabDesc.materials![0] == glow, "model snapshots supplied materials");
            var clone = LDB.models.Select(200)!;
            Equal(200, clone.ID, "clone id");
            Equal(9, clone.prefabDesc!.customValue, "clone callback");
            True(ReferenceEquals(glow, clone.prefabDesc.materials![1]), "cloned model base material override resolves from mounted bundle");
            True(ReferenceEquals(hidden, clone.prefabDesc.materials[0]), "existing model override applies before cloning");
            Equal(17, LDB.models.Select(202)!.prefabDesc!.customValue, "clone sees pending source preload and configuration");
            True(ReferenceEquals(lodReplacement, clone.prefabDesc.lodMaterials![0]![0]), "LOD material override uses supplied instance");
            True(ReferenceEquals(glow, clone.prefabDesc.lodBlueprintMaterials![0]![0]), "blueprint LOD material override resolves from mounted bundle");
            True(ReferenceEquals(replaceMe, source.prefabDesc!.materials![1]), "source prefab base materials are not mutated");
            True(ReferenceEquals(replaceMe, source.prefabDesc.lodMaterials![0]![0]), "source prefab LOD materials are not mutated");
            True(ReferenceEquals(replaceMe, source.prefabDesc.lodBlueprintMaterials![0]![0]), "source prefab blueprint materials are not mutated");

            var registered = new ModelProto
            {
                ID = 300,
                prefabDesc = new PrefabDesc { materials = new[] { baseMaterial } }
            };
            registered.OverridePrefabMaterials(new PrefabMaterialOverride(0, "Assets/test/bundle/glow"));
            ModelRuntime.ConfigurePrefab(registered);
            True(ReferenceEquals(glow, registered.prefabDesc!.materials![0]), "model extension applies material overrides on prefab configuration");

            var direct = new PrefabDesc { materials = new[] { baseMaterial } };
            direct.ApplyPrefabMaterials(new PrefabMaterialOverride(0, lodReplacement));
            True(ReferenceEquals(lodReplacement, direct.materials[0]), "direct prefab material helper replaces slot");
            BundleThrows<ArgumentOutOfRangeException>(() => direct.ApplyPrefabMaterials(new PrefabMaterialOverride(2, baseMaterial)));
            BundleThrows<InvalidOperationException>(() => direct.ApplyPrefabMaterials(new PrefabMaterialOverride(0, "Assets/missing/material")));
            BundleThrows<ArgumentException>(() => new PrefabMaterialOverride(0, "Assets/test/bundle/glow", blueprint: true));
            BundleThrows<ArgumentNullException>(() => new PrefabMaterialOverride(0, (Material)null!));
        }
        finally
        {
            VirtualIconRegistry.ResetForTests();
            ModelRuntime.ResetForTests();
            AssetBundle.TestAssets.Remove(Path.GetFullPath(bundlePath));
            Directory.Delete(root, recursive: true);
        }
    }

    private static void BundleThrows<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
