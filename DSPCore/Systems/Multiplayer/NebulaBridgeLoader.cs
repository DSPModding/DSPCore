using System;
using System.IO;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;

namespace DSPCore;

internal static class NebulaBridgeLoader
{
    internal const string NebulaApiGuid = "dsp.nebula-multiplayer-api";
    internal const string BridgeRelativePath = "bridges/DSPCore.NebulaAdapter.bridge";
    private const string BridgeFileName = "DSPCore.NebulaAdapter.bridge";
    private const string EntryTypeName = "DSPCore.NebulaAdapter.DSPCoreNebulaAdapterPlugin";
    private const string ActivateMethodName = "TryActivateBridge";
    private const string DeactivateMethodName = "TryDeactivateBridge";

    private static bool activated;
    private static bool missingLogged;
    private static Assembly? loadedAssembly;
    private static Type? loadedEntryType;

    internal static bool TryActivate(ManualLogSource logger)
    {
        if (logger == null)
        {
            throw new ArgumentNullException(nameof(logger));
        }

        if (activated || MultiplayerRuntime.HasTransport)
        {
            return false;
        }

        if (!Chainloader.PluginInfos.ContainsKey(NebulaApiGuid))
        {
            return false;
        }

        string? bridgePath = null;
        try
        {
            if (loadedEntryType == null)
            {
                if (loadedAssembly == null)
                {
                    bridgePath = ResolveBridgePath();
                    if (bridgePath == null)
                    {
                        if (!missingLogged)
                        {
                            missingLogged = true;
                            logger.LogWarning($"Detected Nebula API ({NebulaApiGuid}), but '{BridgeRelativePath}' was not found next to DSPCore.dll.");
                        }
                        return false;
                    }
                    loadedAssembly = Assembly.Load(File.ReadAllBytes(bridgePath));
                }
                loadedEntryType = loadedAssembly.GetType(EntryTypeName, throwOnError: false);
            }

            var entryType = loadedEntryType;
            if (entryType == null)
            {
                logger.LogWarning($"DSPCore Nebula bridge at '{bridgePath ?? BridgeRelativePath}' does not expose {EntryTypeName}.");
                return false;
            }
            var activateMethod = entryType.GetMethod(
                ActivateMethodName,
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(ManualLogSource) },
                null);
            if (activateMethod == null)
            {
                logger.LogWarning($"DSPCore Nebula bridge at '{bridgePath ?? BridgeRelativePath}' does not expose {EntryTypeName}.{ActivateMethodName}(ManualLogSource).");
                return false;
            }

            var result = activateMethod.Invoke(null, new object[] { logger }) is bool ok && ok;
            if (result || MultiplayerRuntime.HasTransport)
            {
                activated = true;
                MultiplayerRuntime.RefreshNebulaAvailability();
            }
            return result;
        }
        catch (Exception ex)
        {
            logger.LogWarning($"Failed to lazy-load DSPCore Nebula bridge from '{bridgePath ?? BridgeRelativePath}': {ex}");
            return false;
        }
    }

    internal static void TryDeactivate()
    {
        if (!activated || loadedEntryType == null)
        {
            return;
        }

        try
        {
            var deactivateMethod = loadedEntryType.GetMethod(
                DeactivateMethodName,
                BindingFlags.Public | BindingFlags.Static,
                null,
                Type.EmptyTypes,
                null);
            deactivateMethod?.Invoke(null, null);
        }
        catch
        {
            // Ignore shutdown cleanup errors when unloading game domain.
        }
        finally
        {
            activated = false;
        }
    }

    private static string? ResolveBridgePath()
    {
        var baseDir = Path.GetDirectoryName(typeof(DSPCorePlugin).Assembly.Location);
        if (string.IsNullOrEmpty(baseDir))
        {
            return null;
        }

        var nestedPath = Path.Combine(baseDir, BridgeRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(nestedPath))
        {
            return nestedPath;
        }

        var flatPath = Path.Combine(baseDir, BridgeFileName);
        return File.Exists(flatPath) ? flatPath : null;
    }
}
