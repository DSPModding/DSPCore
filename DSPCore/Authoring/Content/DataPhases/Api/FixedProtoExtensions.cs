using System;
using UnityEngine;

namespace DSPCore;

/// <summary>以既有存档的固定编号声明内容。Declares content with fixed IDs used by existing saves.</summary>
public static class FixedProtoExtensions
{
    private static void ValidateId(int id)
    {
        if (id <= 0 || id > StableProtoIdRuntime.MaxVanillaProtoId) throw new ArgumentOutOfRangeException(nameof(id));
    }

    /// <summary>用现有翻译键登记物品与货物配色。Registers an item with existing localization keys and cargo colors.</summary>
    public static ItemProto AddItem(this ProtoPhaseContext data, int id, string name, string description,
        string iconPath, int gridIndex, int stackSize, EItemType type, Color face, Color side)
    {
        ValidateId(id);
        var item = data.RegisterItem(new ItemProto
        {
            ID = id, Name = name, Description = description, Type = type, IconPath = iconPath,
            StackSize = stackSize, GridIndex = gridIndex, DescFields = new[] { 1 }
        });
        return item.SetCargoColors(face, side);
    }

    /// <summary>为建筑物品登记独立模型并绑定预制体。Registers a separate model and binds a prefab to a building item.</summary>
    public static ModelProto AddBuildingModel(this ProtoPhaseContext data, ItemProto item, int id,
        string prefabPath, int[] descFields, int buildIndex = 0)
    {
        if (id <= 0 || id >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(id));
        var model = new ModelProto { ID = id, Name = id.ToString(), PrefabPath = prefabPath };
        data.Register(typeof(ModelProto), model, ProtoKind.Model);
        return BindBuilding(item, model, descFields, buildIndex);
    }

    internal static ModelProto BindBuilding(ItemProto item, ModelProto model, int[] descFields, int buildIndex)
    {
        if (item.Type == EItemType.Unknown) item.Type = EItemType.Production;
        item.ModelIndex = model.ID;
        item.ModelCount = 1;
        item.BuildIndex = buildIndex;
        item.BuildMode = 1;
        item.IsEntity = item.CanBuild = true;
        item.DescFields = descFields;
        item.Upgrades ??= Array.Empty<int>();
        return model;
    }

    /// <summary>用物品编号和数量登记配方。Registers a recipe using item IDs and counts.</summary>
    public static RecipeProto AddRecipe(this ProtoPhaseContext data, int id, ERecipeType type, int ticks,
        int[] inputs, int[] counts, int[] outputs, int[] amounts, string description, int gridIndex, string name,
        string iconPath = "")
    {
        ValidateId(id);
        if (inputs.Length != counts.Length || outputs.Length != amounts.Length || outputs.Length == 0 || ticks <= 0)
            throw new ArgumentException($"Invalid ingredients, results or duration for recipe {id}.");
        return data.RegisterRecipe(new RecipeProto
        {
            ID = id, Type = type, TimeSpend = ticks, Items = inputs, ItemCounts = counts, Results = outputs,
            ResultCounts = amounts, Description = description, GridIndex = gridIndex, Name = name,
            IconPath = iconPath, Handcraft = true
        });
    }

    /// <summary>用固定编号和既有翻译键登记科技。Registers a technology with a fixed ID and existing localization keys.</summary>
    public static TechProto AddTech(this ProtoPhaseContext data, int id, string name, string description,
        string conclusion, string iconPath, int[] prerequisites, int[] items, int[] points, long hashes,
        int[] recipes, Vector2 position)
    {
        ValidateId(id);
        if (items.Length != points.Length) throw new ArgumentException($"Mismatched research costs for tech {id}.");
        var tech = data.RegisterTech(new TechProto
        {
            ID = id, Name = name, Desc = description, Conclusion = conclusion, IconPath = iconPath,
            Published = true, IsLabTech = Array.Exists(items, item => Matrices.TryGetIndex(item, out _) ||
                (LabComponent.matrixIds != null && Array.IndexOf(LabComponent.matrixIds, item) >= 0)),
            PreTechs = prerequisites, Items = items, ItemPoints = points, HashNeeded = hashes,
            UnlockRecipes = recipes, Position = position, PreTechsImplicit = [], PreItem = [],
            UnlockFunctions = [], UnlockValues = [], AddItems = [], AddItemCounts = [],
            PropertyOverrideItems = [], PropertyItemCounts = [], PropertyOverrideItemArray = []
        });
        MatrixRuntime.TrackLabTech(tech);
        return tech;
    }
}
