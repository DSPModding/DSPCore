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
            KeyBindHandle first = alpha.BindKey("same", "First", "K", () => hits++);
            KeyBindHandle second = beta.BindKey("same", "Second", "J");
            Reject<ArgumentNullException>(() => alpha.BindKey("same", "Invalid", "L", callback: null!));
            var id = FindBuiltinKeyId("DSPCore.mod.poll.a.same");
            VFInput.override_keys[id] = new CombineKey((int)KeyCode.P, 2, ECombineKeyAction.OnceClick, false);
            Input.Press(KeyCode.K);
            False(first.IsPressed, "override replaces the default before runtime update");
            Input.Reset();
            DSPGame.IsCombatCutscene = true;
            Input.Hold(KeyCode.LeftControl);
            Input.Press(KeyCode.P);
            KeyBindRuntime.Update();
            False(first.WasPressed || first.IsPressed, "cutscene suppresses the overridden chord");
            Equal(0, hits, "callback shares polling gate");
            Equal((int)KeyCode.P, first.CurrentKey.keyCode, "controls page can still show the override");
            DSPGame.IsCombatCutscene = false;
            Input.Reset();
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
            alpha.BindKey("same", "Replacement", "J");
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
            var actions = new System.Collections.Generic.List<string>();
            a.AddButton("run", "Old", () => actions.Add("retired"));
            a.AddButton("run", "Run", () => actions.Add("alpha"));
            b.AddButton("run", "Run", () => actions.Add("beta"));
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
            Equal(0, actions.Count, "registration, import and export do not run actions");
            DspCore.Options.InvokeButton(row);
            Equal("alpha", actions.Single(), "one click invokes the latest callback once");
            var value = a.BindBool("run", false, "Value with independent identity");
            DspCore.Options.InvokeButton(rows.Single(item => item.OwnerModGuid == "mod.action.b"));
            Equal("alpha,beta", string.Join(",", actions), "button identity includes owner even when a config value shares the key");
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
            a.AddButton("run", "Retry", () => value.Value = true);
            DspCore.Options.InvokeButton(row);
            True(value.Value, "retained button row dispatches recovered action");
            Equal("True", Options.ExportValues().Single().Value, "only the action's config edit persists");
            Equal(before + 1, DspCore.Errors.Reports.Count, "failed callback retired after replacement");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
