namespace DSPCore.Packaging;

using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

internal static class PackageVersion
{
    internal static string Validate(string root, string configuration)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
        var version = manifest.RootElement.GetProperty("version_number").GetString();
        if (!Version.TryParse(version, out var parsed) || parsed.Build < 0 || parsed.Revision >= 0 || parsed.ToString() != version)
            throw new InvalidDataException("manifest.json version_number must have the form major.minor.patch.");

        var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
        Check("Directory.Build.props DSPCoreVersion", props.Descendants("DSPCoreVersion").Single().Value, version);

        // Only the [package] version in the repository's tcli configuration describes this ZIP.
        var package = File.ReadLines(Path.Combine(root, "thunderstore.toml")).Select(line => line.Trim())
            .SkipWhile(line => line != "[package]").Skip(1).TakeWhile(line => !line.StartsWith('['));
        var versions = package.Select(line => Regex.Match(line, "^versionNumber\\s*=\\s*\"([^\"]+)\"\\s*(?:#.*)?$"))
            .Where(match => match.Success).ToArray();
        if (versions.Length != 1)
            throw new InvalidDataException("Expected one [package] versionNumber in thunderstore.toml.");
        Check("thunderstore.toml versionNumber", versions[0].Groups[1].Value, version);

        foreach (var name in new[] { "DSPCore", "DSPCore.Preloader", "DSPCore.NebulaAdapter" })
        {
            var path = Path.Combine(root, name, "bin", configuration, name + ".dll");
            using var file = File.OpenRead(path);
            using var pe = new PEReader(file);
            var reader = pe.GetMetadataReader();
            var assembly = reader.GetAssemblyDefinition();
            Check(path, reader.GetString(assembly.Name), name);
            Check(name + " AssemblyVersion", assembly.Version.ToString(), version + ".0");
            Check(name + " FileVersion", ReadAttribute(reader, "AssemblyFileVersionAttribute"), version + ".0");
            Check(name + " configuration", ReadAttribute(reader, "AssemblyConfigurationAttribute"), configuration);
            if (name == "DSPCore")
            {
                CheckConstant(reader, "DSPCore", "DspCore", "Version", version);
                CheckConstant(reader, "DSPCore", "DSPCorePlugin", "PluginVersion", version);
            }
            else if (name == "DSPCore.NebulaAdapter")
            {
                CheckConstant(reader, name, "DSPCoreNebulaAdapterPlugin", "PluginVersion", version);
            }
        }
        return version;
    }

    // Read the shipped metadata without loading the game, BepInEx or Nebula into the packaging process.
    private static string? ReadAttribute(MetadataReader reader, string name)
    {
        foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)parent);
            if (reader.GetString(type.Namespace) != "System.Reflection" || reader.GetString(type.Name) != name) continue;
            var blob = reader.GetBlobReader(attribute.Value);
            if (blob.ReadUInt16() == 1) return blob.ReadSerializedString();
        }
        return null;
    }

    private static void CheckConstant(MetadataReader reader, string ns, string typeName, string fieldName, string version)
    {
        var type = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
            .Single(t => reader.GetString(t.Name) == typeName && reader.GetString(t.Namespace) == ns);
        var field = type.GetFields().Select(reader.GetFieldDefinition).Single(f => reader.GetString(f.Name) == fieldName);
        var value = reader.GetConstant(field.GetDefaultValue());
        var blob = reader.GetBlobReader(value.Value);
        Check(typeName + "." + fieldName, blob.ReadUTF16(blob.Length), version);
    }

    private static void Check(string source, string? actual, string expected)
    {
        if (actual != expected)
            throw new InvalidDataException($"{source} expected {expected}, found {actual ?? "<missing>"}.");
    }
}
