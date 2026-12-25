namespace DSPCore.Packaging;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

internal static class Program
{
    private const string PackageOwner = "DSPModding";
    private const string PackageName = "DSPCore";
    private const string LegacyNebulaAdapterPackageName = "DSPCore_NebulaAdapter";

    private static IReadOnlyList<PackageFile> CreateCoreFiles(string configuration) => new[]
    {
        new PackageFile("manifest.json", "manifest.json", required: true),
        new PackageFile("LICENSE", "LICENSE", required: false),
        new PackageFile("DSPCore/bin/" + configuration + "/DSPCore.dll", "plugins/DSPCore/DSPCore.dll", required: true),
        new PackageFile("DSPCore/bin/" + configuration + "/DSPCore.xml", "plugins/DSPCore/DSPCore.xml", required: true),
        new PackageFile("DSPCore.NebulaAdapter/bin/" + configuration + "/DSPCore.NebulaAdapter.dll", "plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge", required: true),
        new PackageFile("DSPCore.Preloader/bin/" + configuration + "/DSPCore.Preloader.dll", "patchers/DSPCore.Preloader.dll", required: true)
    };

    private static int Main(string[] args)
    {
        try
        {
            var configuration = args.Length == 0 ? "Release" : args[0];
            if (args.Length > 1 || (configuration != "Debug" && configuration != "Release"))
            {
                throw new ArgumentException("Usage: DSPCore.Packaging [Debug|Release]");
            }

            var root = FindRepositoryRoot(AppDomain.CurrentDomain.BaseDirectory);
            var version = PackageVersion.Validate(root, configuration);
            Console.WriteLine($"Packaging {PackageName} {version} ({configuration})");
            var artifactsRoot = Path.Combine(root, "artifacts", "thunderstore");
            var coreStagingRoot = Path.Combine(artifactsRoot, PackageName);
            var coreZipPath = Path.Combine(artifactsRoot, PackageOwner + "-" + PackageName + "-" + version + ".zip");

            Directory.CreateDirectory(artifactsRoot);
            CleanupLegacyAdapterArtifacts(artifactsRoot, version);
            BuildPackage(root, coreStagingRoot, coreZipPath, CreateCoreFiles(configuration));

            Console.WriteLine("DSPCore Thunderstore package staged at: " + coreStagingRoot);
            Console.WriteLine("DSPCore Thunderstore package zip: " + coreZipPath);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void CleanupLegacyAdapterArtifacts(string artifactsRoot, string version)
    {
        var legacyStaging = Path.Combine(artifactsRoot, LegacyNebulaAdapterPackageName);
        if (Directory.Exists(legacyStaging))
        {
            Directory.Delete(legacyStaging, recursive: true);
        }

        var legacyZip = Path.Combine(artifactsRoot, PackageOwner + "-" + LegacyNebulaAdapterPackageName + "-" + version + ".zip");
        if (File.Exists(legacyZip))
        {
            File.Delete(legacyZip);
        }
    }

    private static void BuildPackage(
        string root,
        string stagingRoot,
        string zipPath,
        IReadOnlyList<PackageFile> files)
    {
        var chinese = ReadStoreSection(root, "README.md");
        var english = ReadStoreSection(root, "README-EN.md");
        var readme = $"""
            # {PackageName}

            <details open>
            <summary>简体中文</summary>

            {chinese}

            </details>

            <details>
            <summary>English</summary>

            {english}

            </details>
            """;

        ResetDirectory(stagingRoot);
        File.WriteAllText(Path.Combine(stagingRoot, "README.md"), readme + Environment.NewLine);

        foreach (var file in files)
        {
            CopyPackageFile(root, stagingRoot, file);
        }

        EnsureIcon(root, stagingRoot);
        CopyDeveloperFiles(root, stagingRoot);

        const string editor = "tools/DSPCore.LayoutEditor";
        var assets = new List<string> { "index.html", "styles.css", "README.md", "README-EN.md" };
        foreach (var script in Directory.GetFiles(Path.Combine(root, editor, "js"), "*.js"))
            assets.Add("js/" + Path.GetFileName(script));
        foreach (var asset in assets)
            CopyPackageFile(root, stagingRoot, new PackageFile(editor + "/" + asset, "plugins/DSPCore/LayoutEditor/" + asset, required: true));

        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        ZipFile.CreateFromDirectory(stagingRoot, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false, Encoding.UTF8);
    }

    private static string ReadStoreSection(string root, string fileName)
    {
        const string start = "<!-- thunderstore:start -->";
        const string end = "<!-- thunderstore:end -->";
        var lines = File.ReadAllLines(Path.Combine(root, fileName));
        var first = Array.IndexOf(lines, start);
        var last = Array.IndexOf(lines, end);
        if (first < 0 || last <= first || first != Array.LastIndexOf(lines, start) || last != Array.LastIndexOf(lines, end))
        {
            throw new InvalidDataException($"{fileName} must contain one {start} followed by one {end}.");
        }

        var section = string.Join(Environment.NewLine, lines, first + 1, last - first - 1).Trim();
        if (section.Length == 0)
        {
            throw new InvalidDataException($"The Thunderstore section in {fileName} is empty.");
        }

        var page = new Uri($"https://github.com/{PackageOwner}/{PackageName}/blob/main/{fileName}");
        return Regex.Replace(section, @"(\[[^\]\r\n]+\]\()([^\s()]+)\)", match =>
        {
            var target = match.Groups[2].Value;
            if (Uri.TryCreate(target, UriKind.Absolute, out _) || target.StartsWith('/'))
            {
                return match.Value;
            }

            return match.Groups[1].Value + new Uri(page, target).AbsoluteUri + ")";
        });
    }

    private static string FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DSPCore.sln")) &&
                File.Exists(Path.Combine(directory.FullName, "manifest.json")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Cannot find DSPCore repository root from " + startDirectory);
    }

    private static void CopyDeveloperFiles(string root, string stagingRoot)
    {
        void Copy(string path) => CopyPackageFile(root, stagingRoot,
            new PackageFile(path, "plugins/DSPCore/Developer/" + path, required: true));

        Copy("README.md");
        Copy("README-EN.md");
        Copy("tests/DSPCore.SmokeMod/README.md");
        foreach (var name in new[] { "README.md", "README-EN.md" })
        {
            Copy("DSPCore/Compatibility/Takeover/" + name);
            Copy("DSPCore/Systems/Interface/RecipeSurfaces/" + name);
        }
        Copy("tools/DSPCore.LayoutEditor/README.md");
        Copy("tools/DSPCore.LayoutEditor/README-EN.md");
        foreach (var file in new[] { "Starter.csproj", "Plugin.cs", "README.md", "README-EN.md" })
            Copy("Templates/Starter/" + file);
        foreach (var file in new[] { "Resource.csproj", "Locale/zh-CN.json", "Locale/en-US.json" })
            Copy("Templates/Resource/" + file);
        foreach (var language in new[] { "zh-CN", "en-US", "de-DE", "fr-FR", "es-ES", "ja-JA", "ko-KO", "ru-RU" })
            Copy($"Templates/Vanilla/{language}/Vanilla.cs");

        // Preserve relative links and exclude implementation sources, machine settings and build output.
        foreach (var source in Directory.EnumerateFiles(Path.Combine(root, "DSPCore/Authoring"), "*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(root, source).Replace('\\', '/');
            if (path.Contains("/bin/") || path.Contains("/obj/")) continue;
            if (path.EndsWith(".md", StringComparison.Ordinal) ||
                (path.Contains("/Examples/") && Path.GetExtension(path) is ".cs" or ".json"))
                Copy(path);
        }

        Copy("docs/DSPCore开发教程.pdf");
        Copy("docs/DSPCore模块接口参考手册.pdf");
    }

    private static void ResetDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }

        Directory.CreateDirectory(path);
    }

    private static void CopyPackageFile(string root, string stagingRoot, PackageFile file)
    {
        var source = Path.Combine(root, file.Source);
        if (!File.Exists(source))
        {
            if (file.Required)
            {
                throw new FileNotFoundException("Required package file is missing: " + source);
            }

            return;
        }

        var destination = Path.Combine(stagingRoot, file.Destination);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
    }

    private static void EnsureIcon(string root, string stagingRoot)
    {
        var source = Path.Combine(root, "icon.png");
        var destination = Path.Combine(stagingRoot, "icon.png");
        if (File.Exists(source))
        {
            File.Copy(source, destination, overwrite: true);
            return;
        }

        WriteDefaultIcon(destination);
    }

    private static void WriteDefaultIcon(string path)
    {
        const int size = 256;
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);

        using (var ihdr = new MemoryStream())
        {
            WriteUInt32BigEndian(ihdr, size);
            WriteUInt32BigEndian(ihdr, size);
            ihdr.WriteByte(8);
            ihdr.WriteByte(6);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            WritePngChunk(file, "IHDR", ihdr.ToArray());
        }

        using (var raw = new MemoryStream())
        {
            for (var y = 0; y < size; y++)
            {
                raw.WriteByte(0);
                for (var x = 0; x < size; x++)
                {
                    raw.WriteByte(32);
                    raw.WriteByte(94);
                    raw.WriteByte(145);
                    raw.WriteByte(255);
                }
            }

            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                raw.Position = 0;
                raw.CopyTo(zlib);
            }

            WritePngChunk(file, "IDAT", compressed.ToArray());
        }

        WritePngChunk(file, "IEND", Array.Empty<byte>());
    }

    private static void WritePngChunk(Stream output, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        WriteUInt32BigEndian(output, (uint)data.Length);
        output.Write(typeBytes, 0, typeBytes.Length);
        output.Write(data, 0, data.Length);

        var crcInput = new byte[typeBytes.Length + data.Length];
        Buffer.BlockCopy(typeBytes, 0, crcInput, 0, typeBytes.Length);
        Buffer.BlockCopy(data, 0, crcInput, typeBytes.Length, data.Length);
        WriteUInt32BigEndian(output, Crc32(crcInput));
    }

    private static void WriteUInt32BigEndian(Stream output, int value)
    {
        WriteUInt32BigEndian(output, unchecked((uint)value));
    }

    private static void WriteUInt32BigEndian(Stream output, uint value)
    {
        output.WriteByte((byte)(value >> 24));
        output.WriteByte((byte)(value >> 16));
        output.WriteByte((byte)(value >> 8));
        output.WriteByte((byte)value);
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xffffffffu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320u;
            }
        }

        return ~crc;
    }

    private sealed class PackageFile
    {
        public PackageFile(string source, string destination, bool required)
        {
            Source = source.Replace('/', Path.DirectorySeparatorChar);
            Destination = destination.Replace('/', Path.DirectorySeparatorChar);
            Required = required;
        }

        public string Source { get; }

        public string Destination { get; }

        public bool Required { get; }
    }
}
