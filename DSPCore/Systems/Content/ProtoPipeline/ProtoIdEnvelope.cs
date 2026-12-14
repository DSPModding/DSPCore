using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace DSPCore;

// 尾部长度允许读档前直接定位，读取结束后还原调用方的流位置。
internal static class ProtoIdEnvelope
{
    internal const ulong Blueprint = 0x31504245524F4344;
    internal const ulong Save = 0x31565345524F4344;
    private const int Overhead = 8 + 4 + 32 + 4 + 8;

    internal static void Write(BinaryWriter writer, ulong magic, byte[] data)
    {
        CheckSize(magic, data.Length);
        using var sha = SHA256.Create();
        writer.Write(magic);
        writer.Write(1);
        writer.Write(data);
        writer.Write(sha.ComputeHash(data));
        writer.Write(data.Length);
        writer.Write(~magic);
    }

    internal static byte[]? Read(BinaryReader reader, ulong magic)
    {
        var stream = reader.BaseStream;
        if (!stream.CanSeek) return null;
        long position = stream.Position;
        try
        {
            if (stream.Length - position < 12) return null;
            stream.Position = stream.Length - 12;
            int length = reader.ReadInt32();
            if (reader.ReadUInt64() != ~magic) return null;
            CheckSize(magic, length);
            long start = stream.Length - Overhead - length;
            if (start < position || (magic == Blueprint && start != position)) throw new InvalidDataException("Invalid DSPCore footer offset.");
            stream.Position = start;
            if (reader.ReadUInt64() != magic || reader.ReadInt32() != 1) throw new InvalidDataException("Invalid DSPCore footer version.");
            var data = reader.ReadBytes(length);
            using var sha = SHA256.Create();
            if (!sha.ComputeHash(data).SequenceEqual(reader.ReadBytes(32))) throw new InvalidDataException("DSPCore footer checksum failed.");
            return data;
        }
        finally { stream.Position = position; }
    }

    private static void CheckSize(ulong magic, int length)
    {
        if (length < 1 || length > (magic == Save ? ProtoIdSnapshot.MaxBytes : 64 * 1024 * 1024))
            throw new InvalidDataException("Invalid DSPCore footer size.");
    }
}
