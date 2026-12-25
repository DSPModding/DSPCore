namespace DSPCore.Preloader;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

/// <summary>
/// DSPCore 的 BepInEx preloader 入口。
/// BepInEx preloader entry point for DSPCore.
/// </summary>
public static class Preloader
{
    private const string CommonApiPreloaderFileName = "CommonAPIPreloader.dll";
    private static ManualLogSource? logger;

    /// <summary>
    /// 获取需要在加载前处理的程序集。
    /// Gets assemblies that should be processed before loading.
    /// </summary>
    public static IEnumerable<string> TargetDLLs { get; } = new[] { "Assembly-CSharp.dll" };

    /// <summary>
    /// 初始化 preloader 日志。
    /// Initializes the preloader logger.
    /// </summary>
    public static void Initialize()
    {
        logger = Logger.CreateLogSource("DSPCore Preloader");
    }

    /// <summary>
    /// 在游戏程序集加载前应用 DSPCore patch。
    /// Applies DSPCore patches before the game assembly is loaded.
    /// </summary>
    /// <param name="assembly">目标程序集。Target assembly.</param>
    public static void Patch(AssemblyDefinition assembly)
    {
        var deferCommonApiOwned = HasActiveCommonApiPreloader();
        var changed = false;

        if (!deferCommonApiOwned)
        {
            changed |= AddPrefabDescFields(assembly);
            changed |= AddEnumLiteral(assembly, "ERecipeType", "Custom", 20);
        }
        else
        {
            logger?.LogInfo(
                "CommonAPIPreloader detected; deferring PrefabDesc.customData and ERecipeType.Custom to CommonAPIPreloader to prevent duplicate field injection.");
        }

        changed |= AddEnumLiteral(assembly, "EItemType", "Custom", 100);
        changed |= AddEnumLiteral(assembly, "EAmmoType", "Custom", 100);
        changed |= AddPlanetBirthResourcePoints(assembly);
        logger?.LogInfo(changed
            ? $"DSPCore preloader patched {assembly.Name.Name}."
            : $"DSPCore preloader found no missing fields in {assembly.Name.Name}.");
    }

    private static bool HasActiveCommonApiPreloader()
    {
        try
        {
            var patcherRoot = Paths.PatcherPluginPath;
            if (string.IsNullOrEmpty(patcherRoot) || !Directory.Exists(patcherRoot))
            {
                return false;
            }

            foreach (var file in Directory.EnumerateFiles(patcherRoot, CommonApiPreloaderFileName, SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFileName(file), CommonApiPreloaderFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning($"DSPCore preloader failed to probe CommonAPIPreloader presence: {ex.Message}");
        }

        return false;
    }

    private static bool AddPrefabDescFields(AssemblyDefinition assembly)
    {
        var prefabDesc = FindType(assembly, "PrefabDesc");
        if (prefabDesc == null)
        {
            return false;
        }

        return AddField(prefabDesc, "customData", DictionaryStringObject(assembly));
    }

    private static bool AddPlanetBirthResourcePoints(AssemblyDefinition assembly)
    {
        var planetData = FindType(assembly, "PlanetData");
        if (planetData == null)
        {
            return false;
        }

        var template = planetData.Fields.FirstOrDefault(f => f.Name == "birthResourcePoint0" && IsPoint(f));
        if (template == null || !planetData.Fields.Any(f => f.Name == "birthResourcePoint1" && IsPoint(f)))
        {
            return false;
        }

        var changed = false;
        for (int slot = 2; slot <= 4; slot++)
        {
            string name = "birthResourcePoint" + slot;
            if (planetData.Fields.Any(field => field.Name == name && !IsPoint(field)))
            {
                logger?.LogWarning($"PlanetData.{name} is not a writable Vector3. Stopping birth resource slot injection.");
                break;
            }
            changed |= AddField(planetData, name, template.FieldType);
        }
        return changed;

        static bool IsPoint(FieldDefinition field) => !field.IsStatic && !field.IsInitOnly && field.FieldType.FullName == "UnityEngine.Vector3";
    }

    private static bool AddEnumLiteral(AssemblyDefinition assembly, string enumTypeName, string fieldName, int value)
    {
        var enumType = FindType(assembly, enumTypeName);
        if (enumType == null || enumType.Fields.Any(field => field.Name == fieldName))
        {
            return false;
        }

        var underlying = enumType.Fields.FirstOrDefault(f => f.Name == "value__")?.FieldType.MetadataType;
        object constant = underlying switch
        {
            MetadataType.Byte => checked((byte)value),
            MetadataType.SByte => checked((sbyte)value),
            MetadataType.Int16 => checked((short)value),
            MetadataType.UInt16 => checked((ushort)value),
            MetadataType.UInt32 => checked((uint)value),
            MetadataType.Int64 => (long)value,
            MetadataType.UInt64 => checked((ulong)value),
            _ => value
        };

        var field = new FieldDefinition(fieldName, FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, enumType)
        {
            Constant = constant
        };
        enumType.Fields.Add(field);
        return true;
    }

    private static bool AddField(TypeDefinition type, string name, TypeReference fieldType)
    {
        if (type.Fields.Any(field => field.Name == name))
        {
            return false;
        }

        type.Fields.Add(new FieldDefinition(name, FieldAttributes.Public, fieldType));
        return true;
    }

    private static TypeDefinition? FindType(AssemblyDefinition assembly, string name)
    {
        return assembly.MainModule.Types.FirstOrDefault(type => type.Name == name);
    }

    private static TypeReference DictionaryStringObject(AssemblyDefinition assembly)
    {
        var module = assembly.MainModule;
        var dictionary = module.ImportReference(typeof(Dictionary<,>));
        var instance = new GenericInstanceType(dictionary);
        instance.GenericArguments.Add(module.TypeSystem.String);
        instance.GenericArguments.Add(module.TypeSystem.Object);
        return module.ImportReference(instance);
    }
}
