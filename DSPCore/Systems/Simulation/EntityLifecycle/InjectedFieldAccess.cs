using System.Reflection;

namespace DSPCore;

internal static class InjectedFieldAccess
{
    private static readonly FieldInfo? PrefabCustomData = typeof(PrefabDesc).GetField("customData", BindingFlags.Instance | BindingFlags.Public);

    public static bool HasPrefabCustomData(PrefabDesc desc)
    {
        return PrefabCustomData != null && desc != null;
    }
}
