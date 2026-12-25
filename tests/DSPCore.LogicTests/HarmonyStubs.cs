using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace HarmonyLib;

public enum MethodType { Getter }

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HarmonyPatchAttribute : Attribute
{
    public HarmonyPatchAttribute()
    {
    }

    public HarmonyPatchAttribute(Type type, string methodName)
    {
    }

    public HarmonyPatchAttribute(Type type, string methodName, MethodType methodType) { }

    public HarmonyPatchAttribute(Type type, string methodName, Type[] argumentTypes)
    {
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyPostfixAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyPrefixAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyFinalizerAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HarmonyBeforeAttribute : Attribute
{
    public HarmonyBeforeAttribute(params string[] before)
    {
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HarmonyAfterAttribute : Attribute
{
    public HarmonyAfterAttribute(params string[] after)
    {
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HarmonyPriorityAttribute : Attribute
{
    public HarmonyPriorityAttribute(int priority)
    {
    }
}

public static class AccessTools
{
    private const BindingFlags AllFlags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    public delegate ref F FieldRef<T, F>(T instance);

    public static FieldRef<T, F> FieldRefAccess<T, F>(string fieldName)
    {
        var field = typeof(T).GetField(fieldName, AllFlags)
            ?? throw new MissingFieldException(typeof(T).FullName, fieldName);
        var method = new DynamicMethod("DSPCoreFieldRef", typeof(F).MakeByRefType(), new[] { typeof(T) }, typeof(AccessTools).Module, true);
        var il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldflda, field);
        il.Emit(OpCodes.Ret);
        return (FieldRef<T, F>)method.CreateDelegate(typeof(FieldRef<T, F>));
    }


    public static FieldInfo? Field(Type type, string name)
    {
        return type.GetField(name, AllFlags);
    }

    public static PropertyInfo? Property(Type type, string name)
    {
        return type.GetProperty(name, AllFlags);
    }

    public static MethodInfo? Method(Type type, string name, Type[]? parameters = null)
    {
        return parameters == null
            ? type.GetMethod(name, AllFlags)
            : type.GetMethod(name, AllFlags, null, parameters, null);
    }

    public static Type? TypeByName(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var found = assembly.GetType(name, throwOnError: false);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyTranspilerAttribute : Attribute { }

public sealed class CodeInstruction(OpCode code, object? value = null)
{
    public OpCode opcode = code;
    public object? operand = value;
    public List<Label> labels = new();
    public bool LoadsConstant(int number) => opcode == OpCodes.Ldc_I4 && Equals(operand, number);
    public bool LoadsField(FieldInfo? field) => field != null && opcode == OpCodes.Ldfld && ReferenceEquals(operand, field);
    public static CodeInstruction Call(Type type, string methodName) =>
        new(OpCodes.Call, AccessTools.Method(type, methodName));
    public CodeInstruction MoveLabelsFrom(CodeInstruction source)
    {
        if (source != null) labels.AddRange(source.labels);
        return this;
    }
}

public sealed class CodeMatch
{
    public CodeMatch(OpCode opcode, object? operand = null) { }
    public CodeMatch(Func<CodeInstruction, bool> predicate) { }
}

public sealed class CodeMatcher
{
    public CodeMatcher(IEnumerable<CodeInstruction> instructions, ILGenerator generator) { }
    public bool IsInvalid => false;
    public CodeMatcher MatchForward(bool useCache, params CodeMatch[] matches) => this;
    public CodeMatcher InsertAndAdvance(params CodeInstruction[] instructions) => this;
    public IEnumerable<CodeInstruction> InstructionEnumeration() => Array.Empty<CodeInstruction>();
}

public static class KeyBindCodeInstructionExtensions
{
    public static bool Calls(this CodeInstruction instruction, MethodInfo? method) => false;
    public static bool IsStloc(this CodeInstruction instruction) => false;
}

public class Patch
{
    public string owner;
    public string[] before;
    public string[] after;

    public MethodInfo PatchMethod { get; set; }

    public Patch(MethodInfo patchMethod, string? owner, string[]? before = null, string[]? after = null)
    {
        PatchMethod = patchMethod;
        this.owner = owner ?? string.Empty;
        this.before = before ?? Array.Empty<string>();
        this.after = after ?? Array.Empty<string>();
    }
}

public class Patches
{
    public readonly ReadOnlyCollection<Patch> Prefixes;
    public readonly ReadOnlyCollection<Patch> Postfixes;
    public readonly ReadOnlyCollection<Patch> Transpilers;
    public readonly ReadOnlyCollection<Patch> Finalizers;

    public ReadOnlyCollection<string> Owners { get; }

    public Patches(Patch[]? prefixes, Patch[]? postfixes, Patch[]? transpilers, Patch[]? finalizers)
    {
        Prefixes = Array.AsReadOnly(prefixes ?? Array.Empty<Patch>());
        Postfixes = Array.AsReadOnly(postfixes ?? Array.Empty<Patch>());
        Transpilers = Array.AsReadOnly(transpilers ?? Array.Empty<Patch>());
        Finalizers = Array.AsReadOnly(finalizers ?? Array.Empty<Patch>());
        Owners = Array.AsReadOnly(Prefixes
            .Concat(Postfixes)
            .Concat(Transpilers)
            .Concat(Finalizers)
            .Select(patch => patch.owner)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(owner => owner, StringComparer.Ordinal)
            .ToArray());
    }
}

public sealed class HarmonyMethod(Type type, string name)
{
    public MethodInfo Method { get; } = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
}

public sealed class Harmony(string owner)
{
    private static readonly Dictionary<MethodBase, Patches> Registered = new();

    public void Patch(MethodInfo target, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null, HarmonyMethod? finalizer = null)
    {
        var previous = GetPatchInfo(target);
        Patch[] Append(IEnumerable<Patch>? patches, HarmonyMethod? method)
        {
            var list = patches?.ToList() ?? [];
            if (method != null) list.Add(new Patch(method.Method, owner));
            return list.ToArray();
        }
        Registered[target] = new Patches(Append(previous?.Prefixes, prefix), Append(previous?.Postfixes, postfix),
            previous?.Transpilers.ToArray(), Append(previous?.Finalizers, finalizer));
    }

    public void Unpatch(MethodBase method, MethodInfo patch)
    {
        if (!Registered.TryGetValue(method, out var p)) return;
        Patch[] Keep(IEnumerable<Patch> entries) => entries.Where(e => e.PatchMethod != patch).ToArray();
        Registered[method] = new Patches(Keep(p.Prefixes), Keep(p.Postfixes), Keep(p.Transpilers), Keep(p.Finalizers));
    }

    public static IEnumerable<MethodBase> GetAllPatchedMethods()
    {
        return Registered.Keys.ToArray();
    }

    public static Patches? GetPatchInfo(MethodBase method)
    {
        return method != null && Registered.TryGetValue(method, out var patches) ? patches : null;
    }

    public static void SetPatchesForTests(MethodBase method, Patches patches)
    {
        Registered[method] = patches;
    }

    public static void ResetPatchesForTests()
    {
        Registered.Clear();
    }
}
