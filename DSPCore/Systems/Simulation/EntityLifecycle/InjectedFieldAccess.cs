using System;
using System.Reflection;
using System.Reflection.Emit;

namespace DSPCore;

internal static class InjectedFieldAccess
{
    private delegate void EntityMarkerWriter(EntityData[] pool, int entityId, int customId, int customType);

    private static readonly FieldInfo? EntityCustomId = typeof(EntityData).GetField("customId", BindingFlags.Instance | BindingFlags.Public);
    private static readonly FieldInfo? EntityCustomType = typeof(EntityData).GetField("customType", BindingFlags.Instance | BindingFlags.Public);
    private static readonly FieldInfo? PrefabCustomData = typeof(PrefabDesc).GetField("customData", BindingFlags.Instance | BindingFlags.Public);
    private static readonly EntityMarkerWriter? CompiledWriter = BuildEntityMarkerWriter();

    public static void SetEntityMarker(PlanetFactory factory, int entityId, string marker)
    {
        if (CompiledWriter == null || factory?.entityPool == null || entityId < 0 || entityId >= factory.entityPool.Length)
        {
            return;
        }

        try
        {
            CompiledWriter(factory.entityPool, entityId, ComputeStableMarkerId(marker), 1);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.InjectedFieldAccess", ex);
        }
    }

    public static bool HasPrefabCustomData(PrefabDesc desc)
    {
        return PrefabCustomData != null && desc != null;
    }

    internal static int ComputeStableMarkerId(string marker)
    {
        unchecked
        {
            uint hash = 2166136261u;
            if (!string.IsNullOrEmpty(marker))
            {
                for (var i = 0; i < marker.Length; i++)
                {
                    hash ^= marker[i];
                    hash *= 16777619u;
                }
            }

            var signed = (int)(hash & 0x7FFFFFFFu);
            return signed == 0 ? 1 : signed;
        }
    }

    private static EntityMarkerWriter? BuildEntityMarkerWriter()
    {
        if (EntityCustomId == null && EntityCustomType == null)
        {
            return null;
        }

        try
        {
            var method = new DynamicMethod(
                "DSPCore_SetEntityMarker",
                typeof(void),
                new[] { typeof(EntityData[]), typeof(int), typeof(int), typeof(int) },
                typeof(InjectedFieldAccess).Module,
                skipVisibility: true);
            var il = method.GetILGenerator();

            if (EntityCustomId != null)
            {
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Ldelema, typeof(EntityData));
                il.Emit(OpCodes.Ldarg_2);
                il.Emit(OpCodes.Stfld, EntityCustomId);
            }

            if (EntityCustomType != null)
            {
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Ldelema, typeof(EntityData));
                il.Emit(OpCodes.Ldarg_3);
                il.Emit(OpCodes.Stfld, EntityCustomType);
            }

            il.Emit(OpCodes.Ret);
            return (EntityMarkerWriter)method.CreateDelegate(typeof(EntityMarkerWriter));
        }
        catch
        {
            return FallbackWrite;
        }
    }

    private static void FallbackWrite(EntityData[] pool, int entityId, int customId, int customType)
    {
        var boxed = (object)pool[entityId];
        EntityCustomId?.SetValue(boxed, customId);
        EntityCustomType?.SetValue(boxed, customType);
        pool[entityId] = (EntityData)boxed;
    }
}
