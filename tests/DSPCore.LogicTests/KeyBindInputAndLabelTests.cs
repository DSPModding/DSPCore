using System.Reflection;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void KeyBindTextInputTests()
    {
        ResetKeyBindTestState();
        int presses = 0, holds = 0, releases = 0, opened = 0;
        var mod = DspCore.Bind("mod.typing", ModKind.Standard);
        VFInput.inputing = true;
        try
        {
            mod.BindKey("edit", "Edit", "K", () => presses++);
            mod.BindKey("hold", "Hold", "K", () => holds++, options => options.Action = CoreKeyAction.Hold);
            mod.BindKey("release", "Release", "K", () => releases++, options => options.Action = CoreKeyAction.Release);
            Input.Press(KeyCode.K);
            KeyBindRuntime.Update();
            Equal((0, 0, 0), (presses, holds, releases), "typing suppresses press and hold");
            False(KeyBindRuntime.IsHeld("hold", KeyCode.K), "typing suppresses bound build bar modifiers");
            False(KeyBindRuntime.IsHeld("missing", KeyCode.K), "typing suppresses fallback modifiers");
            Input.ClearFrame();
            Input.Release(KeyCode.K);
            KeyBindRuntime.Update();
            Equal((0, 0, 0), (presses, holds, releases), "typing suppresses release");
            VFInput.inputing = false;
            Input.Reset();
            Input.Press(KeyCode.K);
            KeyBindRuntime.Update();
            Equal((1, 1, 0), (presses, holds, releases), "fresh press resumes both actions");
            Input.ClearFrame();
            KeyBindRuntime.Update();
            Equal((1, 2, 0), (presses, holds, releases), "only hold repeats");
            Input.Release(KeyCode.K);
            KeyBindRuntime.Update();
            Equal((1, 2, 1), (presses, holds, releases), "release fires exactly once");

            void StartTyping()
            {
                opened++;
                VFInput.inputing = true;
            }
            mod.BindKey("first", "First", "J", StartTyping);
            mod.BindKey("second", "Second", "J", StartTyping);
            Input.Reset();
            Input.Press(KeyCode.J);
            KeyBindRuntime.Update();
            Equal(1, opened, "opening a text field suppresses later callbacks in the same update");
        }
        finally
        {
            ResetKeyBindTestState();
        }
    }

    private static void KeyBindLabelTests()
    {
        ResetKeyBindTestState();
        LocalizationRuntime.ResetForTests();
        try
        {
            var mod = DspCore.Bind("mod.labels", ModKind.Standard);
            mod.BindKey("edit", "vanilla.edit", "K", () => { });
            Localization.Languages = [new() { lcId = Localization.LCID_ZHCN }, new() { lcId = Localization.LCID_ENUS }];
            Localization.namesIndexer = new() { ["vanilla.edit"] = 0 };
            Localization.strings = [["编辑"], ["Edit"]];
            Localization.floats = [[1f], [2f]];
            Localization.currentStrings = Localization.strings[0];
            Localization.currentFloats = Localization.floats[0];
            LocalizationRuntime.ApplyLanguage(0);
            var slot = Localization.namesIndexer["KEYDSPCore.mod.labels.edit"];
            DspCore.Bind("mod.peer", ModKind.Standard).BindKey("edit", "vanilla.edit", "J");
            var peerSlot = Localization.namesIndexer["KEYDSPCore.mod.peer.edit"];
            True(peerSlot != slot, "same source and local id still need independent labels");
            Equal("编辑", Localization.currentStrings[slot], "early binding resolves a vanilla Chinese label");
            Equal("Edit", Localization.strings[1][slot], "vanilla English label comes from its own language table");
            DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("vanilla.edit", "zhCN", "修改", "player"));
            KeyBindRuntime.Update();
            Equal("修改", Localization.currentStrings[slot], "updated source translation reaches key label");
            Equal("修改", Localization.currentStrings[peerSlot], "both aliases track source changes");
            Equal("Edit", Localization.strings[1][slot], "single-language override leaves other languages alone");
            Equal(2f, Localization.floats[1][0], "vanilla numeric slots survive key projection");
            mod.BindKey("edit", "late.label", "K", () => { });
            Equal("late.label", Localization.currentStrings[slot], "literal replaces previous alias in place");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("late.label", "enUS", "Late", "mod.labels"));
            KeyBindRuntime.Update();
            Equal("Late", Localization.strings[1][slot], "late mod translation replaces literal");
            Equal("修改", Localization.currentStrings[0], "changing alias leaves vanilla source intact");
            DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("KEYDSPCore.mod.labels.edit", "enUS", "Custom", "player"));
            KeyBindRuntime.Update();
            Equal("Custom", Localization.strings[1][slot], "direct player override of key label wins");
            Equal("Edit", Localization.strings[1][peerSlot], "direct override cannot leak to same-id peer");
            Equal("修改", Localization.currentStrings[peerSlot], "changing one alias cannot detach the peer from vanilla");

            var loadSettings = typeof(LocalizationRuntimePatches).GetMethod("LoadSettings", BindingFlags.Static | BindingFlags.NonPublic)!;
            loadSettings.Invoke(null, null);
            Localization.currentStrings[slot] = string.Empty;
            LocalizationRuntime.ApplyLanguage(0);
            Equal("late.label", Localization.currentStrings[slot], "reload keeps the source key when only English is available");
            Localization.currentStrings[Localization.namesIndexer["late.label"]] = "新标签";
            LocalizationRuntime.ApplyLanguage(0);
            Equal("新标签", Localization.currentStrings[slot], "external Chinese translation refreshes the alias after reload");
            Equal("Custom", Localization.strings[1][slot], "English player override survives the Chinese edit");
            Localization.namesIndexer = new() { ["late.label"] = 0 };
            Localization.strings = [["原版"], ["Original"]];
            Localization.floats = [[1f], [2f]];
            Localization.currentStrings = Localization.strings[0];
            Localization.currentFloats = Localization.floats[0];
            loadSettings.Invoke(null, null);
            LocalizationRuntime.ApplyLanguage(0);
            Equal("原版", Localization.currentStrings[0], "a rebuilt names index relinquishes former mod-owned keys");
            Equal("原版", Localization.currentStrings[Localization.namesIndexer["KEYDSPCore.mod.labels.edit"]],
                "new index resolves alias against the new vanilla slot");
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
            ResetKeyBindTestState();
        }
    }
}
