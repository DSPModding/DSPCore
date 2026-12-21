using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

// The editor exchanges parent-relative, top-left rectangles in canvas units.
[Serializable]
internal sealed class UiDesign
{
    public string format = "dspcore-ui-v1";
    public UiPanelDesign[] panels = Array.Empty<UiPanelDesign>();
    [OptionalField] public UiPreviewAsset[] assets = Array.Empty<UiPreviewAsset>();
}

[Serializable]
internal sealed class UiPreviewAsset
{
    public string key = "", language = "", value = "";
}

[Serializable]
internal sealed class UiPanelDesign
{
    public string owner = "", id = "";
    public UiControlDesign[] nodes = Array.Empty<UiControlDesign>();
}

[Serializable]
internal sealed class UiControlDesign
{
    [OptionalField] public string id = "", parent = "", name = "", kind = "", text = "", key = "", color = "", placeholder = "";
    public float x, y, w, h, left, bottom, right, top, pivotX, pivotY;
    [OptionalField] public int font, align, padLeft, padTop, padRight, padBottom;
    [OptionalField] public float gapX, gapY, cellW, cellH;
    [OptionalField] public string layout = "", sprite = "", asset = "";
    [OptionalField] public bool visible, created, driven;
    public string[] fields = Array.Empty<string>();
}

internal static class UiLayoutRuntime
{
    private const int MaxNodes = 4096;
    private const int MaxBytes = 8 * 1024 * 1024;
    private static readonly Dictionary<(string, string), UiPanelDesign> Designs = new();
    private static readonly ConditionalWeakTable<RectTransform, Identity> Ids = new();
    private static readonly ConditionalWeakTable<UiWindow, PreviewState> Previews = new();
    private static OptionEntry<bool>? preview;
    internal static bool PreviewEnabled => preview?.Value == true;

    private sealed class Identity
    {
        public bool Applying;
        public string Owner = "", Id = "", CreatedKind = "", TranslationKey = "", InitialText = "";
    }

    private sealed class PreviewState
    {
        public PreviewState(UiPanelDesign panel, List<Action> undo)
        {
            Panel = panel;
            Undo = undo;
        }

        public UiPanelDesign Panel;
        public List<Action> Undo;
    }

    internal static void Initialize(OptionSection developer)
    {
        preview = developer.BindBool("PreviewUiLayout", defaultValue: false,
            description: "Show the developer button for reloading DSPCore/ui-layout.json into a live window.");
    }

    internal static void Identify(RectTransform control, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id == "$" || id.Contains("/")) throw new ArgumentException("Invalid UI ID.", nameof(id));
        var identity = Ids.GetOrCreateValue(control);
        if (identity.CreatedKind != "" && identity.Id != id) throw new InvalidOperationException("Generated control IDs are fixed.");
        identity.Id = id;
    }

    internal static string Register(string owner, string json)
    {
        var panel = Read(json, owner);
        if (panel.owner != owner) throw new ArgumentException("Panel owner mismatch.", nameof(json));
        Designs[(owner, panel.id)] = panel;
        return panel.id;
    }

    internal static IReadOnlyDictionary<string, RectTransform> ApplyRegistered(UiWindow window, string owner, string id)
    {
        if (!Designs.TryGetValue((owner, id), out var panel)) throw new KeyNotFoundException($"Missing UI panel {owner}:{id}");
        return Apply(window, panel);
    }

    internal static UiPanelDesign Read(string json, string? boundOwner = null)
    {
        if (string.IsNullOrWhiteSpace(json) || System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException("Expected UI JSON up to 8 MiB.");
        // Unity's player serializer can discard fields on types loaded by BepInEx.
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json), writable: false);
        var file = new DataContractJsonSerializer(typeof(UiDesign)).ReadObject(stream) as UiDesign;
        if (file == null || file.format != "dspcore-ui-v1" || file.panels?.Length != 1 || file.panels[0] == null)
            throw new InvalidDataException("Expected one dspcore-ui-v1 panel.");
        var panel = file.panels[0];
        if (string.IsNullOrWhiteSpace(panel.owner) && boundOwner != null) panel.owner = boundOwner;
        if (string.IsNullOrWhiteSpace(panel.id) || string.IsNullOrWhiteSpace(panel.owner) || panel.nodes == null || panel.nodes.Length is < 1 or > MaxNodes)
            throw new InvalidDataException("Invalid UI panel identity or size.");
        var depth = new Dictionary<string, int>();
        foreach (var n in panel.nodes)
        {
            if (n == null || string.IsNullOrWhiteSpace(n.id) || depth.ContainsKey(n.id) || n.fields == null || n.kind == null)
                throw new InvalidDataException("Missing or duplicate UI node.");
            if (depth.Count == 0)
            {
                if (n.id != "$" || n.created || n.kind != "window") throw new InvalidDataException("Missing window root.");
                depth.Add(n.id, 0);
            }
            else
            {
                if (n.parent == null || !depth.TryGetValue(n.parent, out int d) || d >= 64) throw new InvalidDataException("Invalid parent: " + n.id);
                depth.Add(n.id, d + 1);
            }
            if (n.fields.Any(f => f is not ("rect" or "anchors" or "layout" or "text" or "placeholder" or "font" or "align" or "color" or "visible")))
                throw new InvalidDataException("Unsupported UI field: " + n.id);
            if (n.created && (n.id.Contains("/") || n.kind is not ("label" or "button" or "input" or "panel")))
                throw new InvalidDataException("Unsupported new control: " + n.id);
            if (!(Math.Abs(n.x) <= 100000 && Math.Abs(n.y) <= 100000 && n.w >= 0 && n.w <= 32768 && n.h >= 0 && n.h <= 32768 &&
                n.left >= 0 && n.right >= n.left && n.right <= 1 && n.bottom >= 0 && n.top >= n.bottom && n.top <= 1 &&
                n.pivotX >= 0 && n.pivotX <= 1 && n.pivotY >= 0 && n.pivotY <= 1 && n.font is >= 0 and <= 512 && n.align is >= 0 and <= 8))
                throw new InvalidDataException("Invalid UI geometry or typography: " + n.id);
            if (n.fields.Contains("layout") && !(Math.Abs(n.gapX) <= 32768 && Math.Abs(n.gapY) <= 32768 &&
                n.cellW >= 0 && n.cellW <= 32768 && n.cellH >= 0 && n.cellH <= 32768 &&
                new[] { n.padLeft, n.padRight, n.padTop, n.padBottom }.All(p => p is >= -32768 and <= 32768)))
                throw new InvalidDataException("Invalid layout: " + n.id);
            if (n.fields.Contains("color") && !ColorUtility.TryParseHtmlString(n.color, out _)) throw new InvalidDataException("Invalid UI color: " + n.id);
        }
        return panel;
    }

    private static (string owner, string id) PanelKey(UiWindow window)
    {
        Ids.TryGetValue((RectTransform)window.transform, out var identity);
        var owner = identity != null && identity.Owner.Length != 0
            ? identity.Owner
            : ResolveOwner(window.GetType().Assembly, useStack: false);
        return (owner, string.IsNullOrEmpty(identity?.Id) ? window.name : identity!.Id);
    }

    internal static void AssignOwner(UiWindow window)
    {
        if (!window) return;
        var identity = Ids.GetOrCreateValue((RectTransform)window.transform);
        if (identity.Owner.Length != 0) return;
        identity.Owner = window.Owner?.Guid ?? ResolveOwner(window.GetType().Assembly, useStack: true);
    }

    private static string ResolveOwner(System.Reflection.Assembly assembly, bool useStack)
    {
        var plugins = new List<PluginInfo>();
        var infos = Chainloader.PluginInfos;
        if (infos != null)
        {
            foreach (var info in infos.Values)
            {
                if (info?.Instance == null || info.Instance.GetType().Assembly != assembly) continue;
                plugins.Add(info);
            }
        }
        if (plugins.Count == 1) return PluginGuid(plugins[0], assembly);
        if (plugins.Count > 1 && useStack)
        {
            var matched = MatchPluginFromStack(plugins);
            if (matched != null) return PluginGuid(matched, assembly);
        }
        return assembly.GetName().Name ?? string.Empty;
    }

    private static string PluginGuid(PluginInfo plugin, System.Reflection.Assembly assembly)
    {
        var guid = plugin.Metadata?.GUID;
        return string.IsNullOrWhiteSpace(guid) ? assembly.GetName().Name ?? string.Empty : guid!;
    }

    private static PluginInfo? MatchPluginFromStack(List<PluginInfo> plugins)
    {
        try
        {
            var trace = new System.Diagnostics.StackTrace(false);
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var declaring = trace.GetFrame(i)?.GetMethod()?.DeclaringType;
                if (declaring == null) continue;
                for (int j = 0; j < plugins.Count; j++)
                {
                    var pluginType = plugins[j].Instance?.GetType();
                    if (pluginType != null && (declaring == pluginType || declaring.DeclaringType == pluginType)) return plugins[j];
                }
            }
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"Cannot identify the plugin creating the window: {ex.Message}");
        }
        return null;
    }

    internal static void Export(string directory)
    {
        var panels = new Dictionary<(string, string), UiPanelDesign>(Designs);
        var assets = new List<UiPreviewAsset>();
        var sprites = new Dictionary<Sprite, string>();
        var seen = new HashSet<(string, string)>();
        foreach (var window in UiWindowManager.LiveWindows())
        {
            try
            {
                var key = PanelKey(window);
                if (!seen.Add(key)) throw new InvalidOperationException("Duplicate panel: " + key);
                var nodes = new List<UiControlDesign>();
                var controls = Index(window, nodes);
                foreach (var node in nodes)
                {
                    var image = controls[node.id].GetComponent<Image>();
                    if (!image || !image.sprite) continue;
                    if (!sprites.TryGetValue(image.sprite, out var asset))
                    {
                        if (sprites.Count >= 128) continue;
                        asset = "sprite-" + sprites.Count;
                        sprites.Add(image.sprite, asset);
                        var png = Thumbnail(image.sprite);
                        if (png != null) assets.Add(new UiPreviewAsset { key = asset, value = png });
                    }
                    node.asset = asset;
                }
                panels[key] = new UiPanelDesign { owner = key.owner, id = key.id, nodes = nodes.ToArray() };
            }
            catch (Exception ex) { DspCore.Logger?.LogWarning($"Skipping UI snapshot for {window.name}: {ex.Message}"); }
        }
        var keys = new HashSet<string>(panels.Values.SelectMany(p => p.nodes).Select(n => n.key).Where(k => !string.IsNullOrEmpty(k)));
        if (keys.Count > 0)
        {
            foreach (var entry in DspCore.Resources.GetLocalizations().Concat(DspCore.Resources.GetLocalizationOverrides()))
                if (keys.Contains(entry.Key)) assets.Add(new UiPreviewAsset { key = entry.Key, language = entry.Language, value = entry.Value });
        }
        var file = new UiDesign { panels = panels.Values.ToArray(), assets = assets.ToArray() };
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(UiDesign)).WriteObject(stream, file);
        File.WriteAllBytes(Path.Combine(directory, "dspcore-ui-snapshot.json"), stream.ToArray());
    }

    private static string? Thumbnail(Sprite sprite)
    {
        var old = RenderTexture.active;
        RenderTexture? buffer = null;
        Texture2D? pixels = null;
        try
        {
            var texture = sprite.texture;
            var r = sprite.textureRect;
            if (!texture || r.width <= 0 || r.height <= 0) return null;
            float scale = Math.Min(1f, 96f / Math.Max(r.width, r.height));
            int w = Math.Max(1, (int)(r.width * scale)), h = Math.Max(1, (int)(r.height * scale));
            buffer = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(texture, buffer, new Vector2(r.width / texture.width, r.height / texture.height), new Vector2(r.x / texture.width, r.y / texture.height));
            RenderTexture.active = buffer;
            pixels = new Texture2D(w, h, TextureFormat.ARGB32, false);
            pixels.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            return Convert.ToBase64String(ImageConversion.EncodeToPNG(pixels));
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"Skipping UI sprite {sprite.name}: {ex.Message}");
            return null;
        }
        finally
        {
            RenderTexture.active = old;
            if (buffer != null) RenderTexture.ReleaseTemporary(buffer);
            if (pixels != null) UnityEngine.Object.Destroy(pixels);
        }
    }

    private static RectTransform LayoutRoot(UiWindow window)
    {
        if (window is UiDualNavWindow dualNav && dualNav.VisiblePanelRoot is RectTransform visible)
            return visible;
        return (RectTransform)window.transform;
    }

    private static Dictionary<string, RectTransform> Index(UiWindow window, List<UiControlDesign>? capture = null)
    {
        var map = new Dictionary<string, RectTransform>();
        void Visit(RectTransform rt, string id, string parent, int depth)
        {
            if (depth > 64 || map.Count >= MaxNodes || map.ContainsKey(id)) throw new InvalidDataException("Duplicate ID or oversized UI tree: " + id);
            map.Add(id, rt);
            bool generated = Ids.TryGetValue(rt, out var info) && info.CreatedKind != "";
            if (capture != null) capture.Add(Describe(rt, id, parent, generated ? info!.CreatedKind : ""));
            // Generated controls own their label and placeholder children.
            if (generated && info!.CreatedKind != "panel") return;
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < rt.childCount; i++)
            {
                if (rt.GetChild(i) is not RectTransform child) continue;
                string name = Uri.EscapeDataString(child.name);
                counts.TryGetValue(name, out int index);
                counts[name] = index + 1;
                string childId = Ids.TryGetValue(child, out var tag) && tag.Id != "" ? tag.Id : $"{id}/{name}:{index}";
                Visit(child, childId, id, depth + 1);
            }
        }
        Visit(LayoutRoot(window), "$", "", 0);
        return map;
    }

    private static bool Driven(RectTransform rt) => rt.parent && rt.parent.GetComponent<LayoutGroup>() || rt.GetComponent<ContentSizeFitter>();

    private static UiControlDesign Describe(RectTransform rt, string id, string parent, string generated)
    {
        var input = rt.GetComponent<InputField>();
        var label = rt.GetComponent<Text>();
        if (generated == "button") label = rt.GetComponentInChildren<Text>(true);
        // InputField maintains a separate text child containing the player's live value.
        if (label && rt.GetComponentsInParent<InputField>(true).Any(field => field.textComponent == label)) label = null!;
        var title = id == "$" ? rt.Find("panel-bg/title-text")?.GetComponent<Text>() : null;
        var image = rt.GetComponent<Image>();
        var graphic = label ? (Graphic)label : image;
        var group = rt.GetComponent<LayoutGroup>();
        var grid = group as GridLayoutGroup;
        var line = group as HorizontalOrVerticalLayoutGroup;
        Rect rect = rt.rect;
        var container = rt.parent as RectTransform;
        float x = container != null ? rt.localPosition.x + rect.xMin - container.rect.xMin : 0;
        float y = container != null ? container.rect.yMax - rt.localPosition.y - rect.yMax : 0;
        return new UiControlDesign
        {
            id = id, parent = parent, name = rt.name, created = generated != "", driven = Driven(rt),
            kind = id == "$" ? "window" : generated != "" ? generated : input ? "input" : label ? "label" :
                rt.GetComponent<Button>() ? "button" : rt.GetComponent<Toggle>() ? "toggle" : rt.GetComponent<Slider>() ? "slider" :
                rt.GetComponent<Dropdown>() ? "dropdown" : graphic ? "image" : "panel",
            sprite = image && image.sprite ? image.sprite.name : "",
            layout = grid != null ? "grid" : group is HorizontalLayoutGroup ? "row" : group is VerticalLayoutGroup ? "column" : "",
            padLeft = group ? group.padding.left : 0, padRight = group ? group.padding.right : 0,
            padTop = group ? group.padding.top : 0, padBottom = group ? group.padding.bottom : 0,
            gapX = grid != null ? grid.spacing.x : line != null ? line.spacing : 0, gapY = grid != null ? grid.spacing.y : 0,
            cellW = grid != null ? grid.cellSize.x : 0, cellH = grid != null ? grid.cellSize.y : 0,
            key = Ids.TryGetValue(rt, out var identity) ? identity.TranslationKey : "",
            text = generated == "input" ? identity!.InitialText : label ? label.text : title != null ? title.text : "", placeholder = input && input.placeholder is Text hint ? hint.text : "",
            color = graphic ? "#" + ColorUtility.ToHtmlStringRGBA(graphic.color) : "", font = label ? label.fontSize : 0,
            align = label ? (int)label.alignment : 0, visible = rt.gameObject.activeSelf,
            x = x, y = y, w = Math.Max(0, rect.width), h = Math.Max(0, rect.height),
            left = rt.anchorMin.x, bottom = rt.anchorMin.y, right = rt.anchorMax.x, top = rt.anchorMax.y,
            pivotX = rt.pivot.x, pivotY = rt.pivot.y
        };
    }

    internal static IReadOnlyDictionary<string, RectTransform> Apply(UiWindow window, UiPanelDesign panel, bool isPreview = false)
    {
        if (window.Owner != null && !string.Equals(window.Owner.Guid, panel.owner, StringComparison.Ordinal))
            throw new InvalidOperationException("The layout belongs to another mod.");
        var identity = Ids.GetOrCreateValue((RectTransform)window.transform);
        if (identity.Applying) throw new InvalidOperationException("A layout is already being applied to this window.");
        identity.Applying = true;
        try
        {
            var map = ApplyControls(window, panel, isPreview);
            identity.Owner = panel.owner;
            identity.Id = panel.id;
            return map;
        }
        finally { identity.Applying = false; }
    }

    private static Dictionary<string, RectTransform> ApplyControls(UiWindow window, UiPanelDesign panel, bool isPreview)
    {
        PreviewState? previous = null;
        if (Previews.TryGetValue(window, out previous))
        {
            Previews.Remove(window);
            RunUndo(previous.Undo);
        }
        try { return ApplyFresh(window, panel, isPreview); }
        catch
        {
            if (previous != null) RestorePreview(window, previous.Panel);
            throw;
        }
    }

    private static void RestorePreview(UiWindow window, UiPanelDesign panel)
    {
        try { ApplyFresh(window, panel, isPreview: true); }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"UI preview rollback could not restore the previous design: {ex.Message}"); }
    }

    private static void RunUndo(List<Action> undo)
    {
        for (int i = undo.Count - 1; i >= 0; i--)
        {
            try { undo[i](); }
            catch (Exception ex) { DspCore.Logger?.LogWarning($"UI layout rollback failed: {ex.Message}"); }
        }
        undo.Clear();
    }

    private static Dictionary<string, RectTransform> ApplyFresh(UiWindow window, UiPanelDesign panel, bool isPreview)
    {
        var map = Index(window);
        int count = map.Count;
        var available = new HashSet<string>(map.Keys);
        // Reject stale paths before changing any existing control.
        foreach (var n in panel.nodes)
        {
            if (!n.created && n.fields.Length == 0) continue;
            if (n.id != "$" && !available.Contains(n.parent)) throw new InvalidDataException("Missing UI parent: " + n.parent);
            if (!map.TryGetValue(n.id, out var rt))
            {
                if (!n.created) throw new InvalidDataException("Missing UI control: " + n.id);
                if (++count > MaxNodes) throw new InvalidDataException("Window would exceed the UI node limit.");
                if (n.kind == "panel") available.Add(n.id);
                continue;
            }
            if (!n.created && (n.fields.Contains("rect") || n.fields.Contains("anchors")) && Driven(rt))
                throw new InvalidDataException("Unity controls this rectangle: " + n.id);
            if (!n.created && n.id != "$" && (!map.TryGetValue(n.parent, out var parent) || rt.parent != parent))
                throw new InvalidDataException("Changed UI parent: " + n.id);
            if (n.created && (!Ids.TryGetValue(rt, out var tag) || tag.CreatedKind != n.kind)) throw new InvalidDataException("UI ID collision: " + n.id);
        }
        var undo = new List<Action>();
        try
        {
            foreach (var n in panel.nodes)
            {
                if (!n.created && n.fields.Length == 0) continue;
                bool create = !map.TryGetValue(n.id, out var rt);
                if (create)
                {
                    rt = Create(map[n.parent], n);
                    map.Add(n.id, rt);
                    var created = rt;
                    undo.Add(() =>
                    {
                        Ids.Remove(created);
                        if (!created) return;
                        created.SetParent(null, false);
                        UnityEngine.Object.DestroyImmediate(created.gameObject);
                    });
                }
                else
                {
                    var target = rt!;
                    var original = Describe(target, n.id, n.parent, n.created ? n.kind : "");
                    original.fields = n.fields;
                    bool hadLayoutSize = window.HasLayoutSize;
                    if (n.id == "$") original.text = window.LayoutTitle;
                    var previousParent = target.parent;
                    undo.Add(() =>
                    {
                        if (!target) return;
                        if (n.created && previousParent && target.parent != previousParent) target.SetParent(previousParent, false);
                        ApplyFields(window, target, original, false);
                        if (n.id == "$") window.HasLayoutSize = hadLayoutSize;
                    });
                }
                if (n.created && rt!.parent != map[n.parent]) rt.SetParent(map[n.parent], false);
                ApplyFields(window, rt!, n, create);
            }
            if (isPreview)
            {
                Previews.Remove(window);
                Previews.Add(window, new PreviewState(panel, undo));
            }
            return map;
        }
        catch
        {
            RunUndo(undo);
            throw;
        }
    }

    private static RectTransform Create(RectTransform parent, UiControlDesign n)
    {
        var go = new GameObject(n.id, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        try
        {
            rt.SetParent(parent, false);
            Identify(rt, n.id);
            Ids.GetOrCreateValue(rt).CreatedKind = n.kind;
            Text Label(RectTransform target)
            {
                var text = target.gameObject.AddComponent<Text>();
                text.font = UIRoot.instance.uiGame.assemblerWindow.stateText.font;
                text.raycastTarget = false;
                text.supportRichText = false;
                text.fontSize = 16;
                text.alignment = TextAnchor.MiddleCenter;
                return text;
            }
            Text Child(string name)
            {
                var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                child.SetParent(rt, false);
                child.anchorMin = Vector2.zero;
                child.anchorMax = Vector2.one;
                child.offsetMin = new Vector2(3f, 0);
                child.offsetMax = new Vector2(-3f, 0);
                return Label(child);
            }
            if (n.kind == "label") Label(rt);
            else
            {
                var background = go.AddComponent<Image>();
                background.color = new Color(0.12f, 0.25f, 0.34f, 0.95f);
                background.raycastTarget = n.kind != "panel";
                if (n.kind == "button")
                {
                    go.AddComponent<Button>().targetGraphic = background;
                    Child("label");
                }
                if (n.kind == "input")
                {
                    var field = go.AddComponent<InputField>();
                    field.targetGraphic = background;
                    field.textComponent = Child("value");
                    field.placeholder = Child("placeholder");
                }
            }
            return rt;
        }
        catch
        {
            Ids.Remove(rt);
            rt.SetParent(null, false);
            UnityEngine.Object.DestroyImmediate(go);
            throw;
        }
    }

    private static void ApplyFields(UiWindow window, RectTransform rt, UiControlDesign n, bool create)
    {
        bool Set(string field) => n.created || n.fields.Contains(field);
        if (!Driven(rt) && (Set("rect") || Set("anchors")))
        {
            if (Set("anchors"))
            {
                rt.anchorMin = new Vector2(n.left, n.bottom);
                rt.anchorMax = new Vector2(n.right, n.top);
                rt.pivot = new Vector2(n.pivotX, n.pivotY);
            }
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, n.w);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, n.h);
            if (n.id == "$") window.HasLayoutSize = true;
            else
            {
                var parent = ((RectTransform)rt.parent!).rect;
                rt.localPosition = new Vector3(parent.xMin + n.x - rt.rect.xMin, parent.yMax - n.y - rt.rect.yMax, rt.localPosition.z);
            }
        }
        if (n.fields.Contains("layout") && rt.GetComponent<LayoutGroup>() is { } group)
        {
            group.padding = new RectOffset(n.padLeft, n.padRight, n.padTop, n.padBottom);
            if (group is GridLayoutGroup grid)
            {
                grid.spacing = new Vector2(n.gapX, n.gapY);
                grid.cellSize = new Vector2(n.cellW, n.cellH);
            }
            else if (group is HorizontalOrVerticalLayoutGroup line) line.spacing = n.gapX;
        }
        if (n.id == "$" && Set("text")) window.SetTitle(n.text ?? "");
        var text = n.created && n.kind == "button" ? rt.GetComponentInChildren<Text>(true) : rt.GetComponent<Text>();
        if (text)
        {
            if (Set("text") && n.id != "$" && !rt.GetComponentsInParent<InputField>(true).Any(field => field.textComponent == text))
            {
                var identity = Ids.GetOrCreateValue(rt);
                identity.TranslationKey = n.key ?? "";
                text.text = identity.TranslationKey.Length == 0 ? n.text ?? "" : ModResources.Translate(identity.TranslationKey, fallback: n.text ?? "");
            }
            if (Set("font") && n.font > 0) text.fontSize = n.font;
            if (Set("align")) text.alignment = (TextAnchor)n.align;
        }
        var graphic = text ? (Graphic)text : rt.GetComponent<Image>();
        if (graphic && Set("color") && ColorUtility.TryParseHtmlString(n.color, out var color)) graphic.color = color;
        var input = rt.GetComponent<InputField>();
        if (input)
        {
            if (Set("placeholder") && input.placeholder is Text hint) hint.text = n.placeholder;
            if (n.created) Ids.GetOrCreateValue(rt).InitialText = n.text ?? "";
            if (create) input.text = n.text ?? "";
        }
        if (n.id != "$" && Set("visible") && rt.gameObject.activeSelf != n.visible) rt.gameObject.SetActive(n.visible);
    }

    internal static void Reload()
    {
        if (!PreviewEnabled) return;
        try
        {
            var path = Path.Combine(Paths.ConfigPath, "DSPCore", "ui-layout.json");
            if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException("UI file exceeds 8 MiB.");
            var panel = Read(File.ReadAllText(path));
            var window = UiWindowManager.LiveWindows().Single(w => PanelKey(w) == (panel.owner, panel.id));
            Apply(window, panel, isPreview: true);
            UIRealtimeTip.Popup(OptionText.PanelLoaded.Translate(), false, 0);
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogError($"UI preview failed: {ex}");
            UIRealtimeTip.Popup(OptionText.PanelFailed.Translate(), true, 0);
        }
    }
}
