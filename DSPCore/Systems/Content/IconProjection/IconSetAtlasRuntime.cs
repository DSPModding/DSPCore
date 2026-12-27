using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI.Youthcat;

namespace DSPCore;

internal static class IconSetAtlasRuntime
{
    private const int ItemCapacity = 12000;
    private const int VeinCapacity = 256;
    private const int RecipeCapacity = 12000;
    private const int TechCapacity = 12000;
    private const int SignalCapacity = 60000;
    private const int VeinSignalOffset = 12000;
    private const int RecipeSignalOffset = 20000;
    private const int TechSignalOffset = 40000;
    private const int DescFloatsPerIcon = 40;
    private const float IconMappingSize = 24f;

    private static volatile int gridCount = IconSetDxbcPatcher.VanillaGridCount;
    private static volatile int usedIconCount;

    public static int GridCount => gridCount;
    public static int AtlasCapacity => gridCount * gridCount;
    public static int UsedCount => usedIconCount;
    public static float InvGridCount => 1f / gridCount;

    public static float GetInvGridCount() => 1f / gridCount;

    private readonly struct TextureRectKey : IEquatable<TextureRectKey>
    {
        public readonly int TextureInstanceId;
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public TextureRectKey(Texture texture, Rect rect)
        {
            TextureInstanceId = texture.GetInstanceID();
            X = Mathf.RoundToInt(rect.x);
            Y = Mathf.RoundToInt(rect.y);
            Width = Mathf.RoundToInt(rect.width);
            Height = Mathf.RoundToInt(rect.height);
        }

        public bool Equals(TextureRectKey other)
        {
            return TextureInstanceId == other.TextureInstanceId
                && X == other.X
                && Y == other.Y
                && Width == other.Width
                && Height == other.Height;
        }

        public override bool Equals(object? obj) => obj is TextureRectKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = TextureInstanceId;
                hash = (hash * 397) ^ X;
                hash = (hash * 397) ^ Y;
                hash = (hash * 397) ^ Width;
                hash = (hash * 397) ^ Height;
                return hash;
            }
        }
    }

    public static void BuildIconSet(IconSet atlas)
    {
        if (atlas == null || atlas.loaded)
        {
            return;
        }

        var stopwatch = new HighStopwatch();
        stopwatch.Begin();

        var items = LDB.items?.dataArray ?? Array.Empty<ItemProto>();
        var veins = LDB.veins?.dataArray ?? Array.Empty<VeinProto>();
        var recipes = LDB.recipes?.dataArray ?? Array.Empty<RecipeProto>();
        var techs = LDB.techs?.dataArray ?? Array.Empty<TechProto>();
        var signals = LDB.signals?.dataArray ?? Array.Empty<SignalProto>();

        // Count only entries eligible for packing. Slot zero is reserved even on shader fallback.
        int uniqueNeeded = CountUniqueSprites(items, veins, recipes, techs, signals);
        int targetGrid = IconSetDxbcPatcher.SelectGridCount(uniqueNeeded);

        if (targetGrid > IconSetDxbcPatcher.VanillaGridCount)
        {
            if (!IconSetShaderPatcher.EnsurePatchedShaders(targetGrid))
            {
                int fallback = IconSetShaderPatcher.ActiveGrid;
                DspCore.Logger?.LogWarning($"DSPCore IconSet expansion to {targetGrid} failed. Keeping grid {fallback} for {uniqueNeeded} icons.");
                targetGrid = fallback;
            }
        }
        else
        {
            IconSetShaderPatcher.RestoreOriginalShaders();
        }

        int previousGrid = gridCount;
        gridCount = targetGrid;
        int capacity = targetGrid * targetGrid;
        int texSize = targetGrid * IconSetDxbcPatcher.IconPixelSize;
        float invGrid = 1f / targetGrid;

        atlas.texture = new Texture2D(texSize, texSize, TextureFormat.ARGB32, true);
        atlas.itemIconIndex = new uint[ItemCapacity];
        atlas.veinIconIndex = new uint[VeinCapacity];
        atlas.recipeIconIndex = new uint[RecipeCapacity];
        atlas.techIconIndex = new uint[TechCapacity];
        atlas.signalIconIndex = new uint[SignalCapacity];
        atlas.itemDescArr = new float[capacity * DescFloatsPerIcon];

        atlas.itemIconIndexBuffer = new ComputeBuffer(ItemCapacity, 4, ComputeBufferType.Default);
        atlas.veinIconIndexBuffer = new ComputeBuffer(VeinCapacity, 4, ComputeBufferType.Default);
        atlas.recipeIconIndexBuffer = new ComputeBuffer(RecipeCapacity, 4, ComputeBufferType.Default);
        atlas.techIconIndexBuffer = new ComputeBuffer(TechCapacity, 4, ComputeBufferType.Default);
        atlas.signalIconIndexBuffer = new ComputeBuffer(SignalCapacity, 4, ComputeBufferType.Default);
        atlas.itemIconDescBuffer = new ComputeBuffer(capacity * DescFloatsPerIcon, 4, ComputeBufferType.Default);
        atlas.spriteIndexMap = new Dictionary<Sprite, uint>();

        // Clear a few rows per call so even the largest grid stays below the large object heap threshold.
        const int rows = 4;
        var blank = new Color32[texSize * rows];
        for (int y = 0; y < texSize; y += rows) atlas.texture.SetPixels32(0, y, texSize, rows, blank);
        atlas.texture.Apply(false);

        var rectIndexMap = new Dictionary<TextureRectKey, uint>();
        var iconConfigs = new List<TextIconMapping.IconConfig>();
        uint nextIndex = 0;
        int overflowCount = 0;

        Texture2D? stagingTex = null;
        RenderTexture? stagingRt = null;

        try
        {
            uint AllocSprite(Sprite? keySprite, Sprite? copySprite)
            {
                if (keySprite == null)
                {
                    return 0U;
                }

                if (atlas.spriteIndexMap.TryGetValue(keySprite, out uint existing))
                {
                    return existing;
                }

                var effectiveCopy = copySprite != null ? copySprite : keySprite;
                var srcTex = effectiveCopy != null ? effectiveCopy.texture : null;
                TextureRectKey rectKey = default;
                bool hasRectKey = srcTex != null;
                if (hasRectKey && rectIndexMap.TryGetValue(rectKey = new TextureRectKey(srcTex!, effectiveCopy!.rect), out uint sharedIdx))
                {
                    atlas.spriteIndexMap[keySprite] = sharedIdx;
                    return sharedIdx;
                }

                if (nextIndex + 1 >= (uint)capacity)
                {
                    overflowCount++;
                    atlas.spriteIndexMap[keySprite] = 0U;
                    return 0U;
                }

                uint assigned = ++nextIndex;
                int col = (int)assigned % targetGrid;
                int row = (int)assigned / targetGrid;
                CopySpriteToAtlas(effectiveCopy!, atlas.texture, col * IconSetDxbcPatcher.IconPixelSize, row * IconSetDxbcPatcher.IconPixelSize, ref stagingTex, ref stagingRt);
                atlas.spriteIndexMap[keySprite] = assigned;
                if (hasRectKey)
                {
                    rectIndexMap[rectKey] = assigned;
                }
                return assigned;
            }

            void TryAddIconMapping(string protoName, string? iconTag, uint iconIdx)
            {
                if (string.IsNullOrEmpty(iconTag) || iconIdx == 0U)
                {
                    return;
                }

                int col = (int)iconIdx % targetGrid;
                int row = (int)iconIdx / targetGrid;
                iconConfigs.Add(new TextIconMapping.IconConfig(
                    protoName,
                    iconTag,
                    new Vector2(col * invGrid, row * invGrid),
                    new Vector2((col + 1) * invGrid, (row + 1) * invGrid),
                    new Vector2(IconMappingSize, IconMappingSize),
                    true));
            }

            // 1. Items (highest priority)
            for (int i = 0; i < items.Length; i++)
            {
                var proto = items[i];
                if (proto == null || (uint)proto.ID >= ItemCapacity) continue;
                var sprite = proto.iconSprite;
                uint idx = AllocSprite(sprite, sprite);
                if (sprite != null) TryAddIconMapping(proto.name, proto.IconTag, idx);
                atlas.itemIconIndex[proto.ID] = idx;
                atlas.signalIconIndex[proto.ID] = idx;
            }
            atlas.itemIconIndexBuffer.SetData(atlas.itemIconIndex);

            // 2. Veins
            for (int i = 0; i < veins.Length; i++)
            {
                var proto = veins[i];
                if (proto == null || (uint)proto.ID >= VeinCapacity) continue;
                var sprite = proto.iconSprite;
                var copySprite = proto.iconSprite80px != null ? proto.iconSprite80px : sprite;
                uint idx = AllocSprite(sprite, copySprite);
                if (sprite != null) TryAddIconMapping(proto.name, proto.IconTag, idx);
                atlas.veinIconIndex[proto.ID] = idx;
                int sigId = proto.ID + VeinSignalOffset;
                if ((uint)sigId < SignalCapacity) atlas.signalIconIndex[sigId] = idx;
            }
            atlas.veinIconIndexBuffer.SetData(atlas.veinIconIndex);

            // 3. Recipes
            for (int i = 0; i < recipes.Length; i++)
            {
                var proto = recipes[i];
                if (proto == null || (uint)proto.ID >= RecipeCapacity) continue;
                var sprite = proto.iconSprite;
                uint idx = AllocSprite(sprite, sprite);
                if (sprite != null) TryAddIconMapping(proto.name, proto.IconTag, idx);
                atlas.recipeIconIndex[proto.ID] = idx;
                int sigId = proto.ID + RecipeSignalOffset;
                if ((uint)sigId < SignalCapacity) atlas.signalIconIndex[sigId] = idx;
            }
            atlas.recipeIconIndexBuffer.SetData(atlas.recipeIconIndex);

            // 4. Signals (placed before techs when the active grid cannot fit all icons, preserving gameplay signals)
            if (uniqueNeeded >= capacity)
            {
                PackSignals(signals, atlas, AllocSprite, TryAddIconMapping);
                PackTechs(techs, atlas, AllocSprite, TryAddIconMapping);
            }
            else
            {
                PackTechs(techs, atlas, AllocSprite, TryAddIconMapping);
                PackSignals(signals, atlas, AllocSprite, TryAddIconMapping);
            }

            atlas.techIconIndexBuffer.SetData(atlas.techIconIndex);
            atlas.signalIconIndexBuffer.SetData(atlas.signalIconIndex);
        }
        finally
        {
            if (stagingRt != null) RenderTexture.ReleaseTemporary(stagingRt);
            if (stagingTex != null) UnityEngine.Object.Destroy(stagingTex);
        }

        atlas.texture.Apply(true);

        // Load vanilla item material descriptors into expanded itemDescArr.
        Array.Clear(atlas.itemDescArr, 0, atlas.itemDescArr.Length);
        var textAsset = Resources.Load<TextAsset>(IconSet.iconDescPath);
        if (textAsset != null)
        {
            using var ms = new MemoryStream(textAsset.bytes);
            using var br = new BinaryReader(ms);
            br.ReadInt32();
            int entryCount = br.ReadInt32();
            for (int i = 0; i < entryCount; i++)
            {
                br.ReadInt32();
                int itemId = br.ReadInt32();
                uint iconIdx = (itemId > 0 && itemId < ItemCapacity) ? atlas.itemIconIndex[itemId] : 0U;
                long baseOffset = (long)iconIdx * DescFloatsPerIcon;
                bool inBounds = iconIdx > 0U && baseOffset + DescFloatsPerIcon <= atlas.itemDescArr.Length;
                for (int j = 0; j < DescFloatsPerIcon; j++)
                {
                    float val = br.ReadSingle();
                    if (inBounds)
                    {
                        atlas.itemDescArr[baseOffset + j] = val;
                    }
                }
            }
        }

        atlas.itemIconDescBuffer.SetData(atlas.itemDescArr);
        atlas.loaded = true;
        usedIconCount = (int)nextIndex;

        var generalMapping = Configs.builtin?.generalIconMapping;
        if (generalMapping != null)
        {
            generalMapping.iconMappings = iconConfigs.ToArray();
            generalMapping.Refresh();
        }

        Shader.SetGlobalTexture("_Global_IconSet_Tex", atlas.texture);
        if (targetGrid > IconSetDxbcPatcher.VanillaGridCount)
        {
            IconSetShaderPatcher.ApplyToAllLoadedMaterials();
        }
        if (targetGrid > IconSetDxbcPatcher.VanillaGridCount || previousGrid != targetGrid)
        {
            RefreshActiveUiGridMaterials();
        }

        if (overflowCount > 0)
        {
            DspCore.Logger?.LogWarning($"DSPCore IconSet exceeded {capacity - 1} usable slots. {overflowCount} icons mapped to empty slot 0.");
        }

        DspCore.Logger?.LogInfo(
            $"DSPCore IconSet generated: {nextIndex}/{capacity} icons ({targetGrid}x{targetGrid}, {texSize}x{texSize}, 3D shaders patched={IconSetShaderPatcher.PatchedShaderCount}) in {stopwatch.duration:0.000}s.");
    }

    public static void OnIconSetDestroyed()
    {
        usedIconCount = 0;
    }

    public static void RefreshRuntimeBindings()
    {
        if (gridCount > IconSetDxbcPatcher.VanillaGridCount)
        {
            IconSetShaderPatcher.ApplyToAllLoadedMaterials();
            RefreshActiveUiGridMaterials();
        }
    }

    private static void PackTechs(
        TechProto[] techs,
        IconSet atlas,
        Func<Sprite?, Sprite?, uint> allocSprite,
        Action<string, string?, uint> addMapping)
    {
        for (int i = 0; i < techs.Length; i++)
        {
            var proto = techs[i];
            if (proto == null || (uint)proto.ID >= TechCapacity) continue;
            var sprite = proto.iconSprite;
            uint idx = allocSprite(sprite, sprite);
            if (sprite != null) addMapping(proto.name, proto.IconTag, idx);
            atlas.techIconIndex[proto.ID] = idx;
            int sigId = proto.ID + TechSignalOffset;
            if ((uint)sigId < SignalCapacity) atlas.signalIconIndex[sigId] = idx;
        }
    }

    private static void PackSignals(
        SignalProto[] signals,
        IconSet atlas,
        Func<Sprite?, Sprite?, uint> allocSprite,
        Action<string, string?, uint> addMapping)
    {
        for (int i = 0; i < signals.Length; i++)
        {
            var proto = signals[i];
            if (proto == null || (uint)proto.ID >= SignalCapacity) continue;
            var sprite = proto.iconSprite;
            uint idx = allocSprite(sprite, sprite);
            if (sprite != null) addMapping(proto.name, proto.IconTag, idx);
            atlas.signalIconIndex[proto.ID] = idx;
        }
    }

    private static int CountUniqueSprites(
        ItemProto[] items,
        VeinProto[] veins,
        RecipeProto[] recipes,
        TechProto[] techs,
        SignalProto[] signals)
    {
        var seenSprites = new HashSet<Sprite>();
        var seenRects = new HashSet<TextureRectKey>();
        int count = 0;

        void Visit(Sprite? keySprite, Sprite? copySprite)
        {
            if (keySprite == null || !seenSprites.Add(keySprite)) return;
            var effective = copySprite != null ? copySprite : keySprite;
            var tex = effective != null ? effective.texture : null;
            if (tex != null && !seenRects.Add(new TextureRectKey(tex, effective!.rect)))
            {
                return;
            }
            count++;
        }

        for (int i = 0; i < items.Length; i++) if (items[i] != null && (uint)items[i].ID < ItemCapacity) Visit(items[i].iconSprite, items[i].iconSprite);
        for (int i = 0; i < veins.Length; i++) if (veins[i] != null && (uint)veins[i].ID < VeinCapacity) Visit(veins[i].iconSprite, veins[i].iconSprite80px);
        for (int i = 0; i < recipes.Length; i++) if (recipes[i] != null && (uint)recipes[i].ID < RecipeCapacity) Visit(recipes[i].iconSprite, recipes[i].iconSprite);
        for (int i = 0; i < techs.Length; i++) if (techs[i] != null && (uint)techs[i].ID < TechCapacity) Visit(techs[i].iconSprite, techs[i].iconSprite);
        for (int i = 0; i < signals.Length; i++) if (signals[i] != null && (uint)signals[i].ID < SignalCapacity) Visit(signals[i].iconSprite, signals[i].iconSprite);
        return count;
    }

    private static void CopySpriteToAtlas(
        Sprite sprite,
        Texture2D atlas,
        int dstX,
        int dstY,
        ref Texture2D? stagingTex,
        ref RenderTexture? stagingRt)
    {
        var srcTex = sprite.texture;
        if (srcTex == null) return;

        var rect = sprite.rect;
        int rx = Mathf.RoundToInt(rect.x);
        int ry = Mathf.RoundToInt(rect.y);
        int rw = Mathf.RoundToInt(rect.width);
        int rh = Mathf.RoundToInt(rect.height);

        // Apply(true) uploads the CPU copy, so GPU-only sources must go through ReadPixels.
        if (srcTex.isReadable && srcTex.format == TextureFormat.ARGB32
            && rw == IconSetDxbcPatcher.IconPixelSize
            && rh == IconSetDxbcPatcher.IconPixelSize
            && rx >= 0 && ry >= 0
            && rx + rw <= srcTex.width
            && ry + rh <= srcTex.height)
        {
            Graphics.CopyTexture(srcTex, 0, 0, rx, ry, IconSetDxbcPatcher.IconPixelSize, IconSetDxbcPatcher.IconPixelSize,
                atlas, 0, 0, dstX, dstY);
            return;
        }

        // Fallback GPU resample/format-conversion path (handles BC7/DXT5/RGBA32 and non-80x80 sprites cleanly).
        if (stagingRt == null)
        {
            stagingRt = RenderTexture.GetTemporary(
                IconSetDxbcPatcher.IconPixelSize,
                IconSetDxbcPatcher.IconPixelSize,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
        }

        if (stagingTex == null)
        {
            stagingTex = new Texture2D(
                IconSetDxbcPatcher.IconPixelSize,
                IconSetDxbcPatcher.IconPixelSize,
                TextureFormat.ARGB32,
                false,
                false);
        }

        var prevActive = RenderTexture.active;
        try
        {
            RenderTexture.active = stagingRt;
            GL.Clear(false, true, Color.clear);

            if (srcTex.width > 0 && srcTex.height > 0 && rw > 0 && rh > 0)
            {
                var scale = new Vector2((float)rw / srcTex.width, (float)rh / srcTex.height);
                var offset = new Vector2((float)rx / srcTex.width, (float)ry / srcTex.height);
                Graphics.Blit(srcTex, stagingRt, scale, offset);
            }
            else
            {
                Graphics.Blit(srcTex, stagingRt);
            }

            stagingTex.ReadPixels(new Rect(0f, 0f, IconSetDxbcPatcher.IconPixelSize, IconSetDxbcPatcher.IconPixelSize), 0, 0, false);
            stagingTex.Apply(false, false);
            Graphics.CopyTexture(stagingTex, 0, 0, 0, 0, IconSetDxbcPatcher.IconPixelSize, IconSetDxbcPatcher.IconPixelSize,
                atlas, 0, 0, dstX, dstY);
        }
        finally
        {
            RenderTexture.active = prevActive;
        }
    }

    private static readonly System.Reflection.FieldInfo? StorageGridBgMatField =
        HarmonyLib.AccessTools.Field(typeof(UIStorageGrid), "bgImageMat");
    private static readonly System.Reflection.FieldInfo? StorageGridIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UIStorageGrid), "iconImageMat");
    private static readonly System.Reflection.FieldInfo? ItemPickerIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UIItemPicker), "iconMat");
    private static readonly System.Reflection.FieldInfo? LootFilterIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UILootFilter), "iconMat");
    private static readonly System.Reflection.FieldInfo? RecipePickerIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UIRecipePicker), "iconMat");
    private static readonly System.Reflection.FieldInfo? SignalPickerIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UISignalPicker), "iconMat");
    private static readonly System.Reflection.FieldInfo? SignalTagPickerIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UISignalTagPicker), "iconMat");
    private static readonly System.Reflection.FieldInfo? ReplicatorRecipeIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UIReplicatorWindow), "recipeIconMat");
    private static readonly System.Reflection.FieldInfo? ReplicatorRecipeBgMatField =
        HarmonyLib.AccessTools.Field(typeof(UIReplicatorWindow), "recipeBgMat");
    private static readonly System.Reflection.FieldInfo? ReplicatorQueueIconMatField =
        HarmonyLib.AccessTools.Field(typeof(UIReplicatorWindow), "queueIconMat");
    private static readonly System.Reflection.FieldInfo? ReplicatorQueueBgMatField =
        HarmonyLib.AccessTools.Field(typeof(UIReplicatorWindow), "queueBgMat");

    private static void RefreshActiveUiGridMaterials()
    {
        float inv = InvGridCount;
        var grids = Resources.FindObjectsOfTypeAll<UIStorageGrid>();
        for (int i = 0; i < grids.Length; i++)
        {
            var g = grids[i];
            if (g == null) continue;
            UpdateGridVector(StorageGridBgMatField?.GetValue(g) as Material, inv);
            UpdateGridVector(StorageGridIconMatField?.GetValue(g) as Material, inv);
        }

        var lootFilters = Resources.FindObjectsOfTypeAll<UILootFilter>();
        for (int i = 0; i < lootFilters.Length; i++)
        {
            var lf = lootFilters[i];
            if (lf == null) continue;
            UpdateGridVector(LootFilterIconMatField?.GetValue(lf) as Material, inv);
        }

        var uiGame = UIRoot.instance?.uiGame;
        if (uiGame == null) return;
        UpdateFieldGridVector(uiGame.itemPicker, ItemPickerIconMatField, inv);
        UpdateFieldGridVector(uiGame.recipePicker, RecipePickerIconMatField, inv);
        UpdateFieldGridVector(uiGame.signalPicker, SignalPickerIconMatField, inv);
        UpdateFieldGridVector(uiGame.signalTagPicker, SignalTagPickerIconMatField, inv);
        UpdateFieldGridVector(uiGame.replicator, ReplicatorRecipeIconMatField, inv);
        UpdateFieldGridVector(uiGame.replicator, ReplicatorRecipeBgMatField, inv);
        UpdateFieldGridVector(uiGame.replicator, ReplicatorQueueIconMatField, inv);
        UpdateFieldGridVector(uiGame.replicator, ReplicatorQueueBgMatField, inv);
    }

    private static void UpdateFieldGridVector(object? target, System.Reflection.FieldInfo? field, float inv)
    {
        if (target == null || field == null) return;
        UpdateGridVector(field.GetValue(target) as Material, inv);
    }

    private static void UpdateGridVector(Material? mat, float inv)
    {
        if (mat == null || !mat.HasProperty("_Grid")) return;
        var vec = mat.GetVector("_Grid");
        if (vec.x > 0f && vec.y > 0f)
        {
            vec.z = inv;
            vec.w = inv;
            mat.SetVector("_Grid", vec);
        }
    }
}
