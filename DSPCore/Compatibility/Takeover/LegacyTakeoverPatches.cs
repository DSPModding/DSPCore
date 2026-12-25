using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace DSPCore;

internal static class LegacyTakeoverPatches
{
    private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private static readonly HashSet<string> installed = new(StringComparer.Ordinal);

    internal static void Install(Harmony harmony)
    {
        TryInstall(LegacyPluginGuids.CommonApi, "1.6.7", (assembly, rollback) =>
        {
            RequireProjection(typeof(Localization), nameof(Localization.LoadLanguage), typeof(LocalizationRuntimePatches));
            var module = assembly.GetType("CommonAPI.Systems.ModLocalization.LocalizationModule", true)!;
            var data = assembly.GetType("CommonAPI.Systems.ModLocalization.ExtraLanguageData", true)!;
            LegacyTranslations.Attach(module, data);
            var english = Method(module, "RegisterTranslation", typeof(string), typeof(string));
            var translated = Method(module, "RegisterTranslation", typeof(string), typeof(string), typeof(string), typeof(string));
            Patch(harmony, rollback, english, typeof(LegacyTranslations), prefix: nameof(LegacyTranslations.RegisterEnglish));
            Patch(harmony, rollback, translated, typeof(LegacyTranslations), prefix: nameof(LegacyTranslations.Register));
        }, "translations", LegacyTranslations.Detach);
        TryInstall(LegacyPluginGuids.CommonApi, "1.6.7", (assembly, rollback) =>
        {
            var module = assembly.GetType("CommonAPI.Systems.TabSystem", true)!;
            var data = assembly.GetType("CommonAPI.Systems.TabData", true)!;
            var register = Returning(module, "RegisterTab", typeof(int), typeof(string), data);
            var lookup = Returning(module, "GetTabId", typeof(int), typeof(string));
            var all = Returning(module, "GetAllTabs", data.MakeArrayType());
            var registry = module.GetField("tabsRegistry", Static)?.GetValue(null)
                ?? throw new MissingFieldException(module.FullName, "tabsRegistry");
            foreach (var patchName in new[] { "UIItemPickerPatch", "UIRecipePickerPatch", "UIReplicatorPatch" })
            {
                var patch = assembly.GetType("CommonAPI.Patches." + patchName, true)!;
                var create = patch.GetMethod("Create", Static) ?? throw new MissingMethodException(patch.FullName, "Create");
                var surface = create.GetParameters().Single().ParameterType;
                RequireProjection(surface, "_OnCreate", typeof(TabRuntimePatches));
                Patch(harmony, rollback, create, typeof(LegacyTabs), prefix: nameof(LegacyTabs.BeforeCreate), finalizer: nameof(LegacyTabs.AfterCreate));
            }
            Patch(harmony, rollback, all, typeof(LegacyTabs), postfix: nameof(LegacyTabs.Filter));
            Patch(harmony, rollback, lookup, typeof(LegacyTabs), prefix: nameof(LegacyTabs.Lookup));
            Patch(harmony, rollback, register, typeof(LegacyTabs), postfix: nameof(LegacyTabs.Registered));
            LegacyTabs.Attach(data);
            LegacyTabs.Import(registry);
        }, "tabs", LegacyTabs.Detach);
        TryInstall(LegacyPluginGuids.CommonApi, "1.6.7", (assembly, rollback) =>
        {
            RequireProjection(typeof(GameOption), nameof(GameOption.Apply), typeof(KeyBindRuntimePatches));
            var module = assembly.GetType("CommonAPI.Systems.CustomKeyBindSystem", true)!;
            var press = assembly.GetType("CommonAPI.Systems.PressKeyBind", true)!;
            var init = press.GetMethod("Init", new[] { typeof(BuiltinKey) });
            if (init == null || init.IsStatic || init.ReturnType != typeof(void)) throw new MissingMethodException(press.FullName, "Init");
            var patch = assembly.GetType("CommonAPI.Patches.KeyBindPatches", true)!;
            Patch(harmony, rollback, Method(patch, "AddKeyBind", typeof(UIOptionWindow)), typeof(LegacyKeys),
                prefix: nameof(LegacyKeys.BeforeCreate), finalizer: nameof(LegacyKeys.AfterCreate));
            Patch(harmony, rollback, init, typeof(LegacyKeys), postfix: nameof(LegacyKeys.Initialized));
            LegacyKeys.Attach(module, press);
        }, "keys", LegacyKeys.Detach);
        TryInstall(LegacyPluginGuids.LdbTool, "3.0.3", (assembly, rollback) =>
        {
            RequireProjection(typeof(VFPreload), "InvokeOnLoadWorkEnded", typeof(ProtoRegistrationRuntimePatches), requirePrefix: true);
            var type = assembly.GetType("xiaoye97.LDBTool", true)!;
            var post = assembly.GetType("xiaoye97.Patches.VFPreload_Patch", true)!;
            var pre = Method(post, "VFPreloadPrePatch");
            var after = Method(post, "VFPreloadPostPatch");
            var load = Harmony.GetPatchInfo(AccessTools.Method(typeof(VFPreload), "InvokeOnLoadWorkEnded")!);
            if (load == null || !load.Prefixes.Any(p => p.owner == LegacyPluginGuids.LdbTool && p.PatchMethod == pre) ||
                !load.Postfixes.Any(p => p.owner == LegacyPluginGuids.LdbTool && p.PatchMethod == after))
                throw new InvalidOperationException("Missing LDBTool VFPreload hooks");
            var flush = Method(type, "AddProtos", typeof(List<List<Proto>>));
            var hooks = new LegacyProtos.Hooks(Field(type, "Finshed", typeof(bool)),
                Field(type, "PreAddDataAction", typeof(Action)), Field(type, "PostAddDataAction", typeof(Action)),
                Field(type, "PreToAdd", typeof(List<List<Proto>>)), Field(type, "PostToAdd", typeof(List<List<Proto>>)),
                Field(type, "EditDataAction", typeof(Action<Proto>)), flush, Method(type, "SetBuildBar"));
            LegacyProtos.AttachLifecycle(hooks);
            Patch(harmony, rollback, flush, typeof(LegacyProtos), prefix: nameof(LegacyProtos.BeforeAdd), postfix: nameof(LegacyProtos.AfterAdd));
            Patch(harmony, rollback, pre, typeof(LegacyProtos), prefix: nameof(LegacyProtos.BeforePre));
            Patch(harmony, rollback, after, typeof(LegacyProtos), prefix: nameof(LegacyProtos.BeforePost), finalizer: nameof(LegacyProtos.AfterPost));
        }, "protos", LegacyProtos.Detach);
        TryInstall(LegacyPluginGuids.LdbTool, "3.0.3", (assembly, rollback) =>
        {
            RequireProjection(typeof(UIBuildMenu), nameof(UIBuildMenu.StaticLoad), typeof(BuildBarRuntimePatches));
            var type = assembly.GetType("xiaoye97.LDBTool", true)!;
            Field(type, "Finshed", typeof(bool));
            Field(type, "BuildBarDict", typeof(Dictionary<int, Dictionary<int, int>>));
            var direct = Method(type, "SetBuildBar", typeof(int), typeof(int), typeof(int));
            var flush = Method(type, "SetBuildBar");
            Patch(harmony, rollback, flush, typeof(LegacyBuildBar), prefix: nameof(LegacyBuildBar.Flush));
            Patch(harmony, rollback, direct, typeof(LegacyBuildBar), prefix: nameof(LegacyBuildBar.SetBuildBar));
        }, "buildBar");
        TryInstall(LegacyPluginGuids.BuildBarTool, "1.0.4", (assembly, rollback) =>
        {
            RequireProjection(typeof(UIBuildMenu), "_OnOpen", typeof(BuildBarRuntimePatches));
            RequireProjection(typeof(UIBuildMenu), "_OnUpdate", typeof(BuildBarRuntimePatches));
            var type = assembly.GetType("BuildBarTool.BuildBarToolPlugin", true)!;
            Field(type, "protoIds", typeof(int[,]));
            Field(type, "protos", typeof(ItemProto[,]));
            Field(type, "extendedCategories", typeof(bool[]));
            Field(type, "forceShowAllButtons", typeof(bool));
            Field(type, "RebindBuildBarCompatibility", typeof(bool));
            Patch(harmony, rollback, Method(type, "PostLoadData"), typeof(LegacyBuildBar),
                prefix: nameof(LegacyBuildBar.BeforePostLoad), finalizer: nameof(LegacyBuildBar.AfterPostLoad));
        }, "buildBar");
        TryInstall(LegacyPluginGuids.DspModSave, "1.2.2", (assembly, rollback) =>
        {
            RequireProjection(typeof(GameData), nameof(GameData.NewGame), typeof(SaveRuntimePatches));
            RequireProjection(typeof(GameSave), nameof(GameSave.SaveCurrentGame), typeof(SaveRuntimePatches));
            RequireProjection(typeof(GameSave), nameof(GameSave.LoadCurrentGame), typeof(SaveRuntimePatches), load: true);
            var type = assembly.GetType("crecheng.DSPModSave.DSPModSavePlugin", true)!;
            var settings = assembly.GetType("crecheng.DSPModSave.ModSaveSettings", true)!;
            var contract = assembly.GetType("crecheng.DSPModSave.IModCanSave", true)!;
            var field = Field(type, "allModData", typeof(Dictionary<,>).MakeGenericType(typeof(string), settings));
            var register = Method(type, "RegisterModSaveHandler", typeof(BaseUnityPlugin));
            var remove = Method(type, "RemoveModSaveManually", typeof(BaseUnityPlugin));
            Patch(harmony, rollback, remove, typeof(LegacySaveHandlers), postfix: nameof(LegacySaveHandlers.Removed));
            Patch(harmony, rollback, register, typeof(LegacySaveHandlers), postfix: nameof(LegacySaveHandlers.Registered));
            LegacySaveHandlers.Attach((IDictionary)field.GetValue(null)!, settings, contract);
        }, "saves", LegacySaveHandlers.Detach);
    }

    internal static void Dispose()
    {
        LegacyTranslations.Detach();
        LegacyTabs.Detach();
        LegacyKeys.Detach();
        LegacyProtos.Detach();
        LegacySaveHandlers.Detach();
        installed.Clear();
        TakeoverRegistry.Default.Reset();
    }

    private static void TryInstall(string guid, string version, Action<Assembly, Stack<Action>> install, string capability, Action? detach = null)
    {
        var key = guid + "/" + capability;
        if (installed.Contains(key)) return;
        var rollback = new Stack<Action>();
        try
        {
            var assembly = LegacyCoexistenceRuntime.FindPluginAssembly(guid, version);
            if (assembly == null) return;
            if (detach != null) rollback.Push(detach);
            install(assembly, rollback);
            installed.Add(key);
            TakeoverRegistry.Default.Installed(guid, capability);
        }
        catch (Exception ex)
        {
            var failure = ex.Message;
            while (rollback.Count != 0)
            {
                try { rollback.Pop()(); }
                catch (Exception undo) { failure += $". Rollback failed: {undo.Message}"; }
            }
            TakeoverRegistry.Default.Fallback(guid, failure, capability);
            DspCore.Logger?.LogWarning($"DSPCore legacy routing for {key}: {failure}");
        }
    }

    private static FieldInfo Field(Type type, string name, Type expected)
    {
        var field = type.GetField(name, Static);
        return field != null && field.FieldType == expected ? field : throw new MissingFieldException(type.FullName, name);
    }

    private static MethodInfo Method(Type type, string name, params Type[] signature)
        => Returning(type, name, typeof(void), signature);

    private static MethodInfo Returning(Type type, string name, Type result, params Type[] signature)
    {
        var method = type.GetMethod(name, Static | BindingFlags.ExactBinding, null, signature, null);
        return method != null && method.ReturnType == result && !method.ContainsGenericParameters
            ? method : throw new MissingMethodException(type.FullName, name);
    }

    private static void RequireProjection(Type type, string name, Type bridge, bool load = false, bool requirePrefix = false)
    {
        var target = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
        var patches = Harmony.GetPatchInfo(target);
        bool Owned(HarmonyLib.Patch p) => p.owner == DSPCorePlugin.PluginGuid && p.PatchMethod.DeclaringType == bridge;
        if (patches == null || (requirePrefix && !patches.Prefixes.Any(Owned)) ||
            (load ? !patches.Prefixes.Any(Owned) || !patches.Finalizers.Any(Owned) : !patches.Postfixes.Any(Owned)))
            throw new InvalidOperationException($"Missing DSPCore bridge for {type.Name}.{name}");
    }

    private static void Patch(Harmony harmony, Stack<Action> rollback, MethodInfo target, Type bridge, string? prefix = null,
        string? postfix = null, string? finalizer = null)
    {
        bool Matches(IEnumerable<HarmonyLib.Patch> patches, string? name) => name == null || patches.Any(p =>
            p.owner == DSPCorePlugin.PluginGuid && p.PatchMethod.DeclaringType == bridge && p.PatchMethod.Name == name);
        bool Installed()
        {
            var info = Harmony.GetPatchInfo(target);
            return info != null && Matches(info.Prefixes, prefix) && Matches(info.Postfixes, postfix) && Matches(info.Finalizers, finalizer);
        }
        if (Installed()) return;
        var previous = Harmony.GetPatchInfo(target);
        HarmonyMethod? Prepare(string? name, IEnumerable<HarmonyLib.Patch>? existing)
        {
            if (name == null || existing != null && Matches(existing, name)) return null;
            var method = AccessTools.Method(bridge, name) ?? throw new MissingMethodException(bridge.FullName, name);
            rollback.Push(() => harmony.Unpatch(target, method));
            return new HarmonyMethod(bridge, name);
        }
        harmony.Patch(target, prefix: Prepare(prefix, previous?.Prefixes),
            postfix: Prepare(postfix, previous?.Postfixes), finalizer: Prepare(finalizer, previous?.Finalizers));
        if (!Installed()) throw new InvalidOperationException($"Patch verification failed for {target}");
    }
}
