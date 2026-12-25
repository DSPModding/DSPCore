using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ResourceLifecycleRegression()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        try
        {
            UnattendedAudioBank();
            SharedBundleAliases();
            LateTranslationProjection();
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
            LocalizationFallbackPolicy.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static void UnattendedAudioBank()
    {
        BgmOverrideRuntime.ResetForTests();
        var frame = Time.frameCount;
        var delta = Time.unscaledDeltaTime;
        var bank = ModResources.Pack("music.owner").AudioBank("test.bundle", "theme");
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var runtime = (EmbeddedAudioRuntime)typeof(AudioBank).GetField("runtime", flags)!.GetValue(bank)!;
        var sources = (List<AudioSource>)typeof(EmbeddedAudioRuntime).GetField("sources", flags)!.GetValue(runtime)!;
        var source = new AudioSource { clip = new AudioClip("theme") };
        sources.Add(source);
        typeof(EmbeddedAudioRuntime).GetField("loaded", flags)!.SetValue(runtime, true);
        try
        {
            True(bank.Play("theme", loop: true), "music override starts");
            Time.frameCount++;
            runtime.RecoverIfUnattended();
            True(bank.IsOverriding, "framework may run before the author");
            bank.Update();
            Time.frameCount += 2;
            runtime.RecoverIfUnattended();
            runtime.RecoverIfUnattended();
            Equal(1, BgmOverrideRuntime.RestoreCalls, "missed author updates release the loop once");
            False(source.IsPlaying || bank.IsOverriding, "the unattended source stops");

            True(bank.Play(0), "a new track can take over");
            bank.RestoreVanilla(1f);
            Time.unscaledDeltaTime = .5f;
            Time.frameCount += 2;
            runtime.RecoverIfUnattended();
            runtime.RecoverIfUnattended();
            Equal(1, BgmOverrideRuntime.RestoreCalls, "a pending fade advances only once per framework frame");
            Time.frameCount++;
            runtime.RecoverIfUnattended();
            Equal(2, BgmOverrideRuntime.RestoreCalls, "pending fade completes without author callbacks");
            True(bank.Play(0), "non-looping playback starts");
            source.Stop();
            bank.Update();
            Equal(3, BgmOverrideRuntime.RestoreCalls, "a stopped source releases vanilla even with continued updates");
        }
        finally
        {
            bank.Unload();
            BgmOverrideRuntime.ResetForTests();
            Time.frameCount = frame;
            Time.unscaledDeltaTime = delta;
        }
    }

    private static void SharedBundleAliases()
    {
        VirtualIconRegistry.ResetForTests();
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var pathA = Path.Combine(root, "a", "same.bundle");
        var pathB = Path.Combine(root, "b", "same.bundle");
        var prefab = new GameObject("machine");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "a"));
            Directory.CreateDirectory(Path.Combine(root, "b"));
            File.WriteAllBytes(pathA, [1]);
            File.WriteAllBytes(pathB, [2]);
            File.WriteAllBytes(Path.Combine(root, "a", "icon.png"), [1]);
            AssetBundle.RegisterTestAssets(pathA, new() { ["models/machine.prefab"] = prefab });
            var a = ModResources.Pack("owner.a", root);
            var b = ModResources.Pack("owner.b", root);
            var first = a.MountAssetBundle("a/same.bundle", "Assets/A/", "models", [new Material()]);
            var second = b.MountAssetBundle("b/same.bundle", "Assets/B/");
            True(b.TryGetAssetBundle("same.bundle", out var found) && found == second.Bundle, "owner wins over global alias");
            False(b.TryGetAssetBundle("a/same.bundle", out _), "missing path never resolves by basename");
            False(ModResources.TryGetAssetBundle(Path.Combine(root, "missing", "same.bundle"), out _), "global path miss stays a miss");
            True(VirtualIconRuntimePatches.TryResolveVirtualAsset("Assets/A/machine", typeof(GameObject), out var copy)
                && copy != prefab, "material override creates a private copy");
            a.MountAssetBundle(first.Bundle, "Assets/Shared/");
            try
            {
                a.MountAssetBundle("b/same.bundle", "Assets/A/", "missing");
                throw new InvalidOperationException("empty remount must fail");
            }
            catch (InvalidDataException) { }
            False(Object.Destroyed.Contains(copy), "a failed replacement preserves the previous template");
            a.MountIconDirectory("a", "Assets/A/");
            True(Object.Destroyed.Contains(copy) && !Object.Destroyed.Contains(prefab), "only the template copy is destroyed");
            False(a.TryGetAssetBundle("Assets/A/", out _), "directory replacement removes the bundle prefix");
            True(a.TryGetAssetBundle("Assets/Shared/", out found) && found == first.Bundle, "other prefix still holds the bundle");
            a.MountIconDirectory("a", "Assets/Shared/");
            False(ModResources.TryGetAssetBundle(pathA, out _), "last replacement evicts the file cache");
            False(a.TryGetAssetBundle("same.bundle", out _), "owner cannot see another mod's alias");
            True(ModResources.TryGetAssetBundle("same.bundle", out found) && found == second.Bundle, "next active mount inherits the global name");
        }
        finally
        {
            VirtualIconRegistry.ResetForTests();
            AssetBundle.TestAssets.Remove(pathA);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void LateTranslationProjection()
    {
        var mod = DspCore.Bind("mod.late.text", ModKind.Standard);
        Localization.Languages = [new() { lcId = Localization.LCID_ENUS }, new() { lcId = Localization.LCID_FRFR }];
        Localization.namesIndexer.Add("base", 0);
        Localization.strings = [["Vanilla"], ["Original"]];
        Localization.floats = [[1f], [2f]];
        Localization.currentStrings = Localization.strings[1];
        Localization.currentFloats = Localization.floats[1];
        Localization.CurrentLanguageLCID = Localization.LCID_FRFR;
        LocalizationRuntime.ApplyLanguage(1);
        const string key = "mod.late.label";
        mod.Localization.SetDefaultLanguage("zh-CN").SetText(key, "zh-CN", "中文").SetText(key, "en-US", "English");
        LocalizationRuntime.ApplyPendingChanges();
        int slot = Localization.namesIndexer[key];
        Equal("中文", Localization.currentStrings[slot], "new key reaches active language without reloading");
        Equal("English", Localization.strings[0][slot], "inactive language is also updated");
        Equal(2f, Localization.currentFloats[0], "vanilla number survives resize");
        Equal(2, Localization.currentFloats.Length, "active numeric table follows the new key");
        DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry(key, "en", "Player", "player"));
        mod.Localization.SetText(key, "en_US", "Edited").SetDefaultLanguage("en").SetText("base", "en", "Base");
        LocalizationRuntime.ApplyPendingChanges();
        Equal("Player", Localization.currentStrings[slot], "late default change uses the player override");
        Equal("Original", Localization.currentStrings[0], "single-language edit leaves other vanilla languages alone");
        Equal("Base", Localization.strings[0][0], "inactive vanilla slot sees the explicit edit");

        static bool Lookup() => ModResources.Translate(key) == "Player" && ModResources.Translate(key, "de-DE") == "Player"
            && ModResources.TryTranslate(key, out var text, "en_US") && text == "Player" && !ModResources.TryTranslate(key, out _, "fr-FR");
        True(Lookup(), "direct, fallback and untranslated lookups agree with the tables");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            LocalizationRuntime.ApplyPendingChanges();
            True(Lookup(), "lookup results are stable");
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "steady lookup and revision check allocate nothing");
    }
}
