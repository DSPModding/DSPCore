using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore.UiLayoutTests;

internal static class Program
{
    private sealed class PluginA : BaseUnityPlugin
    {
        public UiWindow CreateOwnedWindow(string name)
        {
            var window = CreateWindowCore(name);
            UiLayoutRuntime.AssignOwner(window);
            return window;
        }
    }

    private sealed class PluginB : BaseUnityPlugin
    {
        public UiWindow CreateOwnedWindow(string name)
        {
            var window = CreateWindowCore(name);
            UiLayoutRuntime.AssignOwner(window);
            return window;
        }
    }

    private static int Main()
    {
        PreviewReloadChangesKindWithoutCollision();
        PreviewFailureRestoresPreviousStateAndCleansPartialControls();
        NonPreviewFailureRollsBack();
        PanelKeyUsesCallingPluginInSharedAssembly();
        LayoutRootUsesVisiblePanelForDualNav();
        PublicLayoutApiRoundTrip();
        Console.WriteLine("DSPCore UI layout tests passed.");
        return 0;
    }

    private static UiWindow CreateWindowCore(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        return go.AddComponent<UiWindow>();
    }

    private static RectTransform AddExistingText(UiWindow window, string id, string name, float width)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent((RectTransform)window.transform, false);
        rt.sizeDelta = new Vector2(width, width);
        go.AddComponent<Text>().text = name;
        UiLayoutRuntime.Identify(rt, id);
        return rt;
    }

    private static UiPanelDesign Panel(string owner, string id, params UiControlDesign[] nodes)
    {
        return new UiPanelDesign { owner = owner, id = id, nodes = nodes };
    }

    private static UiControlDesign Node(string id, string parent, string kind, bool created,
        string[]? fields = null, string text = "", string key = "", float w = 10f, float h = 10f)
    {
        return new UiControlDesign
        {
            id = id, parent = parent, name = id, kind = kind, created = created, text = text, key = key,
            fields = fields ?? Array.Empty<string>(), w = w, h = h, visible = true
        };
    }

    private static bool HasChild(UiWindow window, string name)
    {
        var root = (RectTransform)window.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            if (root.GetChild(i).name == name) return true;
        }
        return false;
    }

    private static (string owner, string id) PanelKey(UiWindow window)
    {
        var method = typeof(UiLayoutRuntime).GetMethod("PanelKey", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("PanelKey not found.");
        return ((string, string))method.Invoke(null, new object[] { window })!;
    }

    private static string ToJson(UiDesign design)
    {
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(UiDesign)).WriteObject(stream, design);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void PreviewReloadChangesKindWithoutCollision()
    {
        var window = CreateWindowCore("preview-kind");
        var first = UiLayoutRuntime.Apply(window,
            Panel("owner.a", "panel", Node("ctrl", "$", "button", created: true)), isPreview: true);
        var old = first["ctrl"];
        True(old.parent == (RectTransform)window.transform, "generated control is parented to the window root.");

        var second = UiLayoutRuntime.Apply(window,
            Panel("owner.a", "panel", Node("ctrl", "$", "label", created: true)), isPreview: true);
        var fresh = second["ctrl"];
        False(ReferenceEquals(old, fresh), "changed generated kind creates a replacement control.");
        False(old, "old generated control is destroyed after preview reload.");
        True(old.gameObject.Destroyed, "old generated GameObject is destroyed after preview reload.");
        Equal(1, ((RectTransform)window.transform).childCount, "only the replacement generated control remains.");
        True(fresh.parent == (RectTransform)window.transform, "replacement generated control stays parented to the root.");
        Equal("owner.a", PanelKey(window).owner, "preview owner remains tracked.");
        Equal("panel", PanelKey(window).id, "preview id remains tracked.");
        foreach (var kind in new[] { "button", "label", "button" })
        {
            var next = UiLayoutRuntime.Apply(window, Panel("owner.a", "panel", Node("ctrl", "$", kind, true)), isPreview: true);
            False(fresh, "replaced previews release their previous control");
            fresh = next["ctrl"];
            Equal(1, window.transform.childCount, "hot reload cannot accumulate controls");
        }
    }

    private static void PreviewFailureRestoresPreviousStateAndCleansPartialControls()
    {
        var window = CreateWindowCore("preview-fail");
        var title = AddExistingText(window, "title", "title", 10f);
        UiLayoutRuntime.Apply(window,
            Panel("owner.a", "panel",
                Node("title", "$", "label", created: false, fields: new[] { "rect" }, w: 111f, h: 111f),
                Node("ctrl", "$", "button", created: true)),
            isPreview: true);
        Equal(111f, title.sizeDelta.x, "first preview applied the existing control.");

        ModResources.ThrowOnKey = "fail";
        try
        {
            Expect<InvalidOperationException>(() => UiLayoutRuntime.Apply(window,
                Panel("owner.a", "panel",
                    Node("title", "$", "label", created: false, fields: new[] { "rect" }, w: 222f, h: 222f),
                    Node("added", "$", "label", created: true),
                    Node("bad", "$", "label", created: true, text: "bad", key: "fail")),
                isPreview: true), "mid-apply failure throws.");
            Equal(111f, title.sizeDelta.x, "failed reload restores the previous preview width.");
            Equal(111f, title.sizeDelta.y, "failed reload restores the previous preview height.");
            Equal(2, ((RectTransform)window.transform).childCount, "failed reload removes partial controls and keeps the previous preview.");
            True(HasChild(window, "title"), "existing control survives failed reload.");
            True(HasChild(window, "ctrl"), "previous preview control is restored after failed reload.");
            False(HasChild(window, "added"), "partially created control is rolled back.");
            False(HasChild(window, "bad"), "failing created control is rolled back.");
            Equal("owner.a", PanelKey(window).owner, "failed reload keeps the previous owner.");
        }
        finally
        {
            ModResources.ThrowOnKey = null;
        }

        var recovered = UiLayoutRuntime.Apply(window,
            Panel("owner.a", "panel", Node("ok", "$", "label", created: true)), isPreview: true);
        True(recovered.ContainsKey("ok"), "apply works after a failed preview and releases the reentry guard.");
        False(HasChild(window, "ctrl"), "the subsequent preview destroys the restored old preview control.");
        Equal(2, window.transform.childCount, "only the original title and recovered label remain");
    }

    private static void NonPreviewFailureRollsBack()
    {
        var window = CreateWindowCore("apply-fail");
        var title = AddExistingText(window, "title", "title", 20f);
        ModResources.ThrowOnKey = "fail";
        try
        {
            Expect<InvalidOperationException>(() => UiLayoutRuntime.Apply(window,
                Panel("owner.a", "panel",
                    Node("title", "$", "label", created: false, fields: new[] { "rect" }, w: 33f, h: 33f),
                    Node("temp", "$", "button", created: true),
                    Node("bad", "$", "label", created: true, text: "x", key: "fail"))),
                "formal apply failure throws.");
            Equal(20f, title.sizeDelta.x, "formal apply failure restores existing geometry.");
            Equal(1, ((RectTransform)window.transform).childCount, "formal apply failure removes newly created controls.");
            True(HasChild(window, "title"), "formal apply failure keeps existing controls.");
            False(HasChild(window, "temp"), "formal apply failure rolls back the first created control.");
            False(HasChild(window, "bad"), "formal apply failure rolls back the failing control.");
        }
        finally
        {
            ModResources.ThrowOnKey = null;
        }
        var retry = UiLayoutRuntime.Apply(window, Panel("owner.a", "panel", Node("temp", "$", "button", true)));
        True(retry["temp"].parent == window.transform, "retry can reuse the rolled back id");
        Equal(2, window.transform.childCount, "retry did not revive a partial control");
    }

    private static void PanelKeyUsesCallingPluginInSharedAssembly()
    {
        Chainloader.PluginInfos.Clear();
        var pluginA = new PluginA();
        var pluginB = new PluginB();
        Chainloader.PluginInfos["guid.a"] = new PluginInfo
        {
            Metadata = new PluginMetadata { GUID = "guid.a" },
            Instance = pluginA
        };
        Chainloader.PluginInfos["guid.b"] = new PluginInfo
        {
            Metadata = new PluginMetadata { GUID = "guid.b" },
            Instance = pluginB
        };

        var windowA = pluginA.CreateOwnedWindow("panel-a");
        var windowB = pluginB.CreateOwnedWindow("panel-b");
        Equal("guid.a", PanelKey(windowA).owner, "first same-assembly plugin is attributed by its calling frame.");
        Equal("panel-a", PanelKey(windowA).id, "unapplied window uses its name as panel id.");
        Equal("guid.b", PanelKey(windowB).owner, "second same-assembly plugin is not attributed to the first plugin.");

        var scoped = CreateWindowCore("scoped");
        scoped.Owner = new ModContext("guid.b");
        UiLayoutRuntime.AssignOwner(scoped);
        Equal("guid.b", PanelKey(scoped).owner, "explicit context wins in a shared assembly");
        Expect<InvalidOperationException>(() => UiLayoutRuntime.Apply(scoped, Panel("guid.a", "foreign")), "foreign layout rejected");
        Equal("scoped", PanelKey(scoped).id, "rejected layout did not change identity");
        UiLayoutRuntime.Apply(scoped, Panel("guid.b", "accepted"));
        Equal("accepted", PanelKey(scoped).id, "owner can still load a valid layout");

        var ambiguous = CreateWindowCore("panel-c");
        UiLayoutRuntime.AssignOwner(ambiguous);
        Equal(typeof(UiLayoutRuntime).Assembly.GetName().Name, PanelKey(ambiguous).owner,
            "ambiguous same-assembly call falls back to the assembly name.");

        UiLayoutRuntime.Apply(windowA, Panel("owner.panel", "panel.id"));
        Equal("owner.panel", PanelKey(windowA).owner, "applied panel owner is used by PanelKey.");
        Equal("panel.id", PanelKey(windowA).id, "applied panel id is used by PanelKey.");

        Equal("guid.b", PanelKey(windowB).owner, "applying A cannot change B in the same assembly");
        Chainloader.PluginInfos.Remove("guid.b");
        var solo = CreateWindowCore("panel-solo");
        Equal("guid.a", PanelKey(solo).owner, "single plugin in the window assembly resolves its GUID.");

        Chainloader.PluginInfos.Clear();
        var none = CreateWindowCore("panel-none");
        Equal(typeof(UiLayoutRuntime).Assembly.GetName().Name, PanelKey(none).owner,
            "missing plugin metadata falls back to the assembly name.");
    }

    private static void LayoutRootUsesVisiblePanelForDualNav()
    {
        var go = new GameObject("dual-nav", typeof(RectTransform));
        var dual = go.AddComponent<UiDualNavWindow>();
        var outer = (RectTransform)dual.transform;
        var visibleGo = new GameObject("visible-shell", typeof(RectTransform));
        var visible = (RectTransform)visibleGo.transform;
        visible.SetParent(outer, false);
        dual.VisiblePanelRoot = visible;
        dual.SetTitle("mod.title.key");

        var controls = UiLayoutRuntime.Apply(dual,
            Panel("owner.a", "dual-panel",
                Node("$", "", "window", created: false, fields: new[] { "rect", "text" }, text: "Dual title", w: 640f, h: 480f),
                Node("ctrl", "$", "button", created: true)),
            isPreview: true);

        Equal(640f, visible.sizeDelta.x, "dual-nav root rect writes the visible panel root width.");
        Equal(480f, visible.sizeDelta.y, "dual-nav root rect writes the visible panel root height.");
        Equal(0f, outer.sizeDelta.x, "dual-nav root layout leaves the outer wrapper width unchanged.");
        Equal(0f, outer.sizeDelta.y, "dual-nav root layout leaves the outer wrapper height unchanged.");
        True(controls["ctrl"].parent == visible, "dual-nav generated controls parent under the visible panel root.");
        Equal("Dual title", dual.Title, "dual-nav root text routes through UiWindow.SetTitle.");

        True(dual.HasLayoutSize, "opening must preserve the configured size");
        UiLayoutRuntime.Apply(dual, Panel("owner.a", "dual-panel"), isPreview: true);
        Equal("mod.title.key", dual.Title, "preview undo restores the original localization key");
        False(dual.HasLayoutSize, "preview undo restores native sizing");

        var ordinary = CreateWindowCore("ordinary-window");
        var ordinaryRoot = (RectTransform)ordinary.transform;
        UiLayoutRuntime.Apply(ordinary,
            Panel("owner.b", "ordinary-panel",
                Node("$", "", "window", created: false, fields: new[] { "rect" }, w: 320f, h: 200f)),
            isPreview: true);
        Equal(320f, ordinaryRoot.sizeDelta.x, "ordinary window root layout keeps writing window.transform width.");
        Equal(200f, ordinaryRoot.sizeDelta.y, "ordinary window root layout keeps writing window.transform height.");
        UiLayoutRuntime.Apply(ordinary, Panel("owner.b", "ordinary-panel"), isPreview: true);
        Equal(0f, ordinaryRoot.sizeDelta.x, "undo restores the ordinary window width");
        Equal("mod.title.key", dual.Title, "another preview cannot change the dual window title");
    }


    private static void PublicLayoutApiRoundTrip()
    {
        var mod = new ModContext("owner.panel");
        var panel = Panel("owner.panel", "panel.id",
            Node("$", "", "window", created: false),
            Node("ctrl", "$", "button", created: true, text: "Apply"));
        var json = ToJson(new UiDesign { panels = new[] { panel } });
        panel.owner = "";
        var localJson = ToJson(new UiDesign { panels = new[] { panel } });
        var panelId = mod.RegisterPanel(localJson);
        Equal("panel.id", panelId, "reuse panel identity from JSON");
        var other = new ModContext("other");
        Expect<ArgumentException>(() => other.RegisterPanel(json), "foreign owner");

        var window = CreateWindowCore("public-panel");
        Expect<InvalidOperationException>(() => window.ApplyPanel(panelId), "unowned window");
        window.Owner = other;
        Expect<KeyNotFoundException>(() => window.ApplyPanel(panelId), "other owner cannot read registered panel");
        window.Owner = mod;
        var controls = window.ApplyPanel(panelId);
        True(controls.TryGetValue("ctrl", out var control), "ApplyPanel returns the generated control.");
        var label = control!.GetComponentInChildren<Text>(true);
        True(label != null && label.text == "Apply", "generated button creates its label text.");
        Equal("owner.panel", PanelKey(window).owner, "public apply stores the declared owner.");
        Equal("panel.id", PanelKey(window).id, "public apply stores the declared panel id.");

        panel.nodes[1].text = "Other";
        other.RegisterPanel(ToJson(new UiDesign { panels = new[] { panel } }));
        var peer = CreateWindowCore("peer");
        peer.Owner = other;
        Equal("Other", peer.ApplyPanel(panelId)["ctrl"].GetComponentInChildren<Text>(true)!.text, "same local panel id under another owner");
        Equal("Apply", label!.text, "the existing window keeps its own binding");
        var direct = CreateWindowCore("direct-panel");
        Expect<System.IO.InvalidDataException>(() => direct.ApplyLayout(localJson), "no owner on either side");
        direct.Owner = mod;
        True(direct.ApplyLayout(localJson).ContainsKey("ctrl"), "inherit owner from window");
        var directControls = direct.ApplyLayout(json);
        True(directControls.ContainsKey("ctrl"), "ApplyLayout parses and applies the JSON design.");
    }

    private static void Expect<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + message);
    }

    private static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void False(bool condition, string message)
    {
        if (condition) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException(message + " Expected: " + expected + ", actual: " + actual);
    }
}
