using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    // 只调用本机未打补丁的二进制读写方法。绕开依赖游戏状态的 BlueprintData.Reset 和 Unity 初始化。
    private static BlueprintData WireRoundTrip(BlueprintData body, ProtoIdSnapshot active)
    {
        string props = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../DefaultPath.props"));
        string? game = File.Exists(props) ? XDocument.Load(props).Descendants("DSPGameDir").FirstOrDefault()?.Value : null;
        string path = Path.Combine(game ?? "", "DSPGAME_Data", "Managed", "Assembly-CSharp.dll");
        if (!File.Exists(path))
        {
            Console.WriteLine("[SKIP] Installed vanilla blueprint codec unavailable. Testing the projection directly.");
            return body;
        }
        var assembly = Assembly.LoadFrom(path);
        var dataType = assembly.GetType("BlueprintData", true)!;
        var buildingType = assembly.GetType("BlueprintBuilding", true)!;
        var fields = typeof(BlueprintBuilding).GetFields().Where(f => f.FieldType != typeof(BlueprintBuilding))
            .Select(f => (Stub: f, Native: buildingType.GetField(f.Name)!)).ToArray();
        var buildings = dataType.GetField("buildings")!;
        object ToGame(BlueprintData source)
        {
            var data = RuntimeHelpers.GetUninitializedObject(dataType);
            dataType.GetField("areas")!.SetValue(data, Array.CreateInstance(assembly.GetType("BlueprintArea", true)!, 0));
            var array = Array.CreateInstance(buildingType, source.buildings.Length);
            foreach (var b in source.buildings)
            {
                object target = RuntimeHelpers.GetUninitializedObject(buildingType);
                foreach (var field in fields) field.Native.SetValue(target, field.Stub.GetValue(b));
                array.SetValue(target, b.index);
            }
            foreach (var b in source.buildings)
            {
                var target = array.GetValue(b.index);
                if (b.inputObj != null) buildingType.GetField("inputObj")!.SetValue(target, array.GetValue(b.inputObj.index));
                if (b.outputObj != null) buildingType.GetField("outputObj")!.SetValue(target, array.GetValue(b.outputObj.index));
            }
            buildings.SetValue(data, array);
            return data;
        }
        byte[] Export(BlueprintData source, bool includeExtension = true)
        {
            using var buffer = new MemoryStream();
            using var w = new BinaryWriter(buffer);
            dataType.GetMethod("Export")!.Invoke(ToGame(source), [w]);
            if (includeExtension) BlueprintIdentity.WriteTail(source, w);
            return buffer.ToArray();
        }
        var vanilla = new BlueprintData { buildings = [new BlueprintBuilding { itemId = 2001, modelIndex = 35, parameters = [1001, 99] }] };
        SequenceEqual(Export(vanilla, false), Export(BlueprintIdentity.Project(vanilla, active)), "vanilla binary identity");
        byte[] bytes = Export(body);
        byte[] native = Export(body, false);
        True(bytes.Length > native.Length, "modded share adds identity data");
        SequenceEqual(native, bytes[..native.Length], "unmodified game prefix");
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, true)) gzip.Write(bytes);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        string message = $"BLUEPRINT:1,0,{body.icon0},{body.icon1},{body.icon2},{body.icon3},{body.icon4},0,0,0.10.0,,,,,\"" + Convert.ToBase64String(compressed.ToArray());
        var hash = assembly.GetType("MD5F", true)!.GetMethod("Compute", flags, [typeof(string)])!.Invoke(null, [message]);
        var signature = dataType.GetMethod("CheckSignature", flags)!;
        var target = RuntimeHelpers.GetUninitializedObject(dataType);
        Equal(0, Convert.ToInt32(signature.Invoke(target, [message + "\"" + hash])), "vanilla MD5F accepts compressed extension");
        compressed.Position = 0;
        using var input = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Decompress)) gzip.CopyTo(input);
        input.Position = 0;
        using var r = new BinaryReader(input);
        var imported = RuntimeHelpers.GetUninitializedObject(dataType);
        dataType.GetMethod("Import")!.Invoke(imported, [r]);
        Equal((long)native.Length, input.Position, "game Import ends at native prefix boundary");
        SequenceEqual(bytes[native.Length..], input.ToArray()[native.Length..], "share preserves full extension");
        True(ProtoIdEnvelope.Read(r, ProtoIdEnvelope.Blueprint) != null, "vanilla stops exactly at the extension");
        Equal((long)native.Length, input.Position, "inspection leaves extension available for actual restore");
        var result = (Array)buildings.GetValue(imported)!;
        Equal(body.buildings.Length, result.Length, "vanilla body count");
        var restored = new BlueprintBuilding[result.Length];
        for (int i = 0; i < result.Length; i++)
        {
            var b = restored[i] = new BlueprintBuilding();
            foreach (var field in fields) field.Stub.SetValue(b, field.Native.GetValue(result.GetValue(i)));
        }
        foreach (var b in restored)
        {
            if (b.tempInputObjIdx >= 0) b.inputObj = restored[b.tempInputObjIdx];
            if (b.tempOutputObjIdx >= 0) b.outputObj = restored[b.tempOutputObjIdx];
        }
        Console.WriteLine($"[PASS] Unpatched blueprint binary codec {assembly.ManifestModule.ModuleVersionId}, {bytes.Length - native.Length} tail bytes");
        return new BlueprintData { buildings = restored, icon0 = body.icon0, icon1 = body.icon1, icon2 = body.icon2, icon3 = body.icon3, icon4 = body.icon4 };
    }
}
