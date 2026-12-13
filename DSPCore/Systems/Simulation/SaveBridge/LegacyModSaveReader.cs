using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DSPCore;

/// <summary>
/// 只读解析旧 DSPModSave 的 `.moddsv` 侧车文件，为缺失的原生存档块提供兜底数据。
/// Read-only parser for legacy DSPModSave `.moddsv` sidecar files, used as a fallback for missing native save blocks.
/// </summary>
internal sealed class LegacyModSaveReader : IDisposable
{
    private const int ExpectedFileVersion = 1;

    /// <summary>
    /// 单个旧存档块允许声明上限的最大值。
    /// Upper bound for a declared limit on one legacy save block.
    /// </summary>
    internal const long MaxBlockBytesLimit = 64L * 1024 * 1024;

    private const int MaxEntryCount = 4096;
    private const int MaxKeyBytes = 1024;
    private const int ReservedHeaderLongCount = 5;
    private const int EntryFixedBytes = sizeof(long) * 2;
    private static readonly Encoding Utf8 = new UTF8Encoding();
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

    private readonly FileStream stream;
    private readonly Dictionary<string, BlockRange> blocks;

    private LegacyModSaveReader(FileStream stream, Dictionary<string, BlockRange> blocks)
    {
        this.stream = stream;
        this.blocks = blocks;
    }

    /// <summary>
    /// 尝试打开旧 `.moddsv` 文件；文件缺失时返回 null，解析失败时记录警告，不影响原生存档链路。
    /// Tries to open the legacy `.moddsv` file; returns null when missing and warns on unreadable data, without affecting the native save path.
    /// </summary>
    public static LegacyModSaveReader? TryOpen(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        FileStream? stream = null;
        try
        {
            var length = new FileInfo(path).Length;
            if (length < 51)
            {
                DspCore.Logger?.LogWarning($"DSPCore ignored legacy DSPModSave file {path}: implausible size {length} bytes.");
                return null;
            }

            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream, Utf8, true);
            var magic = reader.ReadBytes(3);
            if (magic.Length != 3 || magic[0] != (byte)'M' || magic[1] != (byte)'O' || magic[2] != (byte)'D')
            {
                throw new InvalidDataException("Legacy DSPModSave header is invalid.");
            }

            var version = reader.ReadInt32();
            if (version != ExpectedFileVersion)
            {
                DspCore.Logger?.LogWarning($"DSPCore ignored legacy DSPModSave file {path}: unsupported version {version}.");
                stream.Dispose();
                return null;
            }

            for (var i = 0; i < ReservedHeaderLongCount; i++)
            {
                reader.ReadInt64();
            }

            var count = reader.ReadInt32();
            if (count < 0 || count > MaxEntryCount || count > (length - stream.Position) / (1 + EntryFixedBytes))
            {
                throw new InvalidDataException($"Invalid legacy DSPModSave entry count {count}.");
            }

            var entries = new Dictionary<string, BlockRange>(count, StringComparer.Ordinal);
            for (var i = 0; i < count; i++)
            {
                if (length - stream.Position < 1 + EntryFixedBytes)
                {
                    throw new InvalidDataException($"Legacy DSPModSave entry {i} exceeds the end of the file.");
                }

                var key = ReadBoundedString(reader, stream, length, MaxKeyBytes);
                var begin = reader.ReadInt64();
                var end = reader.ReadInt64();
                if (entries.ContainsKey(key))
                {
                    throw new InvalidDataException($"Duplicate legacy DSPModSave entry {key}.");
                }

                entries.Add(key, new BlockRange(begin, end));
            }

            var directoryEnd = stream.Position;
            foreach (var entry in new List<KeyValuePair<string, BlockRange>>(entries))
            {
                var range = entry.Value;
                if (range.Begin < directoryEnd || range.End < range.Begin || range.End > length)
                {
                    entries.Remove(entry.Key);
                    DspCore.Logger?.LogWarning($"Skipped invalid legacy DSPModSave range for {entry.Key}.");
                }
            }

            DspCore.Logger?.LogInfo($"DSPCore opened legacy DSPModSave file {path} with {entries.Count} blocks.");
            return new LegacyModSaveReader(stream, entries);
        }
        catch (Exception ex)
        {
            stream?.Dispose();
            DspCore.Logger?.LogWarning($"DSPCore ignored legacy DSPModSave file {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 读取指定键的旧存档块；键缺失、长度越界或读取失败时返回 false。
    /// Reads the legacy block for a key; returns false when the key is missing, the length is out of bounds, or reading fails.
    /// </summary>
    public bool TryReadBlock(string key, long maxBytes, out byte[] data)
    {
        data = Array.Empty<byte>();
        if (!blocks.TryGetValue(key, out var range))
        {
            return false;
        }

        var length = range.End - range.Begin;
        if (length <= 0)
        {
            return false;
        }

        var limit = maxBytes < MaxBlockBytesLimit ? maxBytes : MaxBlockBytesLimit;
        if (limit <= 0 || length > limit || length > int.MaxValue)
        {
            DspCore.Logger?.LogWarning($"DSPCore skipped legacy DSPModSave block {key}: {length} bytes exceeds the {limit} byte limit.");
            return false;
        }

        try
        {
            stream.Position = range.Begin;
            var buffer = new byte[(int)length];
            var remaining = (int)length;
            var cursor = 0;
            while (remaining > 0)
            {
                var read = stream.Read(buffer, cursor, remaining);
                if (read <= 0)
                {
                    throw new EndOfStreamException($"Unexpected end of legacy DSPModSave block {key}.");
                }

                cursor += read;
                remaining -= read;
            }

            data = buffer;
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore failed to read legacy DSPModSave block {key}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 读取长度受限的字符串；长度前缀、剩余字节或 UTF-8 内容不合法时抛出异常。
    /// Reads a length-limited string; throws when the length prefix, the remaining bytes, or the UTF-8 content is invalid.
    /// </summary>
    internal static string ReadBoundedString(BinaryReader reader, Stream stream, long fileLength, int maxBytes)
    {
        var byteCount = 0;
        var shift = 0;
        while (true)
        {
            var current = reader.ReadByte();
            if (shift == 28 && current > 7) throw new InvalidDataException("Invalid save string length.");
            byteCount |= (current & 0x7F) << shift;
            if ((current & 0x80) == 0)
            {
                break;
            }

            shift += 7;
            if (shift > 28)
            {
                throw new InvalidDataException("Save string length prefix is invalid.");
            }
        }

        if (byteCount < 0 || byteCount > maxBytes)
        {
            throw new InvalidDataException($"String length {byteCount} exceeds the {maxBytes} byte limit.");
        }

        if (byteCount > fileLength - stream.Position)
        {
            throw new InvalidDataException($"String length {byteCount} exceeds the end of the file.");
        }

        if (byteCount == 0)
        {
            return string.Empty;
        }

        var bytes = reader.ReadBytes(byteCount);
        if (bytes.Length != byteCount)
        {
            throw new EndOfStreamException($"Unexpected end of save string ({bytes.Length}/{byteCount} bytes read).");
        }

        return StrictUtf8.GetString(bytes);
    }

    public void Dispose()
    {
        stream.Dispose();
    }

    private readonly struct BlockRange
    {
        public BlockRange(long begin, long end)
        {
            Begin = begin;
            End = end;
        }

        public long Begin { get; }

        public long End { get; }
    }
}
