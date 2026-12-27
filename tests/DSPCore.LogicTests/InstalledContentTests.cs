using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    // Run the shipped managed methods in a private context. Never construct a Unity object or patch the game.
    private static void InstalledContent(string managed)
    {
        var loader = new AssemblyLoadContext("vanilla content", isCollectible: true);
        loader.Resolving += (_, name) =>
        {
            string path = Path.Combine(managed, name.Name + ".dll");
            return File.Exists(path) ? loader.LoadFromAssemblyPath(path) : null;
        };
        try
        {
            var game = loader.LoadFromAssemblyPath(Path.Combine(managed, "Assembly-CSharp.dll"));
            var locale = game.GetType("Localization", true)!;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            locale.GetField("namesIndexer", flags)!.SetValue(null, new Dictionary<string, int> { ["machine.key"] = 0 });
            foreach (string type in new[] { "ItemProto", "RecipeProto", "TechProto" })
            {
                var t = game.GetType(type, true)!;
                var obj = RuntimeHelpers.GetUninitializedObject(t);
                var name = t.GetField("Name")!;
                var display = t.GetProperty("name")!;
                name.SetValue(obj, "machine.key");
                foreach (string label in new[] { "交互塔", "Interaction Tower", "交互塔" })
                {
                    locale.GetField("currentStrings", flags)!.SetValue(null, new[] { label });
                    t.GetMethod("RefreshTranslation")!.Invoke(obj, null);
                    Equal(label, display.GetValue(obj), type + " changes language");
                    Equal("machine.key", name.GetValue(obj), type + " preserves translation key");
                }
                name.SetValue(obj, "missing.key");
                t.GetMethod("RefreshTranslation")!.Invoke(obj, null);
                Equal("missing.key", display.GetValue(obj), type + " missing translation");
            }

            // Read the actual language slots built by DSPCore through the installed game's string extension.
            const string ticket = "电磁奖券";
            var mod = DspCore.Bind("installed.translations", ModKind.Standard);
            mod.Localization.Add(ticket, en: "Electromagnetic Ticket", ja: "電磁チケット");
            Localization.Languages = [new() { lcId = Localization.LCID_ENUS }, new() { lcId = Localization.LCID_ZHCN }, new() { lcId = Localization.LCID_JAJA }];
            Localization.strings = [[], [], []];
            LocalizationRuntime.ReapplyAllLoadedLanguages();
            locale.GetField("namesIndexer", flags)!.SetValue(null, Localization.namesIndexer);
            var translate = locale.GetMethod("Translate", flags, null, [typeof(string)], null)!.CreateDelegate<Func<string, string>>();
            foreach (var (index, text) in new[] { (0, "Electromagnetic Ticket"), (1, ticket), (2, "電磁チケット"), (1, ticket) })
            {
                locale.GetField("currentStrings", flags)!.SetValue(null, Localization.strings[index]);
                Equal(text, translate(ticket), "installed Translate uses only the selected language");
            }
            Console.WriteLine("[PASS] Installed Translate reads registered English, raw Chinese key, Japanese and raw key again");

            var ui = loader.LoadFromAssemblyPath(Path.Combine(managed, "UnityEngine.UI.dll"));
            var mapping = ui.GetType("UnityEngine.UI.Youthcat.TextIconMapping", true)!;
            var encode = mapping.GetMethod("StringToKey", new[] { typeof(string) })!.CreateDelegate<Func<string, uint>>();
            var map = RuntimeHelpers.GetUninitializedObject(mapping);
            var config = mapping.GetNestedType("IconConfig")!;
            var icon = RuntimeHelpers.GetUninitializedObject(config);
            config.GetField("tag")!.SetValue(icon, "Abcd01");
            var configs = Array.CreateInstance(config, 1);
            configs.SetValue(icon, 0);
            mapping.GetField("iconMappings")!.SetValue(map, configs);
            mapping.GetMethod("Refresh")!.Invoke(map, null);
            var parse = mapping.GetMethod("GetIconInString")!;
            foreach (var (markup, valid, named) in new[] { (@"\abcd01;", true, false), (@"\ABCD01-;", true, true), (@"\abcd012;", false, false), (@"\abcd01", false, false) })
            {
                object[] args = { markup, 0, false };
                var result = parse.Invoke(map, args);
                if (valid)
                {
                    True(ReferenceEquals(icon, result), "inline tag resolves the registered icon");
                    Equal(markup.Length - 1, args[1], "consumer stops on the terminator");
                    Equal(named, args[2], "name suffix controls label visibility");
                }
                else True(result == null && (int)args[1] == 0, "malformed tag cannot consume text");
            }
            foreach (string tag in new[] { "a", "ab", "z19", "ABCd", "a129Z", "Abcd01", "abcdefg", "a_", "水", "" })
            {
                bool supported = encode(tag) != 0;
                if (supported) Equal(encode(tag), encode(tag.ToLowerInvariant()), "case insensitive text icon");
                bool accepted = true;
                try { new ItemProto().SetIconTag(tag); }
                catch (ArgumentException) { accepted = false; }
                Equal(supported, accepted, "tag acceptance differs from game: " + tag);
            }
        }
        finally { loader.Unload(); }
    }
}
