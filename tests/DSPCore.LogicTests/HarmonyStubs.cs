using System;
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
    public bool LoadsConstant(int number) => opcode == OpCodes.Ldc_I4 && Equals(operand, number);
}
