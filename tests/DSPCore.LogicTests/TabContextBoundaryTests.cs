using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static class TabContextBoundaryTests
{
    public static void Run()
    {
        foreach (Action scenario in new Action[] { ModContextTabAndKeyGuards, TabRegistryCrossModIdentity, TabRegistrationOrderAndLegacySlots, VanillaTabGrid, KeyBindRegistryValidation })
        {
            DspCore.ResetForTests();
            try { scenario(); }
            finally { DspCore.ResetForTests(); }
        }
    }

    private static void ModContextTabAndKeyGuards()
    {
        var root = Path.Combine(Path.GetTempPath(), "dspcore-tab-tests");
        var context = new ModContext("mod.a", ModKind.Standard, root, typeof(TabContextBoundaryTests).Assembly, null);

        var virtualSlot = context.RegisterTab("machines", "tab.title", "Assets/icons/tab.png");
        var virtualTab = DspCore.Tabs.GetAll().Single(tab => tab.Id == "machines");
        True(DspCore.Tabs.TryGetSlot("machines", out var resolved) && resolved == virtualSlot, "virtual tab registered");
        Equal("tab.title", virtualTab.Title, "virtual tab keeps title key");
        Equal("mod.a.icon.tab.machines", virtualTab.IconId, "virtual tab derived icon id");
        True(DspCore.Icons.TryGet(virtualTab.IconId, out var virtualIcon), "virtual icon registered");
        Equal("Assets/icons/tab.png", virtualIcon.AssetPath, "virtual icon keeps raw asset path");
        Equal("Assets/icons/tab.png", virtualIcon.VirtualPath, "virtual icon keeps virtual path");

        context.RegisterTab("swapped", "Assets/icons/swapped.png", "tab.swapped");
        var swappedTab = DspCore.Tabs.GetAll().Single(tab => tab.Id == "swapped");
        Equal("Assets/icons/swapped.png", swappedTab.Title, "path-like title stays in the title position");
        Equal("tab.swapped", swappedTab.IconId, "icon argument stays in the icon position");
        False(DspCore.Icons.TryGet("mod.a.icon.tab.swapped", out _), "a title cannot cause an icon import");

        var version = DspCore.Tabs.Version;
        Throws<ArgumentException>(() => context.RegisterTab("mod.b:machines", "bad", "Assets/icons/bad.png"), "local id cannot impersonate another owner");
        Equal(version, DspCore.Tabs.Version, "rejected id leaves tab snapshot intact");
        False(DspCore.Icons.TryGet("mod.a.icon.tab.mod.b:machines", out _), "rejected id leaves icons intact");
        False(TabSlot.TryGet("mod.b:machines", out _), "qualified lookup never borrows a unique short id");
        False(DspCore.Tabs.TryGetSlot("mod.b", "machines", out _), "owner lookup never borrows a unique short id");

        DspCore.Icons.Register(new IconDescriptor("mod.a:registered", "mod.a", "Assets/icons/registered.png"));
        context.RegisterTab("registered", "tab.registered", "mod.a:registered");
        var registeredTab = DspCore.Tabs.GetAll().Single(tab => tab.Id == "registered");
        Equal("mod.a:registered", registeredTab.IconId, "registered icon id preserved");
        False(DspCore.Icons.TryGet("mod.a.icon.tab.registered", out _), "registered icon is not re-imported as file");

        context.RegisterTab("file", "tab.file", "icons/tab.png");
        var fileTab = DspCore.Tabs.GetAll().Single(tab => tab.Id == "file");
        Equal("mod.a.icon.tab.file", fileTab.IconId, "file tab derived icon id");
        True(DspCore.Icons.TryGet(fileTab.IconId, out var fileIcon), "file icon registered");
        Equal("icons/tab.png", fileIcon.VirtualPath, "file icon keeps relative virtual path");
        True(fileIcon.AssetPath.EndsWith("icons/tab.png", StringComparison.Ordinal), "file icon resolved below root");

        Throws<ArgumentNullException>(() => context.RegisterTab("bad-null-title", null!, "icon.id"), "null title rejected");
        Throws<ArgumentNullException>(() => context.RegisterTab("bad-null-icon", "tab.bad", null!), "null icon rejected");
        Throws<ArgumentException>(() => context.RegisterTab(" ", "tab.bad", "icon.id"), "blank id rejected");

        Equal("mod.a:tick", ModContext.QualifySimulationKey("mod.a", "tick"), "local key qualified");
        Equal("mod.a:tick", ModContext.QualifySimulationKey("mod.a", "mod.a:tick"), "own qualified key preserved");
        Equal("mod.a:other:flag", ModContext.QualifySimulationKey("mod.a", "other:flag"), "foreign prefix is not trusted");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", null!), "null simulation key rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", " "), "blank simulation key rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", ":"), "separator-only key rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", ":bad"), "leading separator rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", "bad:"), "trailing separator rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", "bad::key"), "empty segment rejected");
        Throws<ArgumentException>(() => ModContext.QualifySimulationKey("mod.a", "mod.a:"), "prefix-only key rejected");

        Throws<ArgumentNullException>(() => ModExtensions.CreateMegaStructure(null!, "key", "name"), "missing owner rejected");
        Throws<ArgumentException>(() => context.RegisterVirtualStatSource(null!, 0, "orbit"), "null virtual source key rejected");
        Throws<ArgumentException>(() => context.CreateMegaStructure(" ", "name"), "blank structure key rejected");
        Throws<ArgumentException>(() => context.CreateMegaStructure("key", " "), "blank structure display name rejected");
        Throws<ArgumentNullException>(() => context.RegisterLogisticsShipModifier("id", null!), "null ship modifier rejected");
        Throws<ArgumentNullException>(() => context.RegisterSiloAmmoOverride("id", null!), "null silo resolver rejected");
        Throws<ArgumentNullException>(() => context.RegisterStarmapToggle("id", "label", null!), "null starmap callback rejected");
        Throws<ArgumentNullException>(() => context.RegisterStarmapCursorInfo("id", null!), "null cursor formatter rejected");
        Throws<ArgumentException>(() => context.RegisterProfilerEntry("id", " ", null), "blank profiler display name rejected");

        True(DspCore.Tabs.TryGetSlot("machines", out _), "short tab id remains resolvable");
        var cell = virtualSlot.GridIndex(2, 3);
        var peer = new ModContext("mod.b", ModKind.Standard, root, typeof(TabContextBoundaryTests).Assembly, null);
        var peerSlot = peer.RegisterTab("machines", "tab.peer", "Assets/icons/other.png");
        False(TabSlot.TryGet("machines", out _), "late owner invalidates cached unique short id");
        True(TabSlot.TryGet("mod.a:machines", out var original), "existing layout resolves by owner");
        Equal(cell, original.GridIndex(2, 3), "old cell remains addressable");
        True(cell != peerSlot.GridIndex(2, 3), "same row and column on another page cannot alias");
    }

    private static void TabRegistryCrossModIdentity()
    {
        var tabs = new TabRegistry();
        var initialVersion = tabs.Version;
        Throws<ArgumentNullException>(() => tabs.AddTab(null!), "null tab descriptor rejected");
        Throws<ArgumentException>(() => tabs.AddTab(new CoreTabDescriptor(" ", "mod.a", "Title", "icon")), "blank tab id rejected");
        Throws<ArgumentException>(() => tabs.AddTab(new CoreTabDescriptor("id", " ", "Title", "icon")), "blank tab owner rejected");
        Equal(initialVersion, tabs.Version, "invalid tab registrations do not bump version");
        Equal(0, tabs.GetAll().Count, "invalid tab registrations leave registry empty");

        var slotA = tabs.AddTab(new CoreTabDescriptor("shared", "mod.a", "Title A", "icon.a"));
        var afterA = tabs.Version;
        True(tabs.TryGetSlot("shared", out var unique) && unique == slotA, "cache unique short lookup before peer loads");
        var slotB = tabs.AddTab(new CoreTabDescriptor("shared", "mod.b", "Title B", "icon.b"));
        True(slotA.Value != slotB.Value, "same short id in different mods gets distinct slots");
        Equal(2, tabs.GetAll().Count, "both mod tabs retained");
        False(tabs.TryGetSlot("shared", out _), "ambiguous short id does not resolve");
        True(tabs.TryGetSlot("mod.a", "shared", out var resolvedA) && resolvedA.Value == slotA.Value, "owner lookup resolves mod.a tab");
        True(tabs.TryGetSlot("mod.b", "shared", out var resolvedB) && resolvedB.Value == slotB.Value, "owner lookup resolves mod.b tab");
        True(tabs.TryGetSlot("mod.b:shared", out var qualifiedB) && qualifiedB.Value == slotB.Value, "qualified id resolves mod.b tab");
        True(tabs.TryGetSlot("mod.a:shared", out var qualifiedA) && qualifiedA.Value == slotA.Value, "qualified id resolves mod.a tab");
        Equal("mod.a", tabs.GetAll()[0].OwnerModGuid, "first registered tab stays first");
        Equal(afterA + 1, tabs.Version, "adding second mod tab bumps version");

        var replaced = tabs.AddTab(new CoreTabDescriptor("shared", "mod.a", "Title A2", "icon.a2"));
        Equal("mod.a", tabs.GetAll()[0].OwnerModGuid, "replacement keeps its original position");
        False(tabs.TryGetSlot("shared", out _), "replacement keeps short id ambiguous");
        True(tabs.TryGetSlot("mod.a:shared", out var updated) && updated == slotA, "external layout still targets original slot");
        Equal(slotA.Value, replaced.Value, "same mod replacement keeps slot");
        Equal(2, tabs.GetAll().Count, "same mod replacement does not add entry");
        Equal("Title A2", tabs.GetAll().Single(tab => tab.OwnerModGuid == "mod.a").Title, "same mod replacement updates descriptor");
        True(tabs.TryGetSlot("mod.b", "shared", out var untouchedB) && untouchedB.Value == slotB.Value, "other mod tab unchanged");
        Equal(afterA + 2, tabs.Version, "replacement bumps version for late picker refresh");
    }

    private static void TabRegistrationOrderAndLegacySlots()
    {
        var tabs = new TabRegistry();
        var first = tabs.AddTab(new CoreTabDescriptor("z", "mod.b", "First", ""));
        var legacy = new CoreTabDescriptor("mod.a:a", "legacy", "Imported", "");
        True(tabs.TryAdopt(legacy, 100), "legacy tab retains an existing slot");
        False(tabs.TryGetSlot("mod.a:a", out _), "a legacy raw id cannot impersonate a qualified lookup");
        True(tabs.TryGetSlot("legacy", "mod.a:a", out var adopted) && adopted.Value == 100, "legacy lookup keeps the raw id");
        True(tabs.TryGetSlot("legacy:mod.a:a", out var qualified) && qualified == adopted, "qualified lookup splits only at the owner");
        var last = tabs.AddTab(new CoreTabDescriptor("a", "mod.a", "Last", ""));
        True(tabs.TryGetSlot("mod.a:a", out var exact) && exact == last, "qualified page beats a legacy raw id");
        True(last.Value > 100, "new native slot respects the adopted range");
        True(tabs.TryAdopt(new CoreTabDescriptor("b", "legacy", "Late import", ""), 99), "late import can retain an earlier free slot");
        var before = tabs.GetRegistrations();
        tabs.AddTab(new CoreTabDescriptor("z", "mod.b", "Updated", ""));
        var buttons = tabs.GetRegistrations();
        Equal("First", before[0].Descriptor.Title, "open snapshot keeps old title");
        Equal("Updated", buttons[0].Descriptor.Title, "next picker refresh sees replacement");
        True(buttons.Select(tab => tab.Slot.Value).SequenceEqual(new[] { first.Value, 100, last.Value, 99 }), "picker order follows first registration across native and imported slots");
        True(tabs.GetAll().Select(tab => tab.Title).SequenceEqual(new[] { "Updated", "Imported", "Last", "Late import" }), "descriptor order matches picker order");
    }

    private static void VanillaTabGrid()
    {
        Equal(1101, TabSlot.Vanilla(1).GridIndex(1, 1), "first vanilla cell");
        Equal(2999, TabSlot.Vanilla(2).GridIndex(9, 99), "last vanilla cell");
        Throws<ArgumentOutOfRangeException>(() => TabSlot.Vanilla(0), "zero is not a vanilla page");
        Throws<ArgumentOutOfRangeException>(() => TabSlot.Vanilla(3), "custom slots require registration");
        Throws<ArgumentOutOfRangeException>(() => TabSlot.Vanilla(1).GridIndex(10, 1), "row cannot carry into page");
        Throws<ArgumentOutOfRangeException>(() => TabSlot.Vanilla(2).GridIndex(1, 100), "column cannot carry into row");
    }

    private static void KeyBindRegistryValidation()
    {
        var keys = DspCore.KeyBinds;
        var initialVersion = keys.Version;
        Throws<ArgumentNullException>(() => keys.Register(null!), "null key descriptor rejected");
        Throws<ArgumentException>(() => keys.Register(new KeyBindDescriptor(" ", "mod.a", "Name", "F1")), "blank key id rejected");
        Throws<ArgumentException>(() => keys.Register(new KeyBindDescriptor("id", " ", "Name", "F1")), "blank key owner rejected");
        Equal(initialVersion, keys.Version, "invalid key registrations do not bump version");
        Equal(0, keys.GetAll().Count, "invalid key registrations leave snapshot empty");

        keys.Register(new KeyBindDescriptor("shared", "mod.a", "A", "F1"));
        var afterA = keys.Version;
        keys.Register(new KeyBindDescriptor("shared", "mod.b", "B", "F2"));
        Equal(2, keys.GetAll().Count, "same key id across mods remains independent");
        True(keys.GetAll().Any(item => item.OwnerModGuid == "mod.a" && item.DisplayName == "A"), "mod.a key retained");
        True(keys.GetAll().Any(item => item.OwnerModGuid == "mod.b" && item.DisplayName == "B"), "mod.b key retained");
        Equal(afterA + 1, keys.Version, "second mod key bumps version");

        var menu = KeyBinds.GetAll();
        keys.Register(new KeyBindDescriptor("shared", "mod.a", "A2", "F3"));
        Equal("F1", menu.Single(key => key.OwnerModGuid == "mod.a").DefaultKey, "open menu snapshot survives replacement");
        Equal("F3", KeyBinds.GetAll().Single(key => key.OwnerModGuid == "mod.a").DefaultKey, "refreshed menu sees new key");
        Equal("F2", KeyBinds.GetAll().Single(key => key.OwnerModGuid == "mod.b").DefaultKey, "peer binding stays independent");
        Equal(2, keys.GetAll().Count, "same mod key replacement does not duplicate");
        Equal(1, keys.GetAll().Count(item => item.OwnerModGuid == "mod.a"), "mod.a key replaced once");
        Equal("A2", keys.GetAll().Single(item => item.OwnerModGuid == "mod.a").DisplayName, "mod.a replacement descriptor used");
        Equal(afterA + 2, keys.Version, "same mod key replacement bumps version");
    }


    private static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void False(bool condition, string message) => True(!condition, message);

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
        }
    }

    private static void Throws<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}");
        }

        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}");
    }
}
