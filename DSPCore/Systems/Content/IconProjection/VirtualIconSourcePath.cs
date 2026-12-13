using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Bootstrap;

namespace DSPCore;

internal static class VirtualIconSourcePath
{
    internal static string Resolve(string path, string ownerModGuid, Assembly? ownerAssembly = null,
        string? rootPath = null, bool directory = false)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("An icon source path is required.", nameof(path));
        var tried = new List<string>();
        var exists = directory ? (Func<string, bool>)Directory.Exists : File.Exists;
        bool Found(string candidate)
        {
            tried.Add(candidate);
            return exists(candidate);
        }

        if (Path.IsPathRooted(path))
        {
            if (Found(path)) return Path.GetFullPath(path);
        }
        else
        {
            if (!string.IsNullOrEmpty(rootPath))
            {
                var packPath = Path.Combine(rootPath!, path);
                if (Found(packPath)) return Path.GetFullPath(packPath);
            }

            if (directory)
            {
                foreach (var registration in DspCore.Resources.GetResources())
                {
                    if (registration.OwnerModGuid != ownerModGuid) continue;
                    var registered = registration.ResolvePath(path);
                    if (Found(registered)) return Path.GetFullPath(registered);
                }
            }
            else if (DspCore.Resources.TryResolveExistingFile(ownerModGuid, path, out var found))
            {
                return Path.GetFullPath(found);
            }
            if (ownerAssembly != null && !ownerAssembly.IsDynamic && !string.IsNullOrEmpty(ownerAssembly.Location))
            {
                var ownerPath = Path.Combine(Path.GetDirectoryName(ownerAssembly.Location)!, path);
                if (Found(ownerPath)) return Path.GetFullPath(ownerPath);
            }

            if (Chainloader.PluginInfos.TryGetValue(ownerModGuid, out var info) && !string.IsNullOrEmpty(info.Location))
            {
                var pluginPath = Path.Combine(Path.GetDirectoryName(info.Location)!, path);
                if (Found(pluginPath)) return Path.GetFullPath(pluginPath);
            }

            if (Found(path)) return Path.GetFullPath(path);
        }

        var message = $"Icon source '{path}' for {ownerModGuid} was not found. Tried: {string.Join(", ", tried)}";
        throw directory ? new DirectoryNotFoundException(message) : new FileNotFoundException(message, path);
    }
}
