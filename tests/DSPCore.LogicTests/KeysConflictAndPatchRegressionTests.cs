using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void KeysConflictAndPatchRegressionTests()
    {
        var plugins = Chainloader.PluginInfos;
        PatchRuntime.ResetForTests();
        try
        {
            plugins["optional"] = new PluginInfo
            {
                Metadata = new() { GUID = "optional" }, Instance = new(),
                Dependencies = [new(DSPCorePlugin.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
            };
            True(ConflictAlertRuntime.CheckEntry(), "optional integration can run without binding");
            plugins["optional"].Dependencies = [];
            True(ConflictAlertRuntime.CheckEntry(), "a plugin with no dependency may remain unbound");
            var first = DspCore.Bind("keys.a", ModKind.Standard);
            var second = DspCore.Bind("keys.b", ModKind.Standard);
            first.SetVeinColor(EVeinType.Copper, default);
            second.SetVeinColor(EVeinType.Copper, default);
            DSPGame.IsMenuDemo = true;
            True(SaveRuntimePatches.AllowNewGame(), "the menu demo can initialize");
            True(ConflictAlertRuntime.BeforeDemo(-1), "background demo remains available");
            False(ConflictAlertRuntime.BeforeDemo(1), "resource demo respects actual conflicts");
            False(ConflictAlertRuntime.BeforeDemo(0), "only negative demo indices are exempt");
            False(ConflictAlertRuntime.CheckEntry(), "a real start from that menu still checks resource conflicts");

            PatchRuntime.ApplyRegisteredPatches(new object());
            int installed = 0, predicates = 0, reasons = 0;
            bool ready = false;
            first.Patch("late", () => installed++, p => p.RequirePlugin("late", "2.0").RequirePlugin("optional")
                .When(() => { predicates++; return ready; }, () => { reasons++; return "waiting"; })
                .When(() => true));
            Equal((0, 0), (installed, predicates), "an absent first dependency short-circuits predicates");
            plugins["late"] = new PluginInfo { Metadata = new() { GUID = "late", Version = new Version(2, 0) }, Instance = new() };
            PatchRuntime.ApplyRegisteredPatches(new object());
            Equal((0, 1, 1), (installed, predicates, reasons), "the first false predicate supplies its own reason");
            ready = true;
            PatchRuntime.ApplyRegisteredPatches(new object());
            PatchRuntime.ApplyRegisteredPatches(new object());
            Equal((1, 2, 1), (installed, predicates, reasons), "a successful retry consumes the identity exactly once");
        }
        finally
        {
            DSPGame.IsMenuDemo = false;
            plugins.Remove("optional");
            plugins.Remove("late");
            PatchRuntime.ResetForTests();
        }
    }

    private static void KeyBindValidationAndPersistenceTests()
    {
        ResetKeyBindTestState();
        var oldRoot = UIRoot.instance;
        int originalFrame = Time.frameCount;
        var directory = Directory.CreateDirectory(Path.Combine(Paths.ConfigPath, "DSPCore"));
        var file = Path.Combine(directory.FullName, "keybinds.dat");
        try
        {
            File.Delete(file);
            var mod = DspCore.Bind("keys.validate", ModKind.Standard);
            var number = mod.BindKey("number", "Number", "Ctrl+1");
            Input.Hold(KeyCode.RightControl);
            Input.Press(KeyCode.Alpha1);
            True(number.WasPressed, "a digit is a top-row key, not an enum integer");
            foreach (string invalid in new[] { "107", "-1", "None", "K+J", "K,J", "Ctrl++K", "K+" })
                Reject<ArgumentException>(() => mod.BindKey("number", "Invalid", invalid));
            True(number.IsPressed, "invalid replacements preserve the working binding");
            int callbacks = 0;
            var modifier = mod.BindKey("modifiers", "Modifiers", "Ctrl+Shift", () => callbacks++);
            Input.Reset();
            Input.Hold(KeyCode.RightControl);
            Input.Press(KeyCode.LeftShift);
            True(modifier.WasPressed && modifier.IsPressed, "either side completes a modifier-only chord");
            Input.Press(KeyCode.LeftAlt);
            False(modifier.IsPressed, "unrequested modifiers suppress an exact chord");
            Input.Reset();
            var id = FindBuiltinKeyId("DSPCore.keys.validate.modifiers");
            var custom = new CombineKey((int)KeyCode.J, 0, ECombineKeyAction.OnceClick, false) { modifierExact = false };
            VFInput.override_keys[id] = DSPGame.globalOption.overrideKeys[id] = custom;
            Input.Hold(KeyCode.LeftShift);
            Input.Press(KeyCode.J);
            True(modifier.WasPressed, "the player's relaxed matching survives resolution");
            UIRoot.instance = new UIRoot();
            var window = UIRoot.instance.optionWindow;
            window.active = true;
            var row = new UIKeyEntry();
            row.setTheKeyToggle.isOn = true;
            typeof(UIOptionWindow).GetField("keyEntries", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(window, new[] { row });
            KeyBindRuntime.Update();
            False(modifier.WasPressed || callbacks != 0, "capturing a rebind suppresses polling and callback dispatch");
            Time.frameCount++;
            typeof(KeyBindRuntimePatches).GetMethod("BeforeKeyEntryUpdate", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, new object[] { row });
            row.setTheKeyToggle.isOn = false;
            KeyBindRuntime.Update();
            Equal(0, callbacks, "the captured key stays suppressed when vanilla clears the toggle earlier in the same frame");
            Time.frameCount++;
            Input.Reset();
            Input.Press(KeyCode.J);
            KeyBindRuntime.Update();
            Equal(1, callbacks, "the gameplay binding resumes once capture ends");

            KeyBindRuntime.SaveCustomKeys();
            byte[] previous = File.ReadAllBytes(file);
            int errors = DspCore.Errors.Reports.Count;
            DSPGame.globalOption.overrideKeys[FindBuiltinKeyId("DSPCore.keys.validate.number")] = custom;
            DSPGame.globalOption.overrideKeys[id].keyCode = -1;
            KeyBindRuntime.SaveCustomKeys();
            True(DspCore.Errors.Reports.Count > errors, "a bad second record reaches error reporting without escaping GameOption.Apply");
            SequenceEqual(previous, File.ReadAllBytes(file), "failure after a changed first record keeps the last complete bindings");
            Equal(0, Directory.GetFiles(directory.FullName, "keybinds.dat.*.tmp").Length, "failed writes release the temporary file");
            ResetKeyBindTestState();
            using (var writer = new BinaryWriter(File.Create(file)))
            {
                writer.Write(1);
                writer.Write(2);
                WriteKeySave(writer, "DSPCore.keys.validate.number", 300, (int)KeyCode.P, 0, true);
            }
            var restored = DspCore.Bind("keys.validate", ModKind.Standard).BindKey("number", "Number", "K");
            Equal((int)KeyCode.K, restored.CurrentKey.keyCode, "a truncated second record cannot publish the first override");
            var truncated = File.ReadAllBytes(file);
            KeyBindRuntime.SaveCustomKeys();
            SequenceEqual(truncated, File.ReadAllBytes(file), "an automatic Apply cannot overwrite unreadable settings");
        }
        finally
        {
            File.Delete(file);
            Time.frameCount = originalFrame;
            UIRoot.instance = oldRoot;
            ResetKeyBindTestState();
        }
    }

    private static void BuildBarPlayerInteractionRegressionTests()
    {
        int originalFrame = Time.frameCount;
        ResetBuildBarTestState(sandbox: false);
        var config = Path.Combine(Directory.CreateDirectory(Path.Combine(Paths.ConfigPath, "RebindBuildBar")).FullName, "CustomBarBind.cfg");
        try
        {
            var menu = CreateBuildMenu(3);
            var slot = new BuildBarSlot(3, 1, 1);
            UIBuildMenu.protos[3, 1] = LDB.items.Select(1001)!;
            UIBuildMenu.protos[3, 2] = LDB.items.Select(1002)!;
            menu.childButtons[1].isPointerEnter = true;
            Input.Press(KeyCode.LeftAlt);
            BuildBarRuntime.RefreshExtendedRows(menu);
            Equal(0, DspCore.BuildBar.GetPlayerOverrides()[slot], "pressing clear on the hovered slot creates an explicit clear");
            menu.childButtons[1].isPointerEnter = false;
            menu.childButtons[2].isPointerEnter = true;
            BuildBarRuntime.RefreshExtendedRows(menu);
            Equal(1, DspCore.BuildBar.GetPlayerOverrides().Count, "a repeated refresh cannot consume the same frame's clear twice");
            Time.frameCount++;
            Input.ClearFrame();
            BuildBarRuntime.RefreshExtendedRows(menu);
            Equal(1, DspCore.BuildBar.GetPlayerOverrides().Count, "dragging across another slot does not clear it");
            False(BuildBarRuntime.ExtraUnlocked(3), "cleared slots do not unlock a category in ordinary play");
            Input.Hold(KeyCode.LeftControl);
            True(BuildBarRuntime.ExtraUnlocked(3), "restore can reopen the category even when its last slot was cleared");
            False(BuildBarRuntime.ExtraUnlocked(4), "the restore gesture leaves unrelated categories alone");
            menu.childButtons[1].gameObject.SetActive(false);
            BuildBarRuntime.RefreshExtendedRows(menu);
            True(menu.childButtons[1].gameObject.activeSelf, "the restore gesture exposes a previously cleared slot");
            int doubleClick = 0;
            False(BuildBarRuntime.BeforeClick(menu, 1, ref doubleClick), "restore consumes the click");
            Equal(1001, UIBuildMenu.protos[3, 1].ID, "restore projects the original vanilla item");
            False(DspCore.BuildBar.HasPlayerOverrides, "restore removes the explicit zero");
            False(BuildBarRuntime.ExtraUnlocked(3), "removing the last override immediately drops temporary category visibility");
            Input.Reset();
            Input.Hold(KeyCode.LeftAlt);
            BuildBarRuntime.RefreshExtendedRows(menu);
            False(DspCore.BuildBar.HasPlayerOverrides, "moving onto the bar with Clear already held does not count as a press");
            Input.Reset();
            var clearId = FindBuiltinKeyId("DSPCore." + DSPCorePlugin.PluginGuid + ".ClearBuildBar");
            VFInput.override_keys[clearId] = new CombineKey((int)KeyCode.K, 0, ECombineKeyAction.OnceClick, false);
            Time.frameCount++;
            Input.Press(KeyCode.K);
            BuildBarRuntime.RefreshExtendedRows(menu);
            Equal(0, DspCore.BuildBar.GetPlayerOverrides()[new BuildBarSlot(3, 1, 2)], "the vanilla rebind now clears the second slot");
            Input.Hold(KeyCode.LeftControl);
            False(BuildBarRuntime.BeforeClick(menu, 2, ref doubleClick), "restore follows the rebound key");
            False(DspCore.BuildBar.HasPlayerOverrides, "the rebound gesture removes the override");

            File.WriteAllText(config, "[BuildBarBinds]\n301=1001\n302=0\n303=1003\n");
            ProtoIdLoadContext.Current = new ProtoIdRemapTable(
                new ProtoIdSnapshot([new(ProtoKind.Item, "keys", "a", 1001), new(ProtoKind.Item, "keys", "gone", 1003)]),
                new ProtoIdSnapshot([new(ProtoKind.Item, "keys", "a", 1002)]));
            var handler = new BuildBarSaveHandler();
            handler.IntoOtherSave();
            Equal(1002, UIBuildMenu.protos[3, 1].ID, "legacy import resolves the saved item before projection");
            Equal(0, DspCore.BuildBar.GetPlayerOverrides()[new BuildBarSlot(3, 1, 2)], "legacy clear remains explicit");
            Equal(2, DspCore.BuildBar.GetPlayerOverrides().Count, "an unresolved item cannot turn into a clear");
            using (File.Open(config, FileMode.Open, FileAccess.Read, FileShare.None)) handler.IntoOtherSave();
            False(DspCore.BuildBar.HasPlayerOverrides, "a locked legacy file cannot leave overrides from the previous game");
            Equal(1001, UIBuildMenu.protos[3, 1].ID, "failed import restores the vanilla projection");
        }
        finally
        {
            Time.frameCount = originalFrame;
            ProtoIdLoadContext.Current = null;
            ResetBuildBarTestState(sandbox: false);
        }
    }
}
