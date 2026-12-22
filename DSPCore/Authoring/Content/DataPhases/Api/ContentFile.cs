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

/// <summary>从编辑器内容文件登记原型。Registers prototypes from an editor content file.</summary>
public static class ContentFileExtensions
{
    /// <summary>读取 JSON 文本，在 Data 创建内容，在 DataUpdates 调整已有布局。Reads JSON text, creates content in Data and edits existing layouts in DataUpdates.</summary>
    public static void ImportContent(this ModContext mod, string json)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (json == null) throw new ArgumentNullException(nameof(json));
        ContentFile.Read(json).Register(mod);
    }

    /// <summary>从模组资源根读取并登记 JSON 内容文件。Reads and registers a JSON content file relative to the mod resource root.</summary>
    public static void ImportContentFile(this ModContext mod, string path)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A content file path is required.", nameof(path));
        using var stream = File.OpenRead(mod.Resources.ResolvePath(path));
        mod.ImportContent(ContentFile.ReadText(stream));
    }

    /// <summary>按清单资源名导入嵌入的 JSON 内容，默认使用绑定程序集。Imports embedded JSON by manifest resource name from the bound assembly unless another is supplied.</summary>
    public static void ImportEmbeddedContent(this ModContext mod, string resourceName, Assembly? assembly = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(resourceName)) throw new ArgumentException("A manifest resource name is required.", nameof(resourceName));
        using var stream = (assembly ?? mod.Assembly).GetManifestResourceStream(resourceName)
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
        [DataMember] public int type = 0, stackSize = 0;
        [DataMember] public bool? isHidden = null;
        [DataMember] public float? x = null, y = null;
        [DataMember] public long? hashNeeded = null;
        [DataMember] public int[]? items = null, itemCounts = null, results = null, resultCounts = null, itemPoints = null;
        [DataMember] public int[]? preTechs = null, preTechsImplicit = null, unlockRecipes = null;
        public bool HiddenItem => prefabPath == null && gridIndex == 0;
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

    internal static ContentFile Read(string json)
    {
        if (json.Length > MaxCharacters) throw new InvalidDataException("Content exceeds 16 Mi characters.");
        try
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            var reader = new DataContractJsonSerializer(typeof(ContentFile), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 1000000 });
            if (reader.ReadObject(stream) is not ContentFile file || file.schemaVersion != 1 || file.format != "dspcore-content")
                throw new InvalidDataException("Expected dspcore-content schemaVersion 1.");
            file.Validate();
            return file;
        }
        catch (Exception e) when (e is SerializationException or ArgumentException or OverflowException or FormatException)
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
            if (tab == null || tab.slot < 3 || tab.slot > int.MaxValue / 1000 || !ValidKey(tab.id) || !names.Add(tab.id) || pages.ContainsKey(tab.slot) ||
                (tab.title != null && (tab.id.Contains(":") || string.IsNullOrWhiteSpace(tab.title))))
                throw new InvalidDataException("Invalid or duplicate content tab.");
            pages.Add(tab.slot, tab);
        }
        products = Index(items ??= Array.Empty<Row>(), ProtoKind.Item);
        formulas = Index(recipes ??= Array.Empty<Row>(), ProtoKind.Recipe);
        technologies = Index(techs ??= Array.Empty<Row>(), ProtoKind.Tech);
        foreach (var row in items)
        {
            if (row.buildIndex is < 0 or > 1599) throw Invalid(row);
            if (row.key == null) continue;
            if (row.gridIndex == null || (row.prefabPath == null ? !ValidType<EItemType>(row.type) : string.IsNullOrWhiteSpace(row.prefabPath)))
                throw Invalid(row);
            ProtoPhaseContext.ValidateItem(row.prefabPath == null ? (EItemType)row.type : EItemType.Production,
                row.stackSize, row.iconPath, row.iconTag, row.gridIndex.Value, row.HiddenItem);
        }
        foreach (var row in recipes)
        {
            if (row.key == null) continue;
            if (!ValidType<ERecipeType>(row.type) || row.timeSpend is <= 0) throw Invalid(row);
            row.inputs = Amounts(row, row.items, row.itemCounts);
            row.outputs = Amounts(row, row.results, row.resultCounts);
            if (row.type == (int)ERecipeType.Fractionate && (row.inputs.Length != 1 || row.outputs.Length != 1)) throw Invalid(row);
        }
        foreach (var row in techs)
        {
            if (row.page is < 0 or > 1 || row.x.HasValue != row.y.HasValue || !(Math.Abs(row.x ?? 0) <= float.MaxValue) ||
                !(Math.Abs(row.y ?? 0) <= float.MaxValue) || row.hashNeeded is <= 0) throw Invalid(row);
            foreach (var refs in new[] { row.preTechs, row.preTechsImplicit, row.unlockRecipes })
                if (refs != null && (refs.Any(i => i <= 0 || i >= 12000) || refs.Distinct().Count() != refs.Length)) throw Invalid(row);
            if (row.preTechs?.Contains(row.id) == true || row.preTechsImplicit?.Contains(row.id) == true) throw Invalid(row);
            if (row.key != null) row.cost = ResearchCost.Hash(row.hashNeeded ?? throw Invalid(row), Amounts(row, row.items, row.itemPoints));
        }
    }

    private static bool ValidType<T>(int value) where T : struct, Enum => value > 0 && Enum.IsDefined(typeof(T), Enum.ToObject(typeof(T), value));
    private static bool ValidKey(string? value) => !string.IsNullOrWhiteSpace(value) && value!.Trim() == value;
    private static InvalidDataException Invalid(Row row) => new($"Invalid content declaration {row.id} ({row.key ?? row.target}).");

    private Dictionary<int, string> Index(Row[] rows, ProtoKind kind)
    {
        var ids = new HashSet<int>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var refs = new Dictionary<int, string>();
        foreach (var row in rows)
        {
            if (row == null || row.id is <= 0 or >= 12000 || !ids.Add(row.id)) throw new InvalidDataException($"Invalid or duplicate {kind} ID.");
            if (row.key != null && (row.target != null || row.key.Contains(":"))) throw Invalid(row);
            if ((row.key ?? row.target) is string key)
            {
                if (!ValidKey(key) || !keys.Add(key)) throw Invalid(row);
                refs.Add(row.id, key);
            }
            if (row.gridIndex is int grid && grid != 0 && (grid < 1101 || grid / 100 % 10 == 0 || grid % 100 == 0 ||
                (grid / 1000 > 2 && !pages.ContainsKey(grid / 1000)))) throw Invalid(row);
        }
        return refs;
    }

    private ItemAmount[] Amounts(Row row, int[]? ids, int[]? counts)
    {
        if (ids == null || counts == null || ids.Length == 0 || ids.Length != counts.Length) throw Invalid(row);
        return ids.Select((id, i) => products.TryGetValue(id, out var key) ? new ItemAmount(key, counts[i]) : new ItemAmount(id, counts[i])).ToArray();
    }

    private int Grid(int value) => value < 3000 ? value : GridIndexes.From(pages[value / 1000].resolved, value / 100 % 10, value % 100);

    internal void Register(ModContext mod)
    {
        mod.GetData();
        foreach (var tab in pages.Values)
            if (tab.title != null) tab.resolved = mod.RegisterTab(tab.id, tab.title, tab.iconPath ?? "");
        mod.Data(Create);
        mod.DataUpdates(Update);
    }

    private void Create(ProtoPhaseContext data)
    {
        foreach (var tab in pages.Values)
            if (tab.title == null && !Tabs.TryGetSlot(tab.id, out tab.resolved)) throw new InvalidDataException($"Unknown tab {tab.id}.");
        foreach (var row in items!)
        {
            if (row.key == null) continue;
            ItemProtoBuilder item;
            if (row.HiddenItem)
            {
                item = data.CreateHiddenItem(row.key, (EItemType)row.type, row.stackSize);
                if (!string.IsNullOrEmpty(row.iconPath)) item.Icon(row.iconPath!);
                if (!string.IsNullOrEmpty(row.iconTag)) item.IconTag(row.iconTag!);
            }
            else
            {
                int grid = Grid(row.gridIndex!.Value);
                item = row.prefabPath == null
                    ? data.CreateItem(row.key, (EItemType)row.type, row.stackSize, row.iconPath!, row.iconTag!, grid)
                    : data.CreateBuilding(row.key, row.prefabPath, row.stackSize, row.iconPath!, row.iconTag!, grid);
            }
            if (row.name != null) item.Name(row.name);
            if (row.buildIndex is int index) item.Proto.BuildIndex = index;
        }
        foreach (var row in recipes!)
        {
            if (row.key == null) continue;
            var recipe = data.CreateRecipe(row.key, row.inputs, row.outputs, (ERecipeType)row.type);
            if (row.name != null) recipe.Name(row.name);
            if (row.timeSpend is int ticks) recipe.TimeSpend(ticks);
            if (row.gridIndex is int grid) recipe.Proto.GridIndex = Grid(grid);
            if (!string.IsNullOrWhiteSpace(row.iconPath)) recipe.Icon(row.iconPath!);
        }
        foreach (var row in techs!)
        {
            if (row.key == null) continue;
            var tech = data.CreateTech(row.key, row.cost);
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
    }

    private static void SetLayout(Row row, TechProto tech)
    {
        if (row.x.HasValue) tech.Position = new Vector2(row.x.Value, row.y!.Value);
        if (row.page is int page) tech.SetPage((TechPage)page);
        if (row.isHidden is bool hidden) tech.SetHidden(hidden);
    }

    private void Update(ProtoPhaseContext data)
    {
        int Resolve(int id, ProtoKind kind, Dictionary<int, string> refs) => !refs.TryGetValue(id, out var key) ? id :
            data.TryGetId(kind, key, out int value) ? value : throw new InvalidDataException($"Unknown {kind} {key}.");
        var changes = new List<Action>();
        foreach (var row in items!)
        {
            if (row.key != null) continue;
            var item = data.GetItem(Resolve(row.id, ProtoKind.Item, products)) ?? throw Invalid(row);
            changes.Add(() => {
                if (row.gridIndex is int grid) item.GridIndex = Grid(grid);
                if (row.buildIndex is int index) item.BuildIndex = index;
            });
        }
        foreach (var row in recipes!)
        {
            if (row.key != null || row.gridIndex == null) continue;
            var recipe = data.GetRecipe(Resolve(row.id, ProtoKind.Recipe, formulas)) ?? throw Invalid(row);
            changes.Add(() => recipe.GridIndex = Grid(row.gridIndex.Value));
        }
        foreach (var row in techs!)
        {
            if (row.key != null) continue;
            var tech = data.GetTech(Resolve(row.id, ProtoKind.Tech, technologies)) ?? throw Invalid(row);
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
