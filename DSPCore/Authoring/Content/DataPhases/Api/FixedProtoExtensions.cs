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
        if (data == null) throw new ArgumentNullException(nameof(data));
        ValidateId(id);
        if (stackSize <= 0) throw new ArgumentOutOfRangeException(nameof(stackSize), "Stack size must be positive.");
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
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (id <= 0 || id >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(id));
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        if (descFields == null) throw new ArgumentNullException(nameof(descFields));
        var model = new ModelProto { ID = id, Name = id.ToString(), PrefabPath = prefabPath };
        data.Register(typeof(ModelProto), model, ProtoKind.Model);
        return BindBuilding(item, model, descFields, buildIndex);
    }

    internal static ModelProto BindBuilding(ItemProto item, ModelProto model, int[] descFields, int buildIndex)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (descFields == null) throw new ArgumentNullException(nameof(descFields));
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
        if (data == null) throw new ArgumentNullException(nameof(data));
        ValidateId(id);
        if (inputs == null) throw new ArgumentNullException(nameof(inputs));
        if (counts == null) throw new ArgumentNullException(nameof(counts));
        if (outputs == null) throw new ArgumentNullException(nameof(outputs));
        if (amounts == null) throw new ArgumentNullException(nameof(amounts));
        if (inputs.Length == 0 || inputs.Length != counts.Length || outputs.Length == 0 || outputs.Length != amounts.Length || ticks <= 0)
            throw new ArgumentException($"Invalid ingredients, results or duration for recipe {id}.");
        for (var i = 0; i < inputs.Length; i++)
        {
            if (inputs[i] <= 0) throw new ArgumentOutOfRangeException(nameof(inputs), "Recipe ingredient IDs must be positive.");
            if (counts[i] <= 0) throw new ArgumentOutOfRangeException(nameof(counts), "Recipe ingredient counts must be positive.");
        }
        for (var i = 0; i < outputs.Length; i++)
        {
            if (outputs[i] <= 0) throw new ArgumentOutOfRangeException(nameof(outputs), "Recipe result IDs must be positive.");
            if (amounts[i] <= 0) throw new ArgumentOutOfRangeException(nameof(amounts), "Recipe result counts must be positive.");
        }
        return data.RegisterRecipe(new RecipeProto
        {
            ID = id, Type = type, TimeSpend = ticks, Items = (int[])inputs.Clone(), ItemCounts = (int[])counts.Clone(),
            Results = (int[])outputs.Clone(), ResultCounts = (int[])amounts.Clone(), Description = description,
            GridIndex = gridIndex, Name = name, IconPath = iconPath, Handcraft = true
        });
    }

    /// <summary>用固定编号和既有翻译键登记科技。Registers a technology with a fixed ID and existing localization keys.</summary>
    public static TechProto AddTech(this ProtoPhaseContext data, int id, string name, string description,
        string conclusion, string iconPath, int[] prerequisites, int[] items, int[] points, long hashes,
        int[] recipes, Vector2 position)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        ValidateId(id);
        if (prerequisites == null) throw new ArgumentNullException(nameof(prerequisites));
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (points == null) throw new ArgumentNullException(nameof(points));
        if (recipes == null) throw new ArgumentNullException(nameof(recipes));
        if (items.Length == 0) throw new ArgumentException("Tech research costs cannot be empty.", nameof(items));
        if (items.Length != points.Length) throw new ArgumentException($"Mismatched research costs for tech {id}.");
        if (hashes < 0) throw new ArgumentOutOfRangeException(nameof(hashes), "Hash cost cannot be negative.");
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i] <= 0) throw new ArgumentOutOfRangeException(nameof(items), "Research item IDs must be positive.");
            if (points[i] <= 0) throw new ArgumentOutOfRangeException(nameof(points), "Research points must be positive.");
        }
        for (var i = 0; i < prerequisites.Length; i++)
            if (prerequisites[i] <= 0) throw new ArgumentOutOfRangeException(nameof(prerequisites), "Prerequisite tech IDs must be positive.");
        for (var i = 0; i < recipes.Length; i++)
            if (recipes[i] <= 0) throw new ArgumentOutOfRangeException(nameof(recipes), "Unlocked recipe IDs must be positive.");
        var techItems = (int[])items.Clone();
        var tech = data.RegisterTech(new TechProto
        {
            ID = id, Name = name, Desc = description, Conclusion = conclusion, IconPath = iconPath,
            Published = true, IsLabTech = Array.Exists(techItems, item => Matrices.TryGetIndex(item, out _) ||
                (LabComponent.matrixIds != null && Array.IndexOf(LabComponent.matrixIds, item) >= 0)),
            PreTechs = (int[])prerequisites.Clone(), Items = techItems, ItemPoints = (int[])points.Clone(), HashNeeded = hashes,
            UnlockRecipes = (int[])recipes.Clone(), Position = position, PreTechsImplicit = [], PreItem = [],
            UnlockFunctions = [], UnlockValues = [], AddItems = [], AddItemCounts = [],
            PropertyOverrideItems = [], PropertyItemCounts = [], PropertyOverrideItemArray = []
        });
        MatrixRuntime.TrackLabTech(tech);
        return tech;
    }
}
