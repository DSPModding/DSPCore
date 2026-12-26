using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class IconMountIntegrityTests
{
    internal static void Run()
    {
        DspCore.ResetForTests();
        VirtualIconRegistry.ResetForTests();
        UnityEngine.Resources.TestAssets.Clear();
        UnityEngine.Object.Destroyed.Clear();
        var root = Path.Combine(Path.GetTempPath(), "dspcore-icon-integrity-" + Guid.NewGuid().ToString("N"));
        var dirA = Path.Combine(root, "dirA");
        var dirB = Path.Combine(root, "dirB");
        var pngDir = Path.Combine(root, "png");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(pngDir);
        var pathA = Path.Combine(dirA, "same.bundle");
        var pathB = Path.Combine(dirB, "same.bundle");
        File.WriteAllBytes(pathA, new byte[] { 1 });
        File.WriteAllBytes(pathB, new byte[] { 2 });
        File.WriteAllBytes(Path.Combine(pngDir, "icon.png"), new byte[] { 1 });
        var spriteA = Sprite.Create(new Texture2D(4, 4, TextureFormat.RGBA32, false), new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
        var textureA = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var spriteB = Sprite.Create(new Texture2D(4, 4, TextureFormat.RGBA32, false), new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
        AssetBundle.RegisterTestAssets(pathA, new Dictionary<string, UnityEngine.Object>
        {
            ["assets/icons/Machine.png"] = spriteA,
            ["assets/icons/Pure.png"] = textureA
        });
        AssetBundle.RegisterTestAssets(pathB, new Dictionary<string, UnityEngine.Object>
        {
            ["assets/icons/Machine.png"] = spriteB,
            ["assets/icons/Pure.png"] = new Texture2D(4, 4, TextureFormat.RGBA32, false)
        });
        try
        {
            File.Copy(Path.Combine(pngDir, "icon.png"), Path.Combine(root, "second.png"));
            CheckResourcePaths(root, spriteA, spriteB);
            var packA = ModResources.Pack("mod.a", root);
            var mountA = packA.MountAssetBundle("dirA/same.bundle", "Assets/Test/Case/", "assets/icons/");
            Equal(2, mountA.IconPaths.Count);
            True(VirtualIcons.TryGet("assets/test/case/machine", out var lower));
            True(ReferenceEquals(spriteA, lower));
            True(VirtualIconRuntimePatches.TryResolveVirtualIcon("ASSETS/TEST/CASE/PURE", typeof(Sprite), out var pureSprite));
            True(pureSprite is Sprite && ReferenceEquals(textureA, ((Sprite)pureSprite!).texture));
            True(VirtualIconRuntimePatches.TryResolveVirtualIcon("Assets/Test/Case/Pure", typeof(Texture2D), out var pureTexture));
            True(ReferenceEquals(textureA, pureTexture));
            True(VirtualIcons.TryGet("Assets/Test/Case/Pure", out var pureSpriteAgain));
            True(ReferenceEquals(pureSprite, pureSpriteAgain));

            var packB = ModResources.Pack("mod.b", root);
            Throws<InvalidOperationException>(() => packB.MountAssetBundle("dirB/same.bundle", "assets/test/case/", "assets/icons/"));
            Equal(1, VirtualIcons.GetMounts().Count);
            True(VirtualIcons.TryGet("Assets/Test/Case/Machine", out var stillMounted));
            True(ReferenceEquals(spriteA, stillMounted));

            var trimPack = ModResources.Pack(" mod.trim ", root);
            trimPack.MountAssetBundle("dirA/same.bundle", "Assets/Test/Trim/", "assets/icons/");
            Equal("mod.trim", VirtualIcons.GetMounts().Single(m => m.PathPrefix == "Assets/Test/Trim/").OwnerModGuid);
            var trimPack2 = ModResources.Pack("mod.trim", root);
            trimPack2.MountAssetBundle("dirA/same.bundle", "Assets/Test/Trim/", "assets/icons/");
            Equal("mod.trim", VirtualIcons.GetMounts().Single(m => m.PathPrefix == "Assets/Test/Trim/").OwnerModGuid);
            Equal(1, VirtualIcons.GetMounts().Count(m => string.Equals(m.PathPrefix, "Assets/Test/Trim/", StringComparison.OrdinalIgnoreCase)));
            Throws<ArgumentException>(() => ModResources.Pack("   ").MountAssetBundle(pathA, "Assets/Test/Whitespace/", "assets/icons/"));

            var remountPack = ModResources.Pack("mod.remount", root);
            remountPack.MountIconDirectory("png", "Assets/Test/Remount/");
            True(VirtualIcons.TryGet("Assets/Test/Remount/icon", out var oldSprite));
            var oldTexture = oldSprite.texture;
            UnityEngine.Object.Destroyed.Clear();
            remountPack.MountIconDirectory("png", "Assets/Test/Remount/");
            True(VirtualIcons.TryGet("Assets/Test/Remount/icon", out var newSprite));
            False(ReferenceEquals(oldSprite, newSprite));
            Equal(1, UnityEngine.Object.Destroyed.Count(o => ReferenceEquals(o, oldSprite)));
            Equal(1, UnityEngine.Object.Destroyed.Count(o => ReferenceEquals(o, oldTexture)));
            False(UnityEngine.Object.Destroyed.Contains(newSprite.texture));
            File.Move(Path.Combine(pngDir, "icon.png"), Path.Combine(pngDir, "renamed.png"));
            remountPack.MountIconDirectory("png", "Assets/Test/Remount/");
            False(VirtualIcons.TryGet("Assets/Test/Remount/icon", out _));
            True(VirtualIcons.TryGet("Assets/Test/Remount/renamed", out var renamed));
            False(ReferenceEquals(newSprite, renamed));
            True(UnityEngine.Object.Destroyed.Contains(newSprite));

            var aliasPackA = ModResources.Pack("mod.alias.a", root);
            var aliasMountA = aliasPackA.MountAssetBundle("dirA/same.bundle", "Assets/Test/AliasA/", "assets/icons/");
            var aliasPackB = ModResources.Pack("mod.alias.b", root);
            var aliasMountB = aliasPackB.MountAssetBundle("dirB/same.bundle", "Assets/Test/AliasB/", "assets/icons/");
            True(VirtualIcons.TryGet("Assets/Test/AliasB/Machine", out var machineB) && ReferenceEquals(spriteB, machineB));
            True(VirtualIcons.TryGet("Assets/Test/AliasA/Machine", out var machineA) && ReferenceEquals(spriteA, machineA));
            ExistingProtoIcons(spriteA, spriteB);
            BuilderIconPaths(packA, spriteA, spriteB);
            True(ModResources.TryGetAssetBundle("same.bundle", out var byName));
            True(ReferenceEquals(aliasMountA.Bundle, byName));
            True(ModResources.TryGetAssetBundle(pathA, out var byPathA));
            True(ReferenceEquals(aliasMountA.Bundle, byPathA));
            True(ModResources.TryGetAssetBundle(pathB, out var byPathB));
            True(ReferenceEquals(aliasMountB.Bundle, byPathB));
            True(ModResources.TryGetAssetBundle("Assets/Test/AliasB/", out var byPrefixB));
            True(ReferenceEquals(aliasMountB.Bundle, byPrefixB));
            False(ModResources.TryGetAssetBundle("bad|name", out _));
            False(ModResources.TryGetAssetBundle("bad\0name", out _));

            var invalidBundle = IconRuntime.LoadBundleFromFile(pathA);
            True(invalidBundle != null);
            var invalidMount = MountedBundleRuntime.Mount("mod.invalid", invalidBundle!, "bad\0name", "Assets/Test/Invalid/", "assets/icons/", null);
            Equal(2, invalidMount.IconCount);
            True(VirtualIcons.TryGet("Assets/Test/Invalid/Machine", out var invalidMachine));
            True(ReferenceEquals(spriteA, invalidMachine));
            True(ModResources.TryGetAssetBundle("Assets/Test/Invalid/", out var invalidLookup));
            True(ReferenceEquals(invalidBundle, invalidLookup));

            var resourcesTexture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            UnityEngine.Resources.TestAssets["Icons/PureTexture"] = resourcesTexture;
            ModResources.Pack("mod.res", root).Icon("pure-resource", "Icons/PureTexture");
            True(Icons.TryGet("pure-resource", out var resourceDescriptor));
            var resourceSprite = IconRuntime.ResolveSprite(resourceDescriptor);
            True(resourceSprite != null);
            True(ReferenceEquals(resourcesTexture, resourceSprite!.texture));
            ModResources.Pack("mod.res").IconFromAssetBundle("pure-bundle", pathA, "assets/icons/Pure.png");
            True(Icons.TryGet("pure-bundle", out var bundleDescriptor));
            var bundleSprite = IconRuntime.ResolveSprite(bundleDescriptor);
            True(bundleSprite != null);
            True(ReferenceEquals(textureA, bundleSprite!.texture));

            var cargoItem = new ItemProto { ID = 8101 };
            var face = new Color(0.1f, 0.2f, 0.3f, 0.4f);
            var side = new Color(0.5f, 0.6f, 0.7f, 0.8f);
            Equal("item", Throws<ArgumentNullException>(() => CargoIconColors.Register((ItemProto)null!, face, side)).ParamName);
            Equal("item", Throws<ArgumentNullException>(() => CargoIconColors.Register((ItemProto)null!, new IconToolNew.IconDesc())).ParamName);
            Equal("material", Throws<ArgumentNullException>(() => CargoIconColors.Register(cargoItem, null!)).ParamName);
            CargoIconColors.Register(cargoItem, face, side);
            LDB.items.dataArray = new[] { cargoItem };
            var atlas = new IconSet { itemDescArr = new float[80] };
            atlas.itemIconIndex[cargoItem.ID] = 1;
            CargoIconColors.Apply(atlas);
            Equal(face[0], atlas.itemDescArr[40]);
            Equal(face[3], atlas.itemDescArr[43]);
            Equal(side[0], atlas.itemDescArr[44]);
            Equal(1f, atlas.itemDescArr[51]);
            Parallel.For(0, 200, i =>
            {
                if ((i & 1) == 0)
                {
                    CargoIconColors.Register(cargoItem, face, side);
                }
                else
                {
                    var concurrentAtlas = new IconSet { itemDescArr = new float[80] };
                    concurrentAtlas.itemIconIndex[cargoItem.ID] = 1;
                    CargoIconColors.Apply(concurrentAtlas);
                    Equal(face[3], concurrentAtlas.itemDescArr[43]);
                    Equal(side[2], concurrentAtlas.itemDescArr[46]);
                }
            });

            Equal("AB", Encoding.ASCII.GetString(IconSetDxbcPatcher.DecodeLz4Block(new byte[] { 0x20, (byte)'A', (byte)'B' }, 0, 3, 2)));
            Throws<ArgumentNullException>(() => IconSetDxbcPatcher.DecodeLz4Block(null!, 0, 0, 0));
            Throws<ArgumentOutOfRangeException>(() => IconSetDxbcPatcher.DecodeLz4Block(Array.Empty<byte>(), -1, 0, 0));
            Throws<ArgumentOutOfRangeException>(() => IconSetDxbcPatcher.DecodeLz4Block(Array.Empty<byte>(), 0, -1, 0));
            Throws<ArgumentOutOfRangeException>(() => IconSetDxbcPatcher.DecodeLz4Block(Array.Empty<byte>(), 0, 0, -1));
            Throws<ArgumentException>(() => IconSetDxbcPatcher.DecodeLz4Block(new byte[4], 1, int.MaxValue, 0));
            Throws<InvalidDataException>(() => IconSetDxbcPatcher.DecodeLz4Block(new byte[] { 0x10, (byte)'A', 0x01 }, 0, 3, 2));
            Throws<InvalidDataException>(() => IconSetDxbcPatcher.DecodeLz4Block(new byte[] { 0x10, (byte)'A', 0x00, 0x00 }, 0, 4, 2));
            var literalOverflow = new byte[8_421_507];
            literalOverflow[0] = 0xF0;
            for (var i = 1; i < literalOverflow.Length - 1; i++) literalOverflow[i] = 0xFF;
            Throws<InvalidDataException>(() => IconSetDxbcPatcher.DecodeLz4Block(literalOverflow, 0, literalOverflow.Length, 16));
            var matchOverflow = new byte[8_421_510];
            matchOverflow[0] = 0x1F;
            matchOverflow[1] = (byte)'A';
            matchOverflow[2] = 0x01;
            matchOverflow[3] = 0x00;
            for (var i = 4; i < matchOverflow.Length - 1; i++) matchOverflow[i] = 0xFF;
            Throws<InvalidDataException>(() => IconSetDxbcPatcher.DecodeLz4Block(matchOverflow, 0, matchOverflow.Length, 64));

            True(IconSetDxbcPatcher.PatchSerializedShaderObject(null!, 0.04f, false, true, out var nullOps) == null);
            Equal(0, nullOps);
            True(IconSetDxbcPatcher.PatchSerializedShaderObject(new byte[10], 0.04f, false, true, out var shortOps) == null);
            Equal(0, shortOps);
            var corruptedShader = new byte[64];
            WriteInt(corruptedShader, 0, 1);
            WriteInt(corruptedShader, 4, 4);
            WriteInt(corruptedShader, 8, 1);
            WriteInt(corruptedShader, 12, 1);
            WriteInt(corruptedShader, 16, 0);
            WriteInt(corruptedShader, 20, 1);
            WriteInt(corruptedShader, 24, 1);
            WriteInt(corruptedShader, 28, 2);
            WriteInt(corruptedShader, 32, 1);
            WriteInt(corruptedShader, 36, 1);
            WriteInt(corruptedShader, 40, 8);
            WriteInt(corruptedShader, 44, 2);
            corruptedShader[48] = 0xF0;
            corruptedShader[49] = 0xFF;
            True(IconSetDxbcPatcher.PatchSerializedShaderObject(corruptedShader, 0.04f, false, true, out var corruptedOps) == null);
            Equal(0, corruptedOps);
            var malformedCounts = new byte[64];
            WriteInt(malformedCounts, 0, 1);
            WriteInt(malformedCounts, 4, 4);
            WriteInt(malformedCounts, 8, int.MaxValue);
            True(IconSetDxbcPatcher.PatchSerializedShaderObject(malformedCounts, 0.04f, false, true, out var malformedOps) == null);
            Equal(0, malformedOps);
        }
        finally
        {
            VirtualIconRegistry.ResetForTests();
            UnityEngine.Resources.TestAssets.Clear();
            AssetBundle.TestAssets.Remove(Path.GetFullPath(pathA));
            AssetBundle.TestAssets.Remove(Path.GetFullPath(pathB));
            Directory.Delete(root, recursive: true);
        }
    }

    private static void ExistingProtoIcons(Sprite first, Sprite second)
    {
        const string original = "Assets/Test/AliasA/Machine";
        const string replacement = "Assets/Test/AliasB/Machine";
        var item = new ItemProto { ID = 1001, IconPath = original };
        var inherited = new RecipeProto { ID = 1, Results = [item.ID] };
        var recipe = new RecipeProto { ID = 2, Results = [item.ID], IconPath = replacement };
        var tech = new TechProto { ID = 1001, IconPath = original };
        var signal = new SignalProto { ID = 1, IconPath = original };
        var control = new ItemProto { ID = 1002, IconPath = "Icons/Vanilla" };
        var items = LDB.items.dataArray;
        var recipes = LDB.recipes.dataArray;
        var techs = LDB.techs.dataArray;
        var signals = LDB.signals.dataArray;
        try
        {
            LDB.items.dataArray = [item, control];
            LDB.recipes.dataArray = [inherited, recipe];
            LDB.techs.dataArray = [tech];
            LDB.signals.dataArray = [signal];
            IconRuntime.ApplyIcons();
            True(ReferenceEquals(first, item.IconSprite) && ReferenceEquals(first, inherited.IconSprite));
            True(ReferenceEquals(second, recipe.IconSprite) && recipe.hasIcon && !inherited.hasIcon);
            True(ReferenceEquals(first, tech.IconSprite) && ReferenceEquals(first, signal.IconSprite));

            item.IconPath = tech.IconPath = signal.IconPath = replacement;
            recipe.IconPath = original;
            IconRuntime.ApplyIcons();
            True(ReferenceEquals(second, item.IconSprite) && ReferenceEquals(second, inherited.IconSprite));
            True(ReferenceEquals(first, recipe.IconSprite) && recipe.hasIcon && !inherited.hasIcon);
            True(ReferenceEquals(second, tech.IconSprite) && ReferenceEquals(second, signal.IconSprite));
            True(control.IconSprite == null && control.IconPath == "Icons/Vanilla");
        }
        finally
        {
            LDB.items.dataArray = items;
            LDB.recipes.dataArray = recipes;
            LDB.techs.dataArray = techs;
            LDB.signals.dataArray = signals;
        }
    }

    private static void BuilderIconPaths(ModResourcePack pack, Sprite vanilla, Sprite mounted)
    {
        const string owner = "mod.fe";
        const string path = "Icons/Tech/1134";
        const string late = "Assets/Test/Late/Machine";
        const string ready = "Assets/Test/AliasB/Machine";
        var item = new ItemProtoBuilder(owner, "latest", new ItemProto { ID = 8201 }).Icon(late).Icon(ready).Proto;
        var file = new ItemProtoBuilder(owner, "file", new ItemProto { ID = 8202 }).Icon(ready).Icon("second.png").Proto;
        var recipe = new RecipeProtoBuilder(owner, "latest", new RecipeProto { ID = 8203 })
            .Icon(late).Icon("Icons/Missing", fallbackPath: path).Proto;
        var tech = new TechProtoBuilder(owner, "latest", new TechProto { ID = 8204 })
            .Icon("Icons/Missing", fallbackPath: ready).Proto;
        var copy = new ItemProtoBuilder(owner, "copy", new ItemProto { ID = 8205 }).Icon(late).Icon(path).Proto;
        Equal(path, copy.IconPath);
        var reused = new ItemProtoBuilder(owner, "reuse", new ItemProto { ID = 8206 })
            .Icon(copy.IconPath, fallbackPath: ready).Proto;
        var diskFallback = new ItemProtoBuilder(owner, "disk-fallback", new ItemProto { ID = 8208 })
            .Icon("Icons/Missing", fallbackPath: "second.png").Proto;
        var edited = new ItemProtoBuilder(owner, "edited", new ItemProto { ID = 8209 }).Icon(late).Proto;
        edited.IconPath = path;
        var inherited = new RecipeProto { ID = 8207, Results = [item.ID] };
        pack.MountAssetBundle("dirA/same.bundle", "Assets/Test/Late/", "assets/icons/");
        Equal(ready, item.IconPath);
        Equal(path, copy.IconPath);
        var items = LDB.items.dataArray;
        var recipes = LDB.recipes.dataArray;
        var techs = LDB.techs.dataArray;
        try
        {
            LDB.items.dataArray = [item, file, copy, reused, diskFallback, edited];
            LDB.recipes.dataArray = [recipe, inherited];
            LDB.techs.dataArray = [tech];
            for (var pass = 0; pass < 2; pass++)
            {
                IconRuntime.ApplyIcons();
                True(item.IconPath == ready && item.IconSprite == mounted);
                True(copy.IconPath == path && copy.IconSprite == vanilla && reused.IconSprite == vanilla);
                True(edited.IconPath == path && edited.IconSprite == vanilla);
                True(file.IconPath == "" && file.IconSprite != null && file.IconSprite != mounted);
                True(diskFallback.IconPath == "" && diskFallback.IconSprite != null);
                True(recipe.IconPath == path && recipe.IconSprite == vanilla && recipe.hasIcon);
                True(tech.IconPath == ready && tech.IconSprite == mounted);
                True(inherited.IconPath == "" && inherited.IconSprite == mounted && !inherited.hasIcon);
            }
        }
        finally
        {
            LDB.items.dataArray = items;
            LDB.recipes.dataArray = recipes;
            LDB.techs.dataArray = techs;
        }
    }

    private static void CheckResourcePaths(string root, Sprite vanilla, Sprite other)
    {
        const string path = "Icons/Tech/1134";
        var mod = DspCore.Bind("mod.fe", ModKind.Standard, root);
        mod.Resources.SetRootDirectory(".");
        mod.RegisterTab("FE.Tab", "分馏页面", path);
        var tab = DspCore.Tabs.GetAll().Single(t => t.Id == "FE.Tab");
        True(Icons.TryGet(tab.IconId, out var icon));
        True(Path.IsPathRooted(icon.AssetPath));
        UnityEngine.Resources.TestAssets[path] = vanilla;
        Equal(vanilla, IconRuntime.ResolveSprite(icon));

        mod.Resources.Icon("missing-tab", "Icons/Missing", tab.IconId);
        True(Icons.TryGet("missing-tab", out var missing));
        Equal(vanilla, IconRuntime.ResolveSprite(missing));

        var item = new ItemProto { ID = 8112 };
        new ItemProtoBuilder(mod.Guid, "vanilla", item).Icon(path);
        True(Icons.TryGet("mod.fe.icon.item.vanilla", out var itemIcon));
        Equal(vanilla, IconRuntime.ResolveSprite(itemIcon));

        mod.Resources.Icon("disk-only", "png/icon.png");
        True(Icons.TryGet("disk-only", out var disk));
        True(IconRuntime.ResolveSprite(disk) != null);
        UnityEngine.Resources.TestAssets["png/icon.png"] = other;
        mod.Resources.Icon("same-name", "png/icon.png");
        True(Icons.TryGet("same-name", out var both));
        Equal(other, IconRuntime.ResolveSprite(both));
    }

    private static void True(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Icon mount integrity test assertion failed.");
    }

    private static void False(bool condition) => True(!condition);

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }

    private static T Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            return ex;
        }

        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static void WriteInt(byte[] buffer, int offset, int value) =>
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, 4);
}
