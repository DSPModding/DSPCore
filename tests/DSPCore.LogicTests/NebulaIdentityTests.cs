using System.IO;
using System.Text;
using DSPCore.NebulaAdapter;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void NebulaIdentity()
    {
        var host = new ProtoIdSnapshot([new(ProtoKind.Model, "factory", "tower", 1010, 2, "tower/path")]);
        var different = new ProtoIdSnapshot([new(ProtoKind.Model, "factory", "tower", 1011, 2, "tower/path"), new(ProtoKind.Signal, "factory", "stop", 201)]);
        string version = NebulaProtoIdHandshake.Version("1.0.0", host);
        string differentVersion = NebulaProtoIdHandshake.Version("1.0.0", different);
        Contains(version, host.Digest.Substring(0, 16), "short digest prefix");
        string closeReason = $"org.dspmodding.dspcore.nebula-adapter;{version};{differentVersion}";
        True(Encoding.UTF8.GetByteCount(closeReason) <= 123, "fits WebSocket close reason limit");
        var longVersion = NebulaProtoIdHandshake.Version(new string('版', 20), host);
        True(Encoding.UTF8.GetByteCount(longVersion) <= 43, "no-sync long core fits the close reason");
        False(NebulaProtoIdHandshake.Matches(longVersion, NebulaProtoIdHandshake.Version(new string('版', 21), host), longVersion), "long core still checked without mod sync");
        True(NebulaProtoIdHandshake.Matches(version, version, version), "same protocol");
        False(NebulaProtoIdHandshake.Matches(version, NebulaProtoIdHandshake.Version("1.0.1", host), version), "core version");
        False(NebulaProtoIdHandshake.Matches(version, differentVersion, version), "different digest");
        False(NebulaProtoIdHandshake.Matches(version, version.Replace("ids1", "ids2"), version), "protocol version");
        var settings = Multiplayer.Write(writer => NebulaProtoIdHandshake.Export(writer, host));
        foreach (var changed in new[]
        {
            new ProtoIdSnapshot([new(ProtoKind.Model, "factory", "tower", 1010, 3, "tower/path")]),
            new ProtoIdSnapshot([new(ProtoKind.Model, "factory", "tower", 1010, 2, "tower/alternate")]),
            new ProtoIdSnapshot([new(ProtoKind.Model, "other", "tower", 1010, 2, "tower/path")])
        })
        {
            var local = NebulaProtoIdHandshake.Version("1.0.0", changed);
            False(NebulaProtoIdHandshake.Matches(version, local, local), "equal base ID cannot hide a changed range, binding or owner");
            Reject<InvalidDataException>(() => Multiplayer.Read(settings, reader => NebulaProtoIdHandshake.Import(reader, changed)));
        }
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        using var r = new BinaryReader(stream);
        NebulaProtoIdHandshake.Export(w, host);
        long end = stream.Length;
        w.Write(12345);
        stream.Position = 0;
        NebulaProtoIdHandshake.Import(r, host);
        Equal(end, stream.Position, "settings frame");
        Equal(12345, r.ReadInt32(), "next mod intact");
        stream.Position = 0;
        try { NebulaProtoIdHandshake.Import(r, different); throw new System.Exception("expected mismatch"); }
        catch (InvalidDataException ex)
        {
            Contains(ex.Message, "factory:tower", "identity");
            Contains(ex.Message, "1011", "local ID");
            Contains(ex.Message, "1010", "remote ID");
            Contains(ex.Message, "factory:stop", "missing signal");
        }
        Equal(end, stream.Position, "identity mismatch consumes only the rejected frame");
        Equal(12345, r.ReadInt32(), "next mod survives mismatch diagnostics");
        foreach (int length in new[] { -1, 0, int.MaxValue, (int)end })
        {
            stream.Position = 0; w.Write(length); stream.Position = 0;
            Reject<InvalidDataException>(() => NebulaProtoIdHandshake.Import(r, host));
        }
        stream.SetLength(0); stream.Position = 0; w.Write(1024); stream.Position = 0;
        Reject<EndOfStreamException>(() => NebulaProtoIdHandshake.Import(r, host));
    }
}
