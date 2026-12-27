using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void IndependentResources()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var mod = DspCore.Bind("source.first", ModKind.Standard, root);
        var other = DspCore.Bind("source.second", ModKind.Standard, root);
        var file = Path.Combine(root, "mixed.bundle");
        var original = mod.Resources.Assembly;
        File.WriteAllBytes(file, [1]);
        var chip = Sprite.Create(new Texture2D(8, 8, TextureFormat.RGBA32, false), new Rect(), new Vector2(), 100);
        var machine = new GameObject("machine");
        var folder = Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N")));
        static TextAsset Text(string json) => new() { bytes = Encoding.UTF8.GetBytes(json) };
        AssetBundle.RegisterTestAssets(file, new()
        {
            ["assets/icons/sample.png"] = chip,
            ["assets/models/machine.prefab"] = machine,
            ["assets/lang/en-us.json"] = Text("""{"source.test":"Bundle"}"""),
            ["assets/labels.json"] = Text("""{"source.single":{"de":"Hallo"}}""")
        });
        try
        {
            var a = mod.Resources.FromAssembly("DSPCore.IconFixture.dll");
            var b = mod.Resources.FromAssetBundle("mixed.bundle");
            var peer = other.Resources.FromAssembly("DSPCore.IconFixture.dll");
            var disk = mod.Resources.FromDirectory(folder.Name);
            File.WriteAllText(Path.Combine(folder.FullName, "zh-CN.json"), """{"source.test":"磁盘"}""");
            Directory.CreateDirectory(Path.Combine(folder.FullName, "icons"));
            File.WriteAllBytes(Path.Combine(folder.FullName, "icons", "sample.png"), a.ReadBytes("icons/sample.png"));
            var files = mod.Resources.FromDirectory(".");
            var localPath = files.Path(folder.Name + "/icons/sample");
            True(ModResources.TryGetIcon(localPath, out var local) && local.texture.width == 16, "dot resolves relative to the plugin root");
            Equal("Assets/sample", disk.Mount("icons", "Assets/")[0], "root prefix remains available");
            Reject<ArgumentException>(() => disk.Mount("icons", "Assets/DSPCore.Private/"));
            Reject<InvalidDataException>(() => a.ReadBytes("json"));
            Equal("Assets/source/dll/sample", a.Mount("icons", "Assets/source/dll/")[0], "DLL strips the chosen folder");
            Equal("Assets/source/bundle/sample", b.Mount("icons", "Assets/source/bundle/")[0], "bundle strips assets and chosen folder");
            var external = AssetBundle.LoadFromFile(file)!;
            var supplied = mod.Resources.FromAssetBundle(external);
            True(ReferenceEquals(supplied, mod.Resources.FromAssetBundle(external)), "reuse an existing bundle instance");
            var prefabPath = supplied.Path("models/machine");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefabPath, typeof(GameObject), out var prefab) &&
                ReferenceEquals(machine, prefab), "model path resolves to the existing bundle's prefab");
            True(ReferenceEquals(machine, supplied.Load<GameObject>("models/machine")), "typed lookup reuses the original prefab");
            Equal(1, external.AssetNameReads, "opening an existing bundle indexes its names once");
            Equal("Assets/source/external/sample", supplied.Mount("icons", "Assets/source/external/")[0], "borrowed bundle uses the same relative folder");
            True(ModResources.TryGetIcon("Assets/source/external/sample", out var mounted) && ReferenceEquals(mounted, chip), "external mount exposes the supplied sprite");
            var filePrefab = b.Path("models/machine");
            True(filePrefab != prefabPath, "file and borrowed mounts have distinct model bindings");
            var first = a.Path("icons/sample");
            var second = b.Path("icons/sample");
            True(first != second && first != peer.Path("icons/sample"), "same relative path is private to each source and owner");
            Equal(first, mod.Resources.FromAssembly("DSPCore.IconFixture.dll").Path("icons/sample.png"), "reopening keeps the original path");
            True(ReferenceEquals(original, mod.Resources.Assembly), "opening sources preserves the plugin assembly");
            Reject<FileNotFoundException>(() => mod.Resources.FromAssembly("absent.dll"));
            Reject<FileNotFoundException>(() => a.Path("icons/unknown"));
            Reject<ArgumentException>(() => a.Path("../icons/sample"));
            mod.Localization.Add("tt.embedded", en: "old").Load(a, "labels.json").Load(b, "lang").Load(b, "labels.json")
                .Load(files, folder.Name);
            Equal("Recipe {0}", ModResources.Translate("tt.embedded", "en"), "embedded JSON");
            Equal("Bundle", ModResources.Translate("source.test", "en"), "bundle language");
            Equal("磁盘", ModResources.Translate("source.test", "zh"), "directory language");
            Equal("Hallo", ModResources.Translate("source.single", "de"), "bundle JSON");
            mod.Localization.Add("source.test", en: "override").Load(b, "lang");
            Equal("override", ModResources.Translate("source.test", "en"), "reloading the same source preserves overrides");
            mod.ImportContent(a, "content.json");
            var bank = a.AudioBank("audio/bank", "intro");
            Equal("intro", bank.TrackNames[0], "mixed DLL retains audio declaration");
            False(bank.Load(), "no BGM template in stubs");
            Stream? observed = null;
            byte[]? actual = null;
            GameObject.FindHandler = _ => new GameObject();
            AssetBundle.StreamLoader = stream =>
            {
                observed = stream;
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                actual = buffer.ToArray();
                return null;
            };
            False(bank.Load(), "invalid audio bundle fails without taking over BGM");
            True(observed != null && !observed.CanRead, "failed audio load closes the source stream");
            using var expected = a.Assembly!.GetManifestResourceStream("Fixture.audio.bank")!;
            using var expectedBytes = new MemoryStream();
            expected.CopyTo(expectedBytes);
            True(expectedBytes.ToArray().AsSpan().SequenceEqual(actual), "audio loader reads the intended DLL resource");
            var page = TabSlot.Vanilla(1);
            mod.CreateProtos(data =>
            {
                data.CreateItem("a", EItemType.Material, 100, first, "one", page.GridIndex(1, 1));
                data.CreateItem("b", EItemType.Material, 100, second, "two", page.GridIndex(1, 2));
            });
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            Equal(17, mod.TestPhase().GetItem("embedded-part").StackSize, "content from the same DLL registers in Data");
            var fromDll = mod.TestPhase().GetItem("a");
            var fromBundle = mod.TestPhase().GetItem("b");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset(fromDll.IconPath, typeof(Sprite), out var sprite) &&
                sprite is Sprite image && image.texture.width == 16, "DLL icon survives projection and bundle access");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset(fromBundle.IconPath, typeof(Sprite), out var loaded) &&
                ReferenceEquals(chip, loaded), "bundle sprite reaches the game unchanged");
            True(ReferenceEquals(sprite, a.Load<Sprite>("icons/sample")), "direct loads reuse the projected sprite");
            True(mod.Resources.TryGetAssetBundle("mixed.bundle", out var bundle), "file bundle remains available");
            True(ReferenceEquals(b, mod.Resources.FromAssetBundle(bundle!)), "reopening a file handle keeps its original source");
            var borrowed = other.Resources.FromAssetBundle("mixed.bundle");
            True(borrowed.Path("icons/sample") != second, "owners sharing a file keep separate paths");
            var start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                VirtualIconRuntimePatches.TryResolveVirtualAsset(first, typeof(Sprite), out _);
                VirtualIconRuntimePatches.TryResolveVirtualAsset(second, typeof(Sprite), out _);
                VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/vanilla/missing", typeof(Sprite), out _);
            }
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "steady private hits and misses allocate nothing");
            VirtualIconRegistry.ReleaseAll();
            False(AudioAssetBundleExtensions.Unloads.Exists(entry => entry.Item1 == external), "external bundle remains caller-owned");
            False(VirtualIconRuntimePatches.TryResolveVirtualAsset(prefabPath, typeof(GameObject), out _), "model alias expires with the source");
            False(UnityEngine.Object.Destroyed.Contains(machine), "borrowed model survives cleanup");
            external.Unload(false);
            Equal(1, AudioAssetBundleExtensions.Unloads.FindAll(entry => entry.Item1 == bundle && !entry.Item2).Count, "shared file unloaded once");
            True(UnityEngine.Object.Destroyed.Contains(sprite) && UnityEngine.Object.Destroyed.Contains(((Sprite)sprite).texture), "owned sprite and texture released");
            Reject<ObjectDisposedException>(() => a.Path("icons/sample"));
            False(VirtualIcons.TryGet(first, out _) || VirtualIcons.TryGet(second, out _), "teardown removes both paths");
            var moved = new ModResourcePack(mod.Guid, folder.FullName, original);
            File.WriteAllBytes(Path.Combine(folder.FullName, "icons", "example-recipe.png"), File.ReadAllBytes(Path.Combine(folder.FullName, "icons", "sample.png")));
            var recipePath = moved.FromDirectory(".").Path("icons/example-recipe");
            True(ModResources.TryGetIcon(recipePath, out var recipeIcon) && recipeIcon.texture.width == 16, "recipe icon resolves from its source root");
            var movedFile = Path.Combine(folder.FullName, "mixed.bundle");
            File.Copy(file, movedFile);
            AssetBundle.RegisterTestAssets(movedFile, AssetBundle.TestAssets[file]);
            try
            {
                var movedExternal = AssetBundle.LoadFromFile(movedFile)!;
                var movedSource = moved.FromAssetBundle(movedExternal);
                Equal(prefabPath, movedSource.Path("models/machine"), "borrowed prefab binding survives relocation and reversed order");
                Equal(filePrefab, moved.FromAssetBundle("mixed.bundle").Path("models/machine"), "file prefab binding survives relocation");
                Equal(second, moved.FromAssetBundle("mixed.bundle").Path("icons/sample"), "file identity survives relocation");
                Equal(first, moved.FromAssembly(a.Assembly!).Path("icons/sample"), "assembly identity survives reversed order");
                True(other.Resources.FromAssetBundle(movedExternal).Path("models/machine") != prefabPath, "same prefab is isolated by owner");
                Reject<InvalidOperationException>(() => moved.FromAssetBundle(AssetBundle.LoadFromFile(movedFile)!));
                Reject<ArgumentException>(() => moved.FromAssetBundle(new AssetBundle()));
                True(ReferenceEquals(machine, movedSource.Load<GameObject>("models/machine")), "rejected duplicate cannot replace a borrowed prefab");
                VirtualIconRegistry.ReleaseAll();
                movedExternal.Unload(false);
            }
            finally { AssetBundle.TestAssets.Remove(movedFile); }
            False(UnityEngine.Object.Destroyed.Contains(chip), "source never destroys a borrowed sprite");
        }
        finally
        {
            VirtualIconRegistry.ReleaseAll();
            GameObject.FindHandler = null;
            AssetBundle.StreamLoader = null;
            folder.Delete(true);
            AssetBundle.TestAssets.Remove(file);
            File.Delete(file);
        }
    }
}
