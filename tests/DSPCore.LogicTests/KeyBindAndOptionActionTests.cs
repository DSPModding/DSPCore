using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void KeyBindAndOptionActionTests()
    {
        KeyBindTextInputTests();
        KeyBindLabelTests();
        KeyBindHandleTests();
        OptionButtonTests();
    }

    private static void KeyBindHandleTests()
    {
        ResetKeyBindTestState();
        try
        {
            var alpha = DspCore.Bind("mod.poll.a", ModKind.Standard);
            var beta = DspCore.Bind("mod.poll.b", ModKind.Standard);
            var hits = 0;
            KeyBindHandle first = alpha.KeyBind("same", "First", "K", () => hits++);
            KeyBindHandle second = beta.KeyBind("same", "Second", "J");
            Reject<ArgumentNullException>(() => alpha.KeyBind("same", "Invalid", "L", callback: null!));
            var id = FindBuiltinKeyId("DSPCore.mod.poll.a.same");
            VFInput.override_keys[id] = new CombineKey((int)KeyCode.P, 2, ECombineKeyAction.OnceClick, false);
            Input.Press(KeyCode.K);
            False(first.IsPressed, "override replaces the default before runtime update");
            Input.Reset();
            Input.Hold(KeyCode.LeftControl);
            Input.Press(KeyCode.P);
            True(first.WasPressed && first.IsPressed && !first.WasReleased, "press and hold read live input");
            KeyBindRuntime.Update();
            Equal(1, hits, "polling does not consume or replay a callback");
            Input.ClearFrame();
            True(first.IsPressed && !first.WasPressed, "hold survives frame boundary");
            VFInput.inputing = true;
            False(first.IsPressed, "typing suppresses hold polling");
            Equal((int)KeyCode.P, first.CurrentKey.keyCode, "typing still permits binding display");
            Equal((byte)2, first.CurrentKey.modifier, "current key retains modifiers");
            Input.Release(KeyCode.LeftControl);
            False(first.WasReleased, "typing suppresses release polling");
            VFInput.inputing = false;
            True(first.WasReleased, "modifier release uses callback semantics");
            Input.Reset();
            Input.Press(KeyCode.J);
            True(second.WasPressed && !first.WasPressed, "same local ID remains isolated");
            VFInput.inputing = true;
            False(second.WasPressed, "typing suppresses press polling");
            VFInput.inputing = false;
            VFInput.override_keys[id] = default;
            alpha.KeyBind("same", "Replacement", "J");
            True(first.WasPressed, "existing handle follows replacement and default reset");
            KeyBindRuntime.Update();
            Equal(1, hits, "poll-only replacement retires the old callback");
            Equal(1, DSPGame.key.builtinKeys.Count(k => k.name == "DSPCore.mod.poll.a.same"), "replacement keeps a single row");
        }
        finally
        {
            ResetKeyBindTestState();
        }
    }

    private static void OptionButtonTests()
    {
        DspCore.ResetForTests();
        try
        {
            var config = new ConfigFile();
            var alpha = new ModContext("mod.action.a", ModKind.Standard, "", typeof(Program).Assembly, config);
            var a = alpha.OptionsSection("actions", "A");
            var b = DspCore.Bind("mod.action.b", ModKind.Standard).OptionsSection("actions", "B");
            var hits = 0;
            a.AddButton("run", "Old", () => hits += 100);
            a.AddButton("run", "Run", () => hits++);
            b.AddButton("run", "Run", () => hits += 10);
            Reject<ArgumentNullException>(() => a.AddButton("run", "Broken", null!));
            Reject<ArgumentException>(() => a.AddButton(" ", "Broken", () => { }));
            Reject<ArgumentException>(() => a.AddButton("run", " ", () => { }));
            OptionRuntime.BindForTests();
            var rows = DspCore.Options.GetPageItems().Where(row => row.ShowInSettings).ToArray();
            Equal(2, rows.Length, "button-only sections render one action per owner");
            var row = rows.Single(item => item.OwnerModGuid == "mod.action.a");
            Equal(a.Page.PageId, row.PageId, "button inherits page identity");
            Equal("Run", row.DisplayName, "replacement updates label");
            False(config.ContainsKey(new ConfigDefinition("actions", "run")), "late config initialization skips buttons");
            Equal(0, Options.ExportValues().Count, "actions never enter snapshots");
            var report = Options.ImportValues([new OptionValueSnapshot("actions", "run", "true") { OwnerModGuid = "mod.action.a" }]);
            Equal(1, report.SkippedCount, "action import is skipped");
            Equal(0, hits, "registration, import and export do not run actions");
            DspCore.Options.InvokeButton(row);
            Equal(1, hits, "one click invokes the latest callback once");
            var value = a.BindBool("run", false, "Value with independent identity");
            DspCore.Options.InvokeButton(rows.Single(item => item.OwnerModGuid == "mod.action.b"));
            Equal(11, hits, "other owner remains independent");
            False(value.Value, "same-key config value remains untouched");
            Equal(1, Options.ExportValues().Count, "ordinary option still exports");
            Localization.namesIndexer["Run"] = 0;
            Localization.currentStrings = ["Execute"];
            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("Run", "zhCN", "执行", "player"));
            Equal("Execute", OptionRuntime.ResolveLabel(row.DisplayName!), "a Chinese-only override preserves a vanilla English button label");
            Localization.currentStrings = ["执行"];
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            Equal("执行", OptionRuntime.ResolveLabel(row.DisplayName!), "button label follows the active language table");
            var before = DspCore.Errors.Reports.Count;
            a.AddButton("run", "Fail", () => throw new InvalidOperationException("button failure"));
            DspCore.Options.InvokeButton(row);
            Equal(before + 1, DspCore.Errors.Reports.Count, "existing row resolves latest action and reports failures");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
