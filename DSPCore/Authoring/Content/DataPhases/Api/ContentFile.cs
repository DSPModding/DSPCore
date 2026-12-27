using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEngine;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>读取 JSON 文本，在 CreateProtos 创建内容，在 ModifyProtos 调整已有布局。Reads JSON text, creates content in CreateProtos and edits existing layouts in ModifyProtos.</summary>
    public static void ImportContent(this ModContext mod, string json)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (json == null) throw new ArgumentNullException(nameof(json));
        ContentFile.Read(json).Register(mod);
    }

    /// <summary>从指定来源读取并登记 JSON 内容。Imports JSON content from the specified source.</summary>
    public static void ImportContent(this ModContext mod, ResourceSource source, string path)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (source == null) throw new ArgumentNullException(nameof(source));
        using var stream = source.OpenRead(path) ?? throw new FileNotFoundException(path);
        mod.ImportContent(ContentFile.ReadText(stream));
    }

    /// <summary>从模组资源根读取并登记 JSON 内容文件。Reads and registers a JSON content file relative to the mod resource root.</summary>
    public static void ImportContentFile(this ModContext mod, string path)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A content file path is required.", nameof(path));
        using var stream = File.OpenRead(mod.Resources.ResolvePath(path));
        mod.ImportContent(ContentFile.ReadText(stream));
    }

    /// <summary>按清单资源名导入嵌入的 JSON 内容，默认使用插件程序集。Imports embedded JSON by manifest resource name from the plugin assembly unless another is supplied.</summary>
    public static void ImportEmbeddedContent(this ModContext mod, string resourceName, Assembly? assembly = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(resourceName)) throw new ArgumentException("A manifest resource name is required.", nameof(resourceName));
        using var stream = (assembly ?? mod.ResourceAssembly).GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded content '{resourceName}' was not found.", resourceName);
        mod.ImportContent(ContentFile.ReadText(stream));
    }
}

[DataContract]
internal sealed class ContentFile
{
    private const int MaxCharacters = 16 * 1024 * 1024;
    [DataMember] private int schemaVersion = 0;
    [DataMember] private string? format = null;
    [DataMember] private Tab[]? tabs = null;
    [DataMember] private Row[]? items = null;
    [DataMember] private Row[]? recipes = null;
    [DataMember] private Row[]? techs = null;
    private bool created;
    private Dictionary<int, Tab> pages = null!;
    private Dictionary<int, string> products = null!, formulas = null!, technologies = null!;

    [DataContract]
    private sealed class Tab
    {
        [DataMember] public int slot = 0;
        [DataMember] public string id = null!;
        [DataMember] public string? title = null, iconPath = null;
        public TabSlot resolved;
    }

    [DataContract]
    private sealed class Row
    {
        [DataMember] public int id = 0;
        [DataMember] public string? key = null, target = null, name = null, iconPath = null, iconTag = null, prefabPath = null;
        [DataMember] public int? gridIndex = null, buildIndex = null, page = null, timeSpend = null;
        [DataMember] public int? type = null;
        [DataMember] public int stackSize = 0;
        [DataMember] public double? seconds = null;
        [DataMember] public string? recipeType = null;
        [DataMember] public string[]? assemblerRecipeTypes = null;
        [DataMember] public bool? handcraft = null, productive = null;
        public RecipeType category;
        public RecipeType[]? supported;
        [DataMember] public bool? isHidden = null;
        [DataMember] public float? x = null, y = null;
        [DataMember] public long? hashNeeded = null;
        [DataMember] public int[]? items = null, itemCounts = null, results = null, resultCounts = null, itemPoints = null;
        [DataMember] public int[]? preTechs = null, preTechsImplicit = null, unlockRecipes = null;
        public bool HiddenItem => gridIndex == 0 && prefabPath == null;
        public Proto? declared;
        public ModelProto? model;
        public ItemAmount[] inputs = null!, outputs = null!;
        public ResearchCost cost = null!;
    }

    internal static string ReadText(Stream stream)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        var text = new StringBuilder();
        var buffer = new char[4096];
        int count;
        while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (text.Length + count > MaxCharacters) throw new InvalidDataException("Content exceeds 16 Mi characters.");
            text.Append(buffer, 0, count);
        }
        return text.ToString();
    }

    private static readonly HashSet<string> RootFields = Fields(typeof(ContentFile));
    private static readonly HashSet<string> TabFields = Fields(typeof(Tab));
    private static readonly HashSet<string> RowFields = Fields(typeof(Row));

    private static HashSet<string> Fields(Type type) => new(type
        .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
        .Where(field => field.IsDefined(typeof(DataMemberAttribute), false))
        .Select(field => field.Name), StringComparer.Ordinal);

    // DataContractJsonSerializer silently ignores misspelled optional members.
    private static void ValidateFields(byte[] bytes)
    {
        using var reader = JsonReaderWriterFactory.CreateJsonReader(bytes, new System.Xml.XmlDictionaryReaderQuotas
        {
            MaxDepth = 8, MaxStringContentLength = MaxCharacters, MaxNameTableCharCount = 65536
        });
        var section = "";
        while (reader.Read())
        {
            if (reader.NodeType != System.Xml.XmlNodeType.Element || reader.Depth is not (1 or 3)) continue;
            var name = reader.GetAttribute("item") ?? reader.LocalName;
            if (reader.Depth == 1)
            {
                if (!RootFields.Contains(name)) throw new InvalidDataException($"Unknown content field '{name}'.");
                section = name;
            }
            else if (!(section == "tabs" ? TabFields : RowFields).Contains(name))
                throw new InvalidDataException($"Unknown content field '{section}.{name}'.");
        }
    }

    internal static ContentFile Read(string json)
    {
        if (json.Length > MaxCharacters) throw new InvalidDataException("Content exceeds 16 Mi characters.");
        try
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            ValidateFields(bytes);
            using var stream = new MemoryStream(bytes);
            var reader = new DataContractJsonSerializer(typeof(ContentFile), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 1000000 });
            if (reader.ReadObject(stream) is not ContentFile file || file.schemaVersion != 1 || file.format != "dspcore-content")
                throw new InvalidDataException("Expected dspcore-content schemaVersion 1.");
            file.Validate();
            return file;
        }
        catch (Exception e) when (e is SerializationException or System.Xml.XmlException or ArgumentException or OverflowException or FormatException)
        {
            throw new InvalidDataException("Invalid DSPCore content: " + e.Message, e);
        }
    }

    private void Validate()
    {
        pages = new();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tab in tabs ?? Array.Empty<Tab>())
        {
            if (tab == null || tab.slot < 3 || tab.slot > int.MaxValue / 1000 || !ValidReference(tab.id) || !names.Add(tab.id) || pages.ContainsKey(tab.slot) ||
                (tab.title != null && (tab.id.Contains(":") || string.IsNullOrWhiteSpace(tab.title))))
                throw new InvalidDataException($"Invalid or duplicate tabs entry (slot={tab?.slot}, id={tab?.id}, title={tab?.title}).");
            pages.Add(tab.slot, tab);
        }
        products = Index(items ??= Array.Empty<Row>(), ProtoKind.Item);
        formulas = Index(recipes ??= Array.Empty<Row>(), ProtoKind.Recipe);
        technologies = Index(techs ??= Array.Empty<Row>(), ProtoKind.Tech);
        foreach (var row in items)
        {
            if (row.buildIndex is < 0 or > 1599) throw Invalid(row, "buildIndex (0–1599)");
            if (row.key == null) continue;
            if (row.prefabPath != null) row.type ??= (int)EItemType.Production;
            if (row.gridIndex == null) throw Invalid(row, "gridIndex");
            if (row.type is not (> 0 and <= byte.MaxValue)) throw Invalid(row, "type (EItemType)");
            if (row.prefabPath != null && string.IsNullOrWhiteSpace(row.prefabPath)) throw Invalid(row, "prefabPath");
            if (row.assemblerRecipeTypes != null && (row.prefabPath == null || row.assemblerRecipeTypes.Length == 0 ||
                row.assemblerRecipeTypes.Any(key => !ValidReference(key)))) throw Invalid(row, "assemblerRecipeTypes");
            try
            {
                ProtoPhaseContext.ValidateItem((EItemType)row.type!.Value, row.stackSize, row.iconPath, row.iconTag, row.gridIndex.Value, row.HiddenItem);
            }
            catch (ArgumentException ex) { throw Invalid(row, ex.ParamName == "tag" ? "iconTag" : ex.ParamName, ex); }
        }
        foreach (var row in recipes)
        {
            if (row.key == null) continue;
            if (row.recipeType == null ? !DspCore.GameEnums.TryResolveCategory(row.type ?? 0, out _) : row.type.HasValue || !ValidReference(row.recipeType))
                throw Invalid(row, "type / recipeType");
            if (row.seconds.HasValue == row.timeSpend.HasValue || row.timeSpend is <= 0 or > RecipeProtoBuilder.MaxTimeSpend)
                throw Invalid(row, "seconds / timeSpend");
            try { if (row.seconds.HasValue) RecipeProtoBuilder.ToTicks(row.seconds.Value); }
            catch (ArgumentException ex) { throw Invalid(row, "seconds", ex); }
            try { if (row.iconTag != null) TextIconTag.Require(row.iconTag); }
            catch (ArgumentException ex) { throw Invalid(row, "iconTag", ex); }
            row.inputs = Amounts(row, row.items, row.itemCounts, "items / itemCounts");
            row.outputs = Amounts(row, row.results, row.resultCounts, "results / resultCounts");
            if (row.type == (int)ERecipeType.Fractionate && (row.inputs.Length != 1 || row.outputs.Length != 1))
                throw Invalid(row, "items / results (Fractionate requires one of each)");
        }
        foreach (var row in techs)
        {
            if (row.page is < 0 or > 1) throw Invalid(row, "page (0 or 1)");
            if (row.x.HasValue != row.y.HasValue || !(Math.Abs(row.x ?? 0) <= float.MaxValue) ||
                !(Math.Abs(row.y ?? 0) <= float.MaxValue)) throw Invalid(row, "x / y");
            if (row.hashNeeded is <= 0) throw Invalid(row, "hashNeeded");
            CheckReferences(row, row.preTechs, "preTechs", row.id);
            CheckReferences(row, row.preTechsImplicit, "preTechsImplicit", row.id);
            CheckReferences(row, row.unlockRecipes, "unlockRecipes");
            if (row.key == null) continue;
            try { row.cost = ResearchCost.Hash(row.hashNeeded ?? throw Invalid(row, "hashNeeded"), Amounts(row, row.items, row.itemPoints, "items / itemPoints")); }
            catch (ArgumentException ex) { throw Invalid(row, "hashNeeded / itemPoints", ex); }
        }
    }

    private static void CheckReferences(Row row, int[]? refs, string field, int self = 0)
    {
        if (refs != null && (refs.Any(i => i <= 0 || i >= 12000 || i == self) ||
            refs.Distinct().Count() != refs.Length)) throw Invalid(row, field);
    }

    private static bool ValidKey(string? value) => !string.IsNullOrWhiteSpace(value) && value!.Trim() == value;
    private static bool ValidReference(string? value) => ValidKey(value) && (!value!.Contains(":") ||
        (ProtoStableId.TryParseQualified(value, out var owner, out var key) && value == owner + ":" + key));
    private static InvalidDataException Invalid(Row row, string? field, Exception? cause = null) =>
        new($"Invalid content declaration {row.id} ({row.key ?? row.target}), field {field}. {cause?.Message}", cause);

    private Dictionary<int, string> Index(Row[] rows, ProtoKind kind)
    {
        var ids = new HashSet<int>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var refs = new Dictionary<int, string>();
        foreach (var row in rows)
        {
            if (row == null || row.id is <= 0 or >= 12000 || !ids.Add(row.id)) throw new InvalidDataException($"Invalid or duplicate {kind} id {row?.id}.");
            if (row.key != null && (row.target != null || row.key.Contains(":"))) throw Invalid(row, "key / target");
            if ((row.key ?? row.target) is string key)
            {
                if (!ValidReference(key) || !keys.Add(key)) throw Invalid(row, "key / target");
                refs.Add(row.id, key);
            }
            if (row.gridIndex is int grid && grid != 0 && (grid < 1101 || grid / 100 % 10 == 0 || grid % 100 == 0 ||
                (grid / 1000 > 2 && !pages.ContainsKey(grid / 1000)))) throw Invalid(row, "gridIndex");
        }
        return refs;
    }

    private ItemAmount[] Amounts(Row row, int[]? ids, int[]? counts, string fields)
    {
        if (ids == null || counts == null || ids.Length == 0 || ids.Length != counts.Length) throw Invalid(row, fields);
        var amounts = new ItemAmount[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            try { amounts[i] = products.TryGetValue(ids[i], out var key) ? new ItemAmount(key, counts[i]) : new ItemAmount(ids[i], counts[i]); }
            catch (ArgumentException ex) { throw Invalid(row, $"{fields} at index {i}", ex); }
        }
        return amounts;
    }

    private int Grid(int value) => value < 3000 ? value : TabSlot.GridIndex(pages[value / 1000].resolved, value / 100 % 10, value % 100);

    internal void Register(ModContext mod)
    {
        ProtoRegistrationRuntime.CheckRegistrationPhase(CoreDataPhase.Data, callback: true, owner: mod.Guid);
        foreach (var tab in pages.Values)
            if (tab.title != null) tab.resolved = mod.RegisterTab(tab.id, tab.title, tab.iconPath ?? "");
        var order = mod.CreateProtos(data => Create(mod, data));
        foreach (var tab in pages.Values)
            if (ProtoStableId.TryParseQualified(tab.id, out var owner, out _) && owner != mod.Guid && !TabSlot.TryGet(tab.id, out _))
                order.After(owner);
        mod.ModifyProtos(Update);
    }

    private void Create(ModContext mod, ProtoPhaseContext data)
    {
        created = false;
        foreach (var tab in pages.Values)
        {
            if (tab.title != null) continue;
            bool found = tab.id.Contains(":") ? TabSlot.TryGet(tab.id, out tab.resolved)
                : DspCore.Tabs.TryGetSlot(mod.Guid, tab.id, out tab.resolved);
            if (!found) throw new InvalidDataException($"Unknown tabs.id '{tab.id}' for slot {tab.slot}.");
        }
        foreach (var row in recipes!)
            if (row.key != null) row.category = row.recipeType == null
                ? (RecipeType)(ERecipeType)row.type!.Value : mod.GetRecipeType(row.recipeType);
        foreach (var row in items!)
            if (row.key != null && row.assemblerRecipeTypes != null)
                row.supported = row.assemblerRecipeTypes.Select(key =>
                    Enum.TryParse<ERecipeType>(key, out var native) && native.ToString() == key && Enum.IsDefined(typeof(ERecipeType), native)
                        ? (RecipeType)native : mod.GetRecipeType(key)).ToArray();
        foreach (var row in items!)
        {
            if (row.key == null) continue;
            var type = (EItemType)row.type!.Value;
            ItemProtoBuilder item;
            if (row.HiddenItem)
            {
                item = data.CreateHiddenItem(row.key, type, row.stackSize);
                if (!string.IsNullOrEmpty(row.iconPath)) item.Icon(row.iconPath!);
                if (!string.IsNullOrEmpty(row.iconTag)) item.IconTag(row.iconTag!);
            }
            else
            {
                int grid = Grid(row.gridIndex!.Value);
                item = row.prefabPath == null
                    ? data.CreateItem(row.key, type, row.stackSize, row.iconPath!, row.iconTag!, grid)
                    : data.CreateBuilding(row.key, row.prefabPath, row.stackSize, row.iconPath!, row.iconTag!, grid).Type(type);
            }
            row.declared = item.Proto;
            if (row.prefabPath != null) item.ConfigureModel(model => row.model = model);
            if (row.supported != null) item.AssemblerRecipeType(row.supported[0], row.supported.Skip(1).ToArray());
            if (row.name != null) item.Name(row.name);
            if (row.buildIndex is int index) item.Proto.BuildIndex = index;
        }
        foreach (var row in recipes!)
        {
            if (row.key == null) continue;
            var recipe = data.CreateRecipe(row.key, row.category, row.seconds ?? row.timeSpend!.Value / 60d, row.inputs, row.outputs);
            row.declared = recipe.Proto;
            if (row.name != null) recipe.Name(row.name);
            if (row.handcraft is bool handcraft) recipe.Handcraft(handcraft);
            if (row.productive is bool productive) recipe.Productive(productive);
            if (row.iconTag != null) recipe.Proto.SetIconTag(row.iconTag);
            if (row.gridIndex is int grid) { recipe.ExplicitGrid = true; recipe.Proto.GridIndex = Grid(grid); }
            if (!string.IsNullOrWhiteSpace(row.iconPath)) recipe.Icon(row.iconPath!);
        }
        foreach (var row in techs!)
        {
            if (row.key == null) continue;
            var tech = data.CreateTech(row.key, row.cost);
            row.declared = tech.Proto;
            if (row.name != null) tech.Name(row.name);
            if (!string.IsNullOrWhiteSpace(row.iconPath)) tech.Icon(row.iconPath!);
            SetLayout(row, tech.Proto);
            foreach (int id in row.preTechs ?? Array.Empty<int>())
                if (technologies.TryGetValue(id, out var key)) tech.PreTech(key); else tech.PreTech(id);
            foreach (int id in row.preTechsImplicit ?? Array.Empty<int>())
                if (technologies.TryGetValue(id, out var key)) tech.PreTechImplicit(key); else tech.PreTechImplicit(id);
            foreach (int id in row.unlockRecipes ?? Array.Empty<int>())
                if (formulas.TryGetValue(id, out var key)) tech.UnlockRecipe(key); else tech.UnlockRecipe(id);
        }
        created = true;
    }

    private static void SetLayout(Row row, TechProto tech)
    {
        if (row.x.HasValue) tech.Position = new Vector2(row.x.Value, row.y!.Value);
        if (row.page is int page) tech.SetPage((TechPage)page);
        if (row.isHidden is bool hidden) tech.SetHidden(hidden);
    }

    private void Update(ProtoPhaseContext data)
    {
        if (!created) return;
        int Resolve(int id, ProtoKind kind, Dictionary<int, string> refs)
        {
            if (refs.TryGetValue(id, out var key) && !data.TryGetId(kind, key, out id))
                throw new InvalidDataException($"Unknown {kind} {key}.");
            if (kind == ProtoKind.Recipe) data.GetRecipe(id);
            if (kind == ProtoKind.Tech) data.GetTech(id);
            return id;
        }
        // A rejected declaration can leave its old numeric ID occupied by a different proto.
        foreach (var row in items!)
        {
            if (row.declared is { } item && !ReferenceEquals(item, LDB.items.Select(item.ID))) return;
            if (row.model is { } model && !ReferenceEquals(model, LDB.models.Select(model.ID))) return;
        }
        foreach (var row in recipes!)
            if (row.declared is { } recipe && !ReferenceEquals(recipe, LDB.recipes.Select(recipe.ID))) return;
        foreach (var row in techs!)
            if (row.declared is { } tech && !ReferenceEquals(tech, LDB.techs.Select(tech.ID))) return;
        var changes = new List<Action>();
        foreach (var row in items!)
        {
            if (row.key != null) continue;
            var item = data.GetItem(Resolve(row.id, ProtoKind.Item, products));
            var cell = row.gridIndex is int grid ? Grid(grid) : (int?)null;
            changes.Add(() => {
                if (cell.HasValue) item.GridIndex = cell.Value;
                if (row.buildIndex is int index) item.BuildIndex = index;
            });
        }
        foreach (var row in recipes!)
        {
            if (row.key != null || row.gridIndex == null) continue;
            var recipe = data.GetRecipe(Resolve(row.id, ProtoKind.Recipe, formulas));
            var cell = Grid(row.gridIndex.Value);
            changes.Add(() => recipe.GridIndex = cell);
        }
        foreach (var row in techs!)
        {
            if (row.key != null) continue;
            var tech = data.GetTech(Resolve(row.id, ProtoKind.Tech, technologies));
            if (row.hashNeeded is long hashes && tech.ItemPoints != null && tech.ItemPoints.Any(points => points > 0 && hashes > long.MaxValue / points))
                throw Invalid(row, "hashNeeded / itemPoints");
            var pre = row.preTechs?.Select(id => Resolve(id, ProtoKind.Tech, technologies)).ToArray();
            var implicitPre = row.preTechsImplicit?.Select(id => Resolve(id, ProtoKind.Tech, technologies)).ToArray();
            var unlock = row.unlockRecipes?.Select(id => Resolve(id, ProtoKind.Recipe, formulas)).ToArray();
            changes.Add(() => {
                SetLayout(row, tech);
                if (row.name != null) { tech.Name = row.name; tech.RefreshTranslation(); }
                if (row.hashNeeded.HasValue) tech.HashNeeded = row.hashNeeded.Value;
                if (pre != null) tech.PreTechs = pre;
                if (implicitPre != null) tech.PreTechsImplicit = implicitPre;
                if (unlock != null) tech.UnlockRecipes = unlock;
            });
        }
        foreach (var change in changes) change();
    }
}
