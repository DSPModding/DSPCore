using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore.LogicTests
{

internal static partial class Program
{
    private static void KeyBindBuildBarOrderTests()
    {
        KeyBindGatingModifiersAndOrderTests();
        BuildBarCategory9OrderAndMigrationTests();
        BuildBarSaveReadRejectsOutOfBounds();
    }

    private static void KeyBindGatingModifiersAndOrderTests()
    {
        ResetKeyBindTestState();
        KeyBindRuntime.EnsureRegisteredToVanilla();
        KeyBindRuntime.EnsureRuntimeArrays();

        var alphaHits = 0;
        var betaHits = 0;
        var comboReleaseHits = 0;
        var modifierReleaseHits = 0;
        var modifierPressHits = 0;
        var zetaHits = 0;

        DspCore.Bind("mod.alpha", ModKind.Standard).BindKey("activate", "Alpha Activate", "Ctrl+K", () => alphaHits++);
        DspCore.Bind("mod.beta", ModKind.Standard).BindKey("release", "Beta Release", "K", () => betaHits++, options => options.Action = CoreKeyAction.Release);
        DspCore.Bind("mod.gamma", ModKind.Standard).BindKey("combo-release", "Gamma Combo Release", "Ctrl+J", () => comboReleaseHits++, options => options.Action = CoreKeyAction.Release);
        DspCore.Bind("mod.delta", ModKind.Standard).BindKey("modifier-release", "Delta Modifier Release", "LeftAlt", () => modifierReleaseHits++, options => options.Action = CoreKeyAction.Release);
        DspCore.Bind("mod.epsilon", ModKind.Standard).BindKey("modifier-press", "Epsilon Modifier Press", "LeftAlt", () => modifierPressHits++);
        DspCore.KeyBinds.Register(new KeyBindDescriptor("modifier-hold", "mod.zeta", "Zeta Modifier Hold", "LeftControl", CoreKeyAction.Hold));
        KeyBindRuntime.EnsureRegisteredToVanilla();
        KeyBindRuntime.EnsureRuntimeArrays();

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Press(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, alphaHits, "declared modifier press triggers");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Hold(KeyCode.LeftShift);
        Input.Press(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, alphaHits, "extra modifier suppresses press");

        Input.Reset();
        Input.Press(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, alphaHits, "missing modifier suppresses press");

        Input.Reset();
        Input.Release(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, betaHits, "plain release triggers");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Press(KeyCode.K);
        Input.Release(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, betaHits, "extra modifier suppresses release");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Press(KeyCode.K);
        Input.Release(KeyCode.LeftControl);
        KeyBindRuntime.Update();
        Equal(1, betaHits, "releasing a modifier does not trigger an unmodified release binding");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Hold(KeyCode.J);
        Input.Release(KeyCode.LeftControl);
        KeyBindRuntime.Update();
        Equal(1, comboReleaseHits, "declared modifier release triggers while primary key is held");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Hold(KeyCode.LeftShift);
        Input.Hold(KeyCode.J);
        Input.Release(KeyCode.LeftControl);
        KeyBindRuntime.Update();
        Equal(1, comboReleaseHits, "extra modifier suppresses declared modifier release");

        Input.Reset();
        Input.Hold(KeyCode.LeftShift);
        Input.Press(KeyCode.LeftAlt);
        KeyBindRuntime.Update();
        Equal(0, modifierPressHits, "extra modifier suppresses modifier-key press");

        Input.Reset();
        Input.Press(KeyCode.LeftAlt);
        KeyBindRuntime.Update();
        Equal(1, modifierPressHits, "modifier key press allows its own modifier bit");

        Input.Reset();
        Input.Hold(KeyCode.LeftShift);
        Input.Hold(KeyCode.LeftAlt);
        Input.Release(KeyCode.LeftAlt);
        KeyBindRuntime.Update();
        Equal(0, modifierReleaseHits, "extra modifier suppresses modifier-key release");

        Input.Reset();
        Input.Hold(KeyCode.LeftAlt);
        Input.Release(KeyCode.LeftAlt);
        KeyBindRuntime.Update();
        Equal(1, modifierReleaseHits, "modifier key release allows its own modifier bit");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        True(KeyBindRuntime.IsHeld("modifier-hold", KeyCode.LeftControl), "modifier-key hold allows its own bit");
        Input.Hold(KeyCode.LeftShift);
        False(KeyBindRuntime.IsHeld("modifier-hold", KeyCode.LeftControl), "modifier-key hold rejects extra modifiers");

        DSPGame.IsMenuDemo = true;
        DspCore.Bind("mod.menu", ModKind.Standard).BindKey("menu-key", "Menu Key", "F8", () => zetaHits++);
        True(DSPGame.key.builtinKeys.Any(key => key.name == "DSPCore.mod.menu.menu-key"), "menu still registers builtin key");

        Input.Reset();
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(0, zetaHits, "menu demo suppresses callback");

        Input.Reset();
        DSPGame.IsMenuDemo = false;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(1, zetaHits, "gameplay triggers callback");

        Input.Reset();
        DSPGame.IsCombatCutscene = true;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(1, zetaHits, "combat cutscene suppresses callback");

        Input.Reset();
        DSPGame.IsCombatCutscene = false;
        DSPGame.LoadDemoIndex = 1;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(1, zetaHits, "demo index suppresses callback");

        Input.Reset();
        DSPGame.LoadDemoIndex = 0;
        GameMain.isRunning = false;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(1, zetaHits, "non-running game suppresses callback");

        Input.Reset();
        GameMain.isRunning = true;
        var savedData = GameMain.data;
        GameMain.data = null;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(1, zetaHits, "missing GameMain data suppresses callback");

        Input.Reset();
        GameMain.data = savedData;
        Input.Press(KeyCode.F8);
        KeyBindRuntime.Update();
        Equal(2, zetaHits, "gameplay resumes callbacks");

        Input.Reset();
        DSPGame.IsMenuDemo = true;
        Input.Hold(KeyCode.LeftControl);
        False(KeyBindRuntime.IsHeld("modifier-hold", KeyCode.LeftControl), "menu suppresses hold queries");

        KeyBindSavedOverridesSurviveReversedRegistrationOrder();
    }

    private static void KeyBindSavedOverridesSurviveReversedRegistrationOrder()
    {
        ResetKeyBindTestState();
        var directory = Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "keybinds.dat");
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write(1);
            writer.Write(2);
            WriteKeySave(writer, "DSPCore.mod.alpha.activate", 900, (int)KeyCode.P, 2, true);
            WriteKeySave(writer, "DSPCore.mod.beta.release", 901, (int)KeyCode.L, 1, true);
        }

        var alphaHits = 0;
        var betaHits = 0;
        DspCore.Bind("mod.alpha", ModKind.Standard).BindKey("activate", "Alpha", "Ctrl+K", () => alphaHits++);
        DspCore.Bind("mod.beta", ModKind.Standard).BindKey("release", "Beta", "K", () => betaHits++, options => options.Action = CoreKeyAction.Release);
        KeyBindRuntime.EnsureRuntimeArrays();
        var alphaId = FindBuiltinKeyId("DSPCore.mod.alpha.activate");
        var betaId = FindBuiltinKeyId("DSPCore.mod.beta.release");
        Equal((int)KeyCode.P, VFInput.override_keys[alphaId].keyCode, "alpha override restored");
        Equal((byte)2, VFInput.override_keys[alphaId].modifier, "alpha override modifier restored");
        Equal((int)KeyCode.L, VFInput.override_keys[betaId].keyCode, "beta override restored");
        Equal((byte)1, VFInput.override_keys[betaId].modifier, "beta override modifier restored");

        KeyBindRuntime.SaveCustomKeys();
        ResetKeyBindTestState();
        var reverseAlphaHits = 0;
        var reverseBetaHits = 0;
        DspCore.Bind("mod.beta", ModKind.Standard).BindKey("release", "Beta", "K", () => reverseBetaHits++, options => options.Action = CoreKeyAction.Release);
        DspCore.Bind("mod.alpha", ModKind.Standard).BindKey("activate", "Alpha", "Ctrl+K", () => reverseAlphaHits++);
        KeyBindRuntime.EnsureRuntimeArrays();
        var reverseAlphaId = FindBuiltinKeyId("DSPCore.mod.alpha.activate");
        var reverseBetaId = FindBuiltinKeyId("DSPCore.mod.beta.release");
        Equal((int)KeyCode.P, VFInput.override_keys[reverseAlphaId].keyCode, "out-of-order alpha override restored");
        Equal((int)KeyCode.L, VFInput.override_keys[reverseBetaId].keyCode, "out-of-order beta override restored");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Press(KeyCode.P);
        KeyBindRuntime.Update();
        Equal(1, reverseAlphaHits, "restored override triggers callback");

        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        Input.Press(KeyCode.K);
        KeyBindRuntime.Update();
        Equal(1, reverseAlphaHits, "default key no longer triggers after override");

        Input.Reset();
        Input.Hold(KeyCode.LeftShift);
        Input.Hold(KeyCode.L);
        Input.Release(KeyCode.L);
        KeyBindRuntime.Update();
        Equal(1, reverseBetaHits, "restored release override triggers callback");
        Equal((0, 0), (alphaHits, betaHits), "reloaded overrides never dispatch into the old session");
        Equal(1, reverseAlphaHits, "beta release cannot retrigger alpha");
    }

    private static void BuildBarSaveReadRejectsOutOfBounds()
    {
        ResetBuildBarTestState(sandbox: false);
        var current = new BuildBarSlot(3, 1, 2);
        True(current.SetPlayerOverride(1001), "customize active save");
        BuildBarRuntime.Apply();
        var projected = UIBuildMenu.protos[3, 2];
        Equal(1001, projected.ID, "active save visible before import");

        static void Import(int count, params (int category, int row, int index, int item)[] entries)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(1);
                writer.Write(count);
                foreach (var entry in entries)
                {
                    writer.Write(entry.category);
                    writer.Write(entry.row);
                    writer.Write(entry.index);
                    writer.Write(entry.item);
                }
            }
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            new BuildBarSaveHandler().Import(reader);
        }

        void RejectSave(Action load, string reason)
        {
            Expect<InvalidDataException>(load, reason);
            var overrides = DspCore.BuildBar.GetPlayerOverrides();
            Equal(1, overrides.Count, reason + " cannot leave partial entries");
            Equal(1001, overrides[current], reason + " cannot erase previous save");
            True(ReferenceEquals(projected, UIBuildMenu.protos[3, 2]), reason + " cannot clear visible slot");
        }

        RejectSave(() => Import(1), "truncated save");
        RejectSave(() => Import(1, (16, 1, 1, 1002)), "category 16");
        RejectSave(() => Import(1, (10, 2, 1, 1002)), "extended category 10");
        RejectSave(() => Import(1, (9, 65, 1, 1002)), "extended row 65");
        RejectSave(() => Import(1, (1, 1, 13, 1002)), "index 13");
        RejectSave(() => Import(2, (3, 1, 2, 0), (3, 1, 3, -1)), "negative item after valid clear");
        RejectSave(() => Import(2, (1, 1, 1, 1001), (1, 1, 1, 1002)), "duplicate slot");
        Import(1, (15, 1, 12, 1002));
        Equal(1002, DspCore.BuildBar.GetPlayerOverrides()[new BuildBarSlot(15, 1, 12)], "vanilla coordinates survive decoding");
        Import(1, (9, 64, 12, 0));
        var restored = DspCore.BuildBar.GetPlayerOverrides();
        Equal(1, restored.Count, "next save replaces all prior overrides");
        Equal(0, restored[new BuildBarSlot(9, 64, 12)], "explicit clear survives import");
        ResetBuildBarTestState(sandbox: false);
    }


    private static void BuildBarCategory9OrderAndMigrationTests()
    {
        ResetBuildBarTestState(sandbox: true);
        var foundation = LDB.items.Select(1131)!;
        var sandboxItem = LDB.items.Select(1132)!;
        var alphaItem = LDB.items.Select(1001)!;
        var betaItem = LDB.items.Select(1002)!;
        var gammaItem = LDB.items.Select(2001)!;

        BuildBarRuntime.Apply();
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "foundation preserved without override");
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 2]), "sandbox category 9 slot preserved");
        True(UIBuildMenu.protos[9, 3] == null, "inactive category 9 slot empty");

        var slot2 = new BuildBarSlot(9, 1, 2);
        True(DspCore.BuildBar.SetPlayerOverride(slot2, alphaItem.ID), "category 9 override accepted");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(alphaItem, UIBuildMenu.protos[9, 2]), "override projected to active category 9 slot");
        True(UIBuildMenu.protos[9, 3] == null, "migration pair stays single-slot");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "foundation preserved beside category 9 override");

        GameMain.sandboxToolsEnabled = false;
        GameMain.data!.gameDesc.isSandboxMode = false;
        UIRoot.instance!.uiGame.replicator.isInstantItem = false;
        UIBuildMenu.protos[9, 3] = UIBuildMenu.protos[9, 2];
        UIBuildMenu.protos[9, 2] = null!;

        True(DspCore.BuildBar.ClearPlayerOverride(slot2), "category 9 override cleared");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 3]), "original category 9 item restored to non-sandbox slot");
        True(UIBuildMenu.protos[9, 2] == null, "old category 9 slot cleared after migration");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "foundation still preserved after migration");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 3]), "restoration is idempotent");
        True(UIBuildMenu.protos[9, 2] == null, "idempotent restore keeps old slot empty");

        var slot3 = new BuildBarSlot(9, 1, 3);
        True(DspCore.BuildBar.SetPlayerOverride(slot3, 0), "category 9 clear override accepted");
        BuildBarRuntime.Apply();
        True(UIBuildMenu.protos[9, 2] == null && UIBuildMenu.protos[9, 3] == null, "category 9 clear empties migration pair");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "foundation survives category 9 clear");
        True(DspCore.BuildBar.ClearPlayerOverride(slot3), "category 9 clear override removed");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 3]), "original item restored after clear override removal");
        True(UIBuildMenu.protos[9, 2] == null, "cleared sibling stays empty after restore");

        GameMain.sandboxToolsEnabled = true;
        GameMain.data!.gameDesc.isSandboxMode = true;
        UIRoot.instance!.uiGame.replicator.isInstantItem = true;
        UIBuildMenu.protos[9, 2] = UIBuildMenu.protos[9, 3];
        UIBuildMenu.protos[9, 3] = null!;
        True(DspCore.BuildBar.SetPlayerOverride(slot3, 0), "inactive-slot clear override accepted");
        BuildBarRuntime.Apply();
        True(UIBuildMenu.protos[9, 2] == null && UIBuildMenu.protos[9, 3] == null, "inactive-slot clear still clears migration pair");
        True(DspCore.BuildBar.ClearPlayerOverride(slot3), "inactive-slot clear override removed");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 2]), "original item restored to sandbox slot 2");
        True(UIBuildMenu.protos[9, 3] == null, "inactive sandbox slot stays empty");

        ResetBuildBarTestState(sandbox: true);
        foundation = LDB.items.Select(1131)!;
        sandboxItem = LDB.items.Select(1132)!;
        alphaItem = LDB.items.Select(1001)!;
        betaItem = LDB.items.Select(1002)!;
        gammaItem = LDB.items.Select(2001)!;

        True(DspCore.BuildBar.BindQuickBar(new BuildBarSlot(9, 1, 2), betaItem.ID), "mod beta binds category 9 pair");
        True(DspCore.BuildBar.BindQuickBar(new BuildBarSlot(1, 1, 1), gammaItem.ID), "mod alpha binds normal slot");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(betaItem, UIBuildMenu.protos[9, 2]), "author category 9 binding projected");
        True(UIBuildMenu.protos[9, 3] == null, "author category 9 binding stays single-slot");
        True(ReferenceEquals(gammaItem, UIBuildMenu.protos[1, 1]), "normal author binding projected");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(betaItem, UIBuildMenu.protos[9, 2]), "author category 9 binding idempotent");
        True(UIBuildMenu.protos[9, 3] == null, "author category 9 binding does not duplicate");

        var overrides = new Dictionary<BuildBarSlot, int>
        {
            [new BuildBarSlot(9, 1, 2)] = alphaItem.ID,
            [new BuildBarSlot(9, 1, 4)] = 0,
            [new BuildBarSlot(1, 1, 1)] = 0
        };
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                BuildBarSave.Write(writer, overrides);
            }

            stream.Position = 0;
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
            var restored = BuildBarSave.Read(reader);
            Equal(3, restored.Count, "category 9 overrides round-trip");
            Equal(alphaItem.ID, restored[new BuildBarSlot(9, 1, 2)], "category 9 item override round-trip");
            Equal(0, restored[new BuildBarSlot(9, 1, 4)], "category 9 clear override round-trip");
            Equal(0, restored[new BuildBarSlot(1, 1, 1)], "normal clear override round-trip");
            BuildBarSave.Apply(restored);
        }

        BuildBarRuntime.Apply();
        True(ReferenceEquals(alphaItem, UIBuildMenu.protos[9, 2]), "restored override wins over author category 9 binding");
        True(UIBuildMenu.protos[9, 3] == null, "restored category 9 override stays single-slot");
        True(UIBuildMenu.protos[9, 4] == null, "restored category 9 clear applied");
        True(UIBuildMenu.protos[1, 1] == null, "restored normal clear applied");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "foundation preserved after saved override round-trip");

        ResetBuildBarTestState(sandbox: false);
        foundation = LDB.items.Select(1131)!;
        sandboxItem = LDB.items.Select(1132)!;
        alphaItem = LDB.items.Select(1001)!;
        gammaItem = LDB.items.Select(2001)!;
        var configDir = Directory.CreateDirectory(Path.Combine(BepInEx.Paths.ConfigPath, "RebindBuildBar"));
        File.WriteAllText(
            Path.Combine(configDir.FullName, "CustomBarBind.cfg"),
            "[BuildBarBinds]\n101 = 2001\n901 = 1131\n902 = 1002\n");
        var handler = new BuildBarSaveHandler();
        handler.IntoOtherSave();
        var imported = DspCore.BuildBar.GetPlayerOverrides();
        Equal(1, imported.Count, "legacy import keeps only ordinary categories");
        Equal(gammaItem.ID, imported[new BuildBarSlot(1, 1, 1)], "legacy category 1 binding imported");
        False(imported.ContainsKey(new BuildBarSlot(9, 1, 1)), "legacy category 9 foundation binding ignored");
        False(imported.ContainsKey(new BuildBarSlot(9, 1, 2)), "legacy category 9 sandbox binding ignored");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "legacy import preserves foundation");
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 3]), "legacy import preserves non-sandbox category 9 slot");

        ResetBuildBarTestState(sandbox: false);
        foundation = LDB.items.Select(1131)!;
        sandboxItem = LDB.items.Select(1132)!;
        alphaItem = LDB.items.Select(1001)!;
        var menu = CreateBuildMenu(9);
        menu.childButtons[4].gameObject.SetActive(false);
        UIBuildMenu.protos[9, 4] = alphaItem;
        menu.childButtons[4].isPointerEnter = true;
        Input.Reset();
        Input.Hold(KeyCode.LeftControl);
        BuildBarRuntime.RefreshExtendedRows(menu);
        True(menu.childButtons[4].gameObject.activeSelf, "category 9 reassign reveals hidden vanilla slot");
        var doubleClick = 0;
        DspCore.Pickers.ConsumeAll();
        False(BuildBarRuntime.BeforeClick(menu, 4, ref doubleClick), "category 9 reassign consumes click");
        PickerSessionRuntime.Tick();
        True(UIRoot.instance.uiGame.itemPicker.active && UIItemPicker.showAll, "category 9 reassign opens the item picker with locked items");
        UIItemPicker.Close();
        False(UIItemPicker.showAll, "reassign cancellation restores picker defaults");
        False(DspCore.BuildBar.GetPlayerOverrides().ContainsKey(new BuildBarSlot(9, 1, 4)), "cancel preserves the slot");
        False(BuildBarRuntime.BeforeClick(menu, 4, ref doubleClick), "a second reassign opens a fresh picker");
        PickerSessionRuntime.Tick();
        UIRoot.instance.uiGame.itemPicker.Select(LDB.items.Select(1002)!);
        Equal(1002, DspCore.BuildBar.GetPlayerOverrides()[new BuildBarSlot(9, 1, 4)], "selection updates the requested slot");
        True(ReferenceEquals(foundation, UIBuildMenu.protos[9, 1]), "reassign interaction preserves foundation");
        True(ReferenceEquals(sandboxItem, UIBuildMenu.protos[9, 3]), "reassign interaction preserves non-sandbox slot");

        Input.Reset();
        Input.Press(KeyCode.LeftAlt);
        BuildBarRuntime.RefreshExtendedRows(menu);
        Equal(0, DspCore.BuildBar.GetPlayerOverrides()[new BuildBarSlot(9, 1, 4)], "category 9 clear hover writes zero override");
        BuildBarRuntime.Apply();
        True(UIBuildMenu.protos[9, 4] == null, "category 9 clear empties hovered slot");
        True(DspCore.BuildBar.ClearPlayerOverride(new BuildBarSlot(9, 1, 4)), "category 9 hover clear override removed");
        BuildBarRuntime.Apply();
        True(ReferenceEquals(alphaItem, UIBuildMenu.protos[9, 4]), "category 9 hover clear restores original slot item");
    }

    private static void ResetKeyBindTestState()
    {
        DspCore.ResetForTests();
        KeyBindRuntime.ResetForTests();
        BuildBarRuntime.ResetForTests();
        Input.Reset();
        DSPGame.IsMenuDemo = false;
        DSPGame.IsCombatCutscene = false;
        DSPGame.LoadDemoIndex = 0;
        DSPGame.key = new KeyConfig { builtinKeys = CreateVanillaBuiltinKeys() };
        DSPGame.globalOption = new GameOption
        {
            overrideKeys = new CombineKey[256],
            overrideKeysChanged = new bool[256]
        };
        VFInput.override_keys = new CombineKey[256];
        VFInput.inScreen = true;
        VFInput.readyToBuild = true;
        VFInput.inputing = false;
        GameMain.isRunning = true;
        GameMain.data = new GameData();
        GameMain.history = new GameHistoryData();
        ProtoIdSaveRuntime.Overrides = null;
    }

    private static void ResetBuildBarTestState(bool sandbox)
    {
        ResetKeyBindTestState();
        var savedKeysPath = Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "keybinds.dat");
        if (File.Exists(savedKeysPath)) File.Delete(savedKeysPath);
        var legacyConfigPath = Path.Combine(BepInEx.Paths.ConfigPath, "RebindBuildBar", "CustomBarBind.cfg");
        if (File.Exists(legacyConfigPath)) File.Delete(legacyConfigPath);
        UIRoot.instance = new UIRoot();
        UIRoot.instance.uiGame.replicator.isInstantItem = sandbox;
        GameMain.data!.gameDesc.isSandboxMode = sandbox;
        GameMain.sandboxToolsEnabled = sandbox;
        UIBuildMenu.staticLoaded = true;
        UIBuildMenu.protos = new ItemProto[16, 13];
        var foundation = new ItemProto { ID = 1131, name = "Foundation", BuildIndex = 901 };
        var sandboxItem = new ItemProto { ID = 1132, name = "Sandbox", BuildIndex = 902 };
        var alphaItem = new ItemProto { ID = 1001, name = "Alpha", BuildIndex = 0 };
        var betaItem = new ItemProto { ID = 1002, name = "Beta", BuildIndex = 0 };
        var gammaItem = new ItemProto { ID = 2001, name = "Gamma", BuildIndex = 0 };
        LDB.items.dataArray = new[] { foundation, sandboxItem, alphaItem, betaItem, gammaItem };
        UIBuildMenu.protos[9, 1] = foundation;
        if (sandbox)
        {
            UIBuildMenu.protos[9, 2] = sandboxItem;
        }
        else
        {
            UIBuildMenu.protos[9, 3] = sandboxItem;
        }

        DspCore.Pickers.ConsumeAll();
        BuildBarRuntime.Initialize();
    }

    private static UIBuildMenu CreateBuildMenu(int category)
    {
        var menu = new UIBuildMenu { currentCategory = category };
        menu.childGroup = new GameObject("childGroup");
        menu.childGroup.SetActive(true);
        menu.childButtons = new UIButton[13];
        menu.childIcons = new Image[13];
        menu.childNumTexts = new Text[13];
        menu.childTips = new Behaviour[13];
        for (var i = 0; i < 13; i++)
        {
            var buttonObject = new GameObject("button-" + i);
            buttonObject.SetActive(i != 0);
            menu.childButtons[i] = new UIButton { gameObject = buttonObject };
            menu.childIcons[i] = new Image();
            menu.childNumTexts[i] = new Text();
            menu.childTips[i] = new Behaviour { enabled = true };
        }

        return menu;
    }

    private static BuiltinKey[] CreateVanillaBuiltinKeys()
    {
        var keys = new BuiltinKey[256];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = new BuiltinKey("Vanilla." + i, i, (int)KeyCode.None, 0, ECombineKeyAction.OnceClick, false, true, 0);
        }

        return keys;
    }

    private static int FindBuiltinKeyId(string name)
    {
        foreach (var key in DSPGame.key.builtinKeys)
        {
            if (key.name == name)
            {
                return key.id;
            }
        }

        throw new InvalidOperationException("Missing builtin key: " + name);
    }

    private static void WriteKeySave(BinaryWriter writer, string name, int id, int keyCode, byte modifier, bool modifierExact)
    {
        writer.Write(name);
        writer.Write(id);
        writer.Write(keyCode);
        writer.Write(modifier);
        writer.Write(modifierExact);
        writer.Write((int)ECombineKeyAction.OnceClick);
        writer.Write(false);
    }
}
}
