using System;
using System.IO;
using System.Linq;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class MountedIconTests
{
    internal static void Run()
    {
        VirtualIconRegistry.ResetForTests();
        const string owner = "mod.icons";
        const string fixture = "DSPCore.IconFixture";
        const string assemblyPrefix = "Assets/test/assembly/";
        const string resourcePrefix = "Fixture.Icons.";
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture + ".dll");
        var root = Path.Combine(AppContext.BaseDirectory, "mount-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var pack = ModResources.Pack(owner, root, typeof(MountedIconTests).Assembly);
            pack.Root(owner, owner);
            Equal(false, VirtualIcons.TryGet(assemblyPrefix + "sample", out _));
            var result = pack.MountResourceAssembly(Path.Combine("Fixtures", fixture + ".dll"), resourcePrefix, assemblyPrefix);
            var virtualPath = assemblyPrefix + "sample";
            Equal(1, result.IconCount);
            Equal(virtualPath, result.IconPaths.Single());
            Equal(fixturePath, result.SourcePath);
            Equal(true, VirtualIcons.TryGet(virtualPath, out var sprite));
            Equal(true, VirtualIcons.TryGet(virtualPath, out var cached));
            Equal(true, ReferenceEquals(sprite, cached));
            Equal(TextureFormat.ARGB32, sprite.texture.format);
            Equal(true, sprite.texture.HasMipChain);
            Equal(true, sprite.texture.UpdatedMipmaps);
            Equal(true, sprite.texture.KeptReadable);
            Equal(FilterMode.Bilinear, sprite.texture.filterMode);
            Equal(TextureWrapMode.Clamp, sprite.texture.wrapMode);
            Equal(16 * 16, sprite.texture.Pixels?.Length);
            Equal(TextureFormat.RGBA32, ((Texture2D)UnityEngine.Object.LastDestroyed!).format);
            Equal(null, IconRuntime.LoadPngSprite(Array.Empty<byte>()));
            Equal(TextureFormat.RGBA32, ((Texture2D)UnityEngine.Object.LastDestroyed!).format);

            Equal(true, VirtualIconRuntimePatches.TryResolveVirtualIcon(virtualPath, typeof(Sprite), out var spriteResult));
            Equal(true, ReferenceEquals(sprite, spriteResult));
            Equal(true, VirtualIconRuntimePatches.TryResolveVirtualIcon(virtualPath, typeof(Texture2D), out var textureResult));
            Equal(true, ReferenceEquals(sprite.texture, textureResult));
            Equal(false, VirtualIconRuntimePatches.TryResolveVirtualIcon(virtualPath, typeof(string), out _));
            Equal(false, VirtualIconRuntimePatches.TryResolveVirtualIcon(assemblyPrefix + "missing", typeof(Sprite), out _));
            Equal(false, VirtualIconRuntimePatches.TryResolveVirtualIcon(null, typeof(Sprite), out _));

            var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(candidate => candidate.GetName().Name == fixture);
            var mod = DspCore.Bind("mod.companion", ModKind.Standard, root);
            var other = DspCore.Bind("mod.separate", ModKind.Standard, root);
            var resources = mod.Resources;
            Equal(mod.Assembly, mod.ResourceAssembly);
            Equal(mod, mod.UseResourceAssembly(Path.Combine("Fixtures", fixture + ".dll")));
            Equal(assembly, mod.ResourceAssembly);
            Equal(typeof(MountedIconTests).Assembly, mod.Assembly);
            Equal(other.Assembly, other.ResourceAssembly);
            Throws<FileNotFoundException>(() => mod.UseResourceAssembly("missing.dll"));
            Equal("Assets/companion/sample", resources.MountResourceAssembly("Fixture.Icons", "Assets/companion/").Single());
            Equal("Assets/peer/sample", other.UseResourceAssembly(assembly).Resources
                .MountResourceAssembly(resourcePrefix, "Assets/peer/").Single());
            other.UseResourceAssembly(other.Assembly);
            Equal(assembly, mod.ResourceAssembly);
            Throws<InvalidDataException>(() => other.Resources.MountResourceAssembly(resourcePrefix, "Assets/peer/"));
            Equal(true, VirtualIcons.TryGet("Assets/peer/sample", out _));

            var nested = pack.MountResourceAssembly(assembly, resourcePrefix, assemblyPrefix + "nested/");
            Equal(assemblyPrefix + "nested/sample", nested.IconPaths.Single());
            Throws<InvalidOperationException>(() => ModResources.Pack("mod.other", root, typeof(MountedIconTests).Assembly).MountResourceAssembly(assembly, resourcePrefix, assemblyPrefix));
            Throws<InvalidDataException>(() => pack.MountResourceAssembly(assembly, "NoIcons.", assemblyPrefix));
            Equal(true, VirtualIcons.TryGet(virtualPath, out cached) && ReferenceEquals(sprite, cached));
            Throws<ArgumentException>(() => pack.MountResourceAssembly(assembly, resourcePrefix, "Assets/no-trailing-slash"));
            Throws<FileNotFoundException>(() => pack.MountResourceAssembly("missing.dll", resourcePrefix, assemblyPrefix));

            Directory.CreateDirectory(Path.Combine(root, "png", "nested"));
            using (var png = assembly.GetManifestResourceStream(resourcePrefix + "sample.png")!)
            using (var output = File.Create(Path.Combine(root, "png", "nested", "file.png"))) png.CopyTo(output);
            const string diskPath = "Assets/test/disk/nested/file";
            Equal(diskPath, pack.MountIconDirectory("png", "Assets/test/disk/").Single());
            Equal(true, VirtualIcons.TryGet(diskPath, out var parentSprite));
            var peer = ModResources.Pack("mod.other", root, typeof(MountedIconTests).Assembly);
            peer.MountIconDirectory("png/nested", "Assets/test/disk/nested/");
            Equal(true, VirtualIcons.TryGet(diskPath, out var childSprite));
            Equal(false, ReferenceEquals(parentSprite, childSprite));
            pack.MountIconDirectory("png", "Assets/test/disk/");
            Equal(true, VirtualIconRuntimePatches.TryResolveVirtualIcon(diskPath.ToUpperInvariant(), typeof(Texture2D), out var visible));
            Equal(true, ReferenceEquals(childSprite.texture, visible));
            Equal(false, UnityEngine.Object.Destroyed.Contains(childSprite.texture));
            File.WriteAllBytes(Path.Combine(root, "sample.bundle"), new byte[] { 1 });
            Equal(2, pack.MountAssetBundle("sample.bundle", "Assets/test/bundle/", "assets/icons/").IconPaths.Count);
            Equal(true, VirtualIcons.TryGet("Assets/test/bundle/texture", out _));
            Equal(false, VirtualIcons.TryGet("Assets/test/bundle/hidden", out _));

            pack.IconFromAssemblyFile("fixture-single", fixturePath, resourcePrefix + "sample.png");
            Equal(true, Icons.TryGet("fixture-single", out var single) && IconRuntime.ResolveSprite(single) != null);
            var item = new ItemProto { ID = 3001 };
            var itemBuilder = new ItemProtoBuilder(owner, "virtual", item).Icon(virtualPath);
            Equal(virtualPath, itemBuilder.Proto.IconPath);
            var recipe = new RecipeProtoBuilder(owner, "bundle", new RecipeProto { ID = 3002 })
                .IconFromAssetBundle(Path.Combine(root, "sample.bundle"), "assets/icons/sprite.png");
            DspCore.Bind(owner, ModKind.Standard, assembly: assembly);
            var tech = new TechProtoBuilder(owner, "embedded", new TechProto { ID = 3003 })
                .IconFromEmbedded(resourcePrefix + "sample.png");
            Equal(true, Icons.TryGet(owner + ".icon.tech.embedded", out var embedded) &&
                embedded.AssetPath == IconAssetPaths.Embedded(assembly, resourcePrefix + "sample.png"));
            LDB.items.dataArray = new[] { item, new ItemProto { ID = 3004 } };
            LDB.recipes.dataArray = new[] { recipe.Proto };
            LDB.techs.dataArray = new[] { tech.Proto };
            pack.BindAssemblyIconToProto("fixture-binding", fixturePath, resourcePrefix + "sample.png", ProtoKind.Item, 3004);
            IconRuntime.ApplyIcons();
            Equal(true, ReferenceEquals(sprite, item.IconSprite));
            Equal(true, recipe.Proto.IconSprite != null && tech.Proto.IconSprite != null && LDB.items.dataArray[1].IconSprite != null);

            pack.Icon("mounted", virtualPath);
            Equal(true, Icons.TryGet("mounted", out var descriptor));
            Equal(true, ReferenceEquals(sprite, IconRuntime.ResolveSprite(descriptor)));
            pack.MountResourceAssembly(assembly, resourcePrefix, assemblyPrefix);
            Equal(true, VirtualIcons.TryGet(virtualPath, out var replacement));
            Equal(false, ReferenceEquals(sprite, replacement));
            Equal(true, ReferenceEquals(replacement, IconRuntime.ResolveSprite(descriptor)));

            Equal(true, VirtualIconRuntimePatches.TryResolveVirtualIcon(virtualPath, typeof(Texture2D), out var refreshed));
            Equal(true, ReferenceEquals(replacement.texture, refreshed));
            Equal(false, VirtualIconRuntimePatches.TryResolveVirtualIcon("Icons/Vanilla", typeof(Sprite), out _));
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) VirtualIconRuntimePatches.TryResolveVirtualIcon("Icons/Vanilla", typeof(Sprite), out _);
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            VirtualIconRegistry.ResetForTests();
        }
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new InvalidOperationException($"Icon mount test expected {expected}, got {actual}.");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
