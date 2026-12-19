using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DSPCore;

/// <summary>
/// 提供 tagged block 存档读写工具，字节布局为 Int32 数量、字符串 tag、Int32 载荷长度和载荷字节。
/// Provides tagged block save read/write helpers with an Int32 count, string tags, Int32 payload lengths and payload bytes.
/// </summary>
public static class SaveBlockFormat
{
    /// <summary>
    /// 列表读取默认的最大元素数量。
    /// Default maximum element count used when reading a list.
    /// </summary>
    public const int DefaultMaximumListCount = 1000000;

    internal const int MaximumSaveBlockCount = 4096;
    private const string ListItemTag = "Item";
    private const int MaximumSkipChunk = 4096;

    /// <summary>
    /// 写入多个 tagged block。
    /// Writes multiple tagged blocks.
    /// </summary>
    /// <param name="writer">目标写入器。Target writer.</param>
    /// <param name="blocks">存档块。Save blocks.</param>
    public static void WriteBlocks(BinaryWriter writer, IEnumerable<SaveBlock> blocks)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        if (blocks == null) throw new ArgumentNullException(nameof(blocks));

        SaveBlock[] blockList = blocks is SaveBlock[] array ? array : new List<SaveBlock>(blocks).ToArray();
        ValidateBlockCount(blockList.Length);
        for (int i = 0; i < blockList.Length; i++)
        {
            SaveBlock block = blockList[i];
            if (block == null) throw new ArgumentException("存档块不能为空。", nameof(blocks));
            ValidateWriteBlock(block.Tag, block.Write, nameof(blocks));
        }

        writer.Write(blockList.Length);
        for (int i = 0; i < blockList.Length; i++)
        {
            SaveBlock block = blockList[i];
            WriteBlock(writer, block.Tag, block.Write!);
        }
    }

    /// <summary>
    /// 以 FE3.x 元组风格写入多个具名存档块，字节布局与 SaveBlock 重载一致。
    /// Writes multiple named save blocks in the FE3.x tuple style with the same byte layout as the SaveBlock overload.
    /// </summary>
    /// <param name="writer">目标写入器。Target writer.</param>
    /// <param name="blocks">由标签和写入回调组成的存档块。Save blocks made of a tag and a write callback.</param>
    public static void WriteBlocks(this BinaryWriter writer, params (string tag, Action<BinaryWriter> write)[] blocks)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        if (blocks == null) throw new ArgumentNullException(nameof(blocks));

        ValidateBlockCount(blocks.Length);
        for (int i = 0; i < blocks.Length; i++)
        {
            (string tag, Action<BinaryWriter> write) = blocks[i];
            ValidateWriteBlock(tag, write, nameof(blocks));
        }

        writer.Write(blocks.Length);
        for (int i = 0; i < blocks.Length; i++)
        {
            (string tag, Action<BinaryWriter> write) = blocks[i];
            WriteBlock(writer, tag, write);
        }
    }

    /// <summary>
    /// 读取多个 tagged block，未知 tag 会被跳过。
    /// Reads multiple tagged blocks; unknown tags are skipped.
    /// </summary>
    /// <param name="reader">源读取器。Source reader.</param>
    /// <param name="blocks">存档块。Save blocks.</param>
    /// <param name="onBlockError">单块错误回调。Single block error callback.</param>
    public static void ReadBlocks(BinaryReader reader, IEnumerable<SaveBlock> blocks, Action<string, Exception>? onBlockError = null)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        if (blocks == null) throw new ArgumentNullException(nameof(blocks));

        var handlers = new Dictionary<string, Action<BinaryReader>>(StringComparer.Ordinal);
        foreach (SaveBlock block in blocks)
        {
            if (block == null) throw new ArgumentException("存档块不能为空。", nameof(blocks));
            if (string.IsNullOrEmpty(block.Tag)) throw new ArgumentException("存档块标签不能为空。", nameof(blocks));
            if (handlers.ContainsKey(block.Tag)) throw new ArgumentException($"存档块标签重复：{block.Tag}。", nameof(blocks));
            handlers.Add(block.Tag, block.Read);
        }

        int count = reader.ReadInt32();
        ValidateBlockCount(count);

        for (int i = 0; i < count; i++)
        {
            string tag = reader.ReadString();
            int length = ReadLength(reader, tag);
            if (!handlers.TryGetValue(tag, out Action<BinaryReader>? read))
            {
                SkipPayload(reader, tag, length);
                continue;
            }

            byte[] data = ReadExact(reader, tag, length);
            if (read == null) continue;

            try
            {
                using var stream = new MemoryStream(data);
                using var blockReader = new BinaryReader(stream, Encoding.UTF8);
                read(blockReader);
            }
            catch (Exception ex) when (SaveImportRejectedException.Find(ex) == null)
            {
                onBlockError?.Invoke(tag, ex);
            }
        }
    }

    /// <summary>
    /// 读取具名存档块并返回恢复状态，当前名称优先于别名，重复标签只应用一次，字段按声明顺序处理。
    /// Reads named save blocks and returns the recovery status; current names outrank aliases, duplicate tags apply once and fields run in declaration order.
    /// </summary>
    /// <param name="reader">源读取器。Source reader.</param>
    /// <param name="fields">具名字段声明。Named field declarations.</param>
    /// <returns>块列表的恢复状态。Recovery status of the block list.</returns>
    public static SaveRecoveryStatus ReadBlocks(this BinaryReader reader, params SaveField[] fields)
    {
        return ReadFields(reader, fields, null);
    }

    /// <summary>
    /// 读取具名存档块，使用错误回调接收单字段失败并返回恢复状态。
    /// Reads named save blocks, reports individual field failures through a callback and returns the recovery status.
    /// </summary>
    /// <param name="reader">源读取器。Source reader.</param>
    /// <param name="onBlockError">单字段错误回调。Single field error callback.</param>
    /// <param name="fields">具名字段声明。Named field declarations.</param>
    /// <returns>块列表的恢复状态。Recovery status of the block list.</returns>
    public static SaveRecoveryStatus ReadBlocks(this BinaryReader reader, Action<string, Exception>? onBlockError, params SaveField[] fields)
    {
        return ReadFields(reader, fields, onBlockError);
    }

    /// <summary>
    /// 读取具名存档块序列并返回恢复状态。
    /// Reads a sequence of named save blocks and returns the recovery status.
    /// </summary>
    /// <param name="reader">源读取器。Source reader.</param>
    /// <param name="fields">具名字段声明序列。Sequence of named field declarations.</param>
    /// <param name="onBlockError">单字段错误回调。Single field error callback.</param>
    /// <returns>块列表的恢复状态。Recovery status of the block list.</returns>
    public static SaveRecoveryStatus ReadBlocks(BinaryReader reader, IEnumerable<SaveField> fields, Action<string, Exception>? onBlockError = null)
    {
        if (fields == null) throw new ArgumentNullException(nameof(fields));
        SaveField[] fieldArray = fields is SaveField[] array ? array : new List<SaveField>(fields).ToArray();
        return ReadFields(reader, fieldArray, onBlockError);
    }

    /// <summary>
    /// 以 FE3.x 元组风格读取具名存档块并返回恢复状态。
    /// Reads named save blocks in the FE3.x tuple style and returns the recovery status.
    /// </summary>
    /// <param name="reader">源读取器。Source reader.</param>
    /// <param name="first">第一个字段声明。First field declaration.</param>
    /// <param name="remaining">其余字段声明。Remaining field declarations.</param>
    /// <returns>块列表的恢复状态。Recovery status of the block list.</returns>
    public static SaveRecoveryStatus ReadBlocks(this BinaryReader reader,
        (string tag, Action<BinaryReader> action) first,
        params (string tag, Action<BinaryReader> action)[] remaining)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        int extra = remaining?.Length ?? 0;
        var fields = new SaveField[extra + 1];
        fields[0] = SaveField.Read(first.tag, first.action);
        for (int i = 0; i < extra; i++)
        {
            (string tag, Action<BinaryReader> action) = remaining![i];
            fields[i + 1] = SaveField.Read(tag, action);
        }

        return ReadFields(reader, fields, null);
    }

    /// <summary>
    /// 写入集合数量及各元素带独立长度边界的 Item 块，字节布局与 FE3.x WriteList 一致。
    /// Writes the collection count and one length-delimited Item block per element with the same byte layout as FE3.x WriteList.
    /// </summary>
    /// <typeparam name="T">集合元素类型。Collection element type.</typeparam>
    /// <param name="writer">目标写入器。Target writer.</param>
    /// <param name="items">待写入集合，不能为空。Items to write; must not be null.</param>
    /// <param name="writeItem">写入单个元素的回调。Callback that writes one element.</param>
    public static void WriteList<T>(this BinaryWriter writer, IReadOnlyCollection<T> items, Action<BinaryWriter, T> writeItem)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (writeItem == null) throw new ArgumentNullException(nameof(writeItem));

        writer.Write(items.Count);
        foreach (T item in items)
        {
            WriteBlock(writer, ListItemTag, item, writeItem);
        }
    }

    /// <summary>
    /// 按元素独立长度边界读取列表并返回成功读取的元素，单项失败会被隔离并继续读取下一项。
    /// Reads a list with an independent length boundary per element and returns successfully read items while isolating single-item failures.
    /// </summary>
    /// <typeparam name="T">回调创建的元素类型。Element type created by the callback.</typeparam>
    /// <param name="reader">位于集合数量之前的读取器。Reader positioned before the collection count.</param>
    /// <param name="readItem">完整读取一项并返回其值的回调。Callback that reads one item and returns its value.</param>
    /// <param name="maximumCount">允许的最大元素数量，默认 1000000。Maximum allowed element count; defaults to 1000000.</param>
    /// <returns>按存档顺序恢复的有效元素。Recovered items in save order.</returns>
    public static List<T> ReadList<T>(this BinaryReader reader, Func<BinaryReader, T> readItem, int maximumCount = DefaultMaximumListCount)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        if (readItem == null) throw new ArgumentNullException(nameof(readItem));

        var items = new List<T>();
        reader.ReadList(r => items.Add(readItem(r)), maximumCount);
        return items;
    }

    /// <summary>
    /// 按元素独立长度边界读取列表，单项失败会被隔离并继续读取下一项。
    /// Reads a list with an independent length boundary per element and isolates single-item failures.
    /// </summary>
    /// <param name="reader">位于集合数量之前的读取器。Reader positioned before the collection count.</param>
    /// <param name="readItem">处理独立元素流的回调。Callback that handles an isolated element stream.</param>
    /// <param name="maximumCount">允许的最大元素数量，默认 1000000。Maximum allowed element count; defaults to 1000000.</param>
    public static void ReadList(this BinaryReader reader, Action<BinaryReader> readItem, int maximumCount = DefaultMaximumListCount)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        if (readItem == null) throw new ArgumentNullException(nameof(readItem));
        if (maximumCount < 0) throw new ArgumentOutOfRangeException(nameof(maximumCount), "最大元素数量不能为负数。");

        int count = reader.ReadInt32();
        if (count < 0 || count > maximumCount)
        {
            throw new InvalidDataException($"集合元素数量越界：{count}，上限为 {maximumCount}。");
        }

        for (int i = 0; i < count; i++)
        {
            string tag = reader.ReadString();
            int length = ReadLength(reader, tag);
            if (!string.Equals(tag, ListItemTag, StringComparison.Ordinal))
            {
                SkipPayload(reader, tag, length);
                continue;
            }

            byte[] payload = ReadExact(reader, tag, length);
            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var blockReader = new BinaryReader(stream, Encoding.UTF8, true);
                readItem(blockReader);
            }
            catch (Exception ex) when (SaveImportRejectedException.Find(ex) == null)
            {
                ReportBlockError(tag, ex, null);
            }
        }
    }

    internal static byte[] ReadPayload(BinaryReader reader) => ReadExact(reader, null, ReadLength(reader, null));

    private static void ValidateBlockCount(int count)
    {
        if (count < 0 || count > MaximumSaveBlockCount)
            throw new InvalidDataException($"存档块数量无效：{count}。");
    }

    private static void ValidateWriteBlock(string? tag, Action<BinaryWriter>? write, string parameterName)
    {
        if (string.IsNullOrEmpty(tag))
        {
            throw new ArgumentException("存档块标签不能为空。", parameterName);
        }

        if (write == null)
        {
            throw new ArgumentException($"存档块 [{tag}] 缺少写入回调。", parameterName);
        }
    }

    private static void WriteBlock(BinaryWriter writer, string tag, Action<BinaryWriter> writeAction)
    {
        WriteBlock(writer, tag, writeAction, static (target, action) => action(target));
    }

    private static void WriteBlock<TState>(BinaryWriter writer, string tag, TState state, Action<BinaryWriter, TState> writeAction)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        if (string.IsNullOrEmpty(tag)) throw new ArgumentException("存档块标签不能为空。", nameof(tag));
        if (writeAction == null) throw new ArgumentNullException(nameof(writeAction));

        if (writer.BaseStream is { CanSeek: true, CanWrite: true } stream)
        {
            writer.Write(tag);
            long lengthPosition = stream.Position;
            writer.Write(0);
            long payloadStart = stream.Position;
            writeAction(writer, state);
            long payloadEnd = stream.Position;
            long length = payloadEnd - payloadStart;
            if (length < 0 || length > int.MaxValue)
            {
                throw new InvalidDataException($"存档块 [{tag}] 写入长度越界：{length}。");
            }

            stream.Position = lengthPosition;
            writer.Write((int)length);
            stream.Position = payloadEnd;
            return;
        }

        using var buffer = new MemoryStream();
        using (var blockWriter = new BinaryWriter(buffer, Encoding.UTF8, true))
        {
            writeAction(blockWriter, state);
        }

        int payloadLength = checked((int)buffer.Length);
        writer.Write(tag);
        writer.Write(payloadLength);
        writer.Write(buffer.GetBuffer(), 0, payloadLength);
    }

    private readonly struct BlockHeader
    {
        internal readonly string Tag;
        internal readonly int Length;

        internal BlockHeader(string tag, int length)
        {
            Tag = tag;
            Length = length;
        }
    }

    private static SaveRecoveryStatus ReadFields(BinaryReader reader, SaveField[] fields, Action<string, Exception>? onBlockError)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        if (fields == null) throw new ArgumentNullException(nameof(fields));

        var names = new Dictionary<string, (int Index, int Rank)>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Length; i++)
        {
            SaveField field = fields[i];
            if (field.Import == null) throw new ArgumentException("存档字段读取器不能为空。", nameof(fields));
            if (string.IsNullOrEmpty(field.Name)) throw new ArgumentException("存档字段名称不能为空。", nameof(fields));

            string[]? aliases = field.Aliases;
            int aliasCount = aliases?.Length ?? 0;
            for (int rank = 0; rank <= aliasCount; rank++)
            {
                string? name = rank == 0 ? field.Name : aliases![rank - 1];
                if (string.IsNullOrEmpty(name))
                {
                    throw new ArgumentException($"存档字段 [{field.Name}] 的名称或别名不能为空。", nameof(fields));
                }

                if (names.TryGetValue(name!, out (int Index, int Rank) previous))
                {
                    if (previous.Index != i)
                    {
                        throw new ArgumentException($"存档字段名称或别名重复：{name}。", nameof(fields));
                    }

                    continue;
                }

                names.Add(name!, (i, rank));
            }
        }

        byte[]?[] payloads = new byte[]?[fields.Length];
        int[] ranks = new int[fields.Length];
        for (int i = 0; i < ranks.Length; i++)
        {
            ranks[i] = int.MaxValue;
        }

        bool listComplete = true;
        try
        {
            int count = reader.ReadInt32();
            ValidateBlockCount(count);

            for (int i = 0; i < count; i++)
            {
                string tag = reader.ReadString();
                int length = ReadLength(reader, tag);
                if (!names.TryGetValue(tag, out (int Index, int Rank) match))
                {
                    SkipPayload(reader, tag, length);
                    continue;
                }

                if (match.Rank >= ranks[match.Index])
                {
                    SkipPayload(reader, tag, length);
                    continue;
                }

                payloads[match.Index] = ReadExact(reader, tag, length);
                ranks[match.Index] = match.Rank;
            }
        }
        catch (Exception ex) when (IsRecoverableBlockException(ex) && SaveImportRejectedException.Find(ex) == null)
        {
            listComplete = false;
            DspCore.Logger?.LogWarning($"当前存档块列表未能完整读取，保留已恢复的数据：{ex.Message}");
        }

        int applied = 0;
        int failed = 0;
        for (int i = 0; i < fields.Length; i++)
        {
            byte[]? payload = payloads[i];
            if (payload == null)
            {
                continue;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var blockReader = new BinaryReader(stream, Encoding.UTF8, true);
                fields[i].Import(blockReader);
                applied++;
            }
            catch (Exception ex) when (SaveImportRejectedException.Find(ex) == null)
            {
                failed++;
                ReportBlockError(fields[i].Name, ex, onBlockError);
            }
        }

        if (!listComplete)
        {
            return applied > 0 ? SaveRecoveryStatus.Partial : SaveRecoveryStatus.Failed;
        }

        if (failed == 0)
        {
            return SaveRecoveryStatus.Complete;
        }

        return applied > 0 ? SaveRecoveryStatus.Partial : SaveRecoveryStatus.Failed;
    }

    private static void ReportBlockError(string tag, Exception exception, Action<string, Exception>? onBlockError)
    {
        try
        {
            onBlockError?.Invoke(tag, exception);
        }
        catch (Exception callbackException) when (SaveImportRejectedException.Find(callbackException) == null)
        {
            DspCore.Logger?.LogError($"存档块 [{tag}] 错误回调失败：{callbackException.Message}");
        }

        if (IsRecoverableBlockException(exception))
        {
            DspCore.Logger?.LogWarning($"存档块 [{tag}] 未能完整恢复，已跳过剩余内容并继续读取其他块：{exception.Message}");
        }
        else
        {
            DspCore.Logger?.LogError($"存档块 [{tag}] 处理失败：{exception.Message}");
        }
    }

    private static bool IsRecoverableBlockException(Exception exception)
    {
        return exception is IOException or InvalidDataException or FormatException or DecoderFallbackException or NotSupportedException;
    }

    private static int ReadLength(BinaryReader reader, string? tag)
    {
        int length = reader.ReadInt32();
        if (length < 0)
        {
            throw new InvalidDataException(tag == null
                ? $"Invalid save block length {length}."
                : $"存档块 [{tag}] 的长度不能为负数：{length}。");
        }

        Stream stream = reader.BaseStream;
        if (stream.CanSeek && length > stream.Length - stream.Position)
        {
            long remaining = stream.Length - stream.Position;
            throw new InvalidDataException(tag == null
                ? $"Invalid save block length {length}."
                : $"存档块 [{tag}] 声明长度 {length} 超过剩余数据 {remaining}。");
        }

        return length;
    }

    private static byte[] ReadExact(BinaryReader reader, string? tag, int length)
    {
        if (length == 0)
        {
            return Array.Empty<byte>();
        }

        byte[] data = reader.ReadBytes(length);
        if (data.Length != length)
        {
            throw new EndOfStreamException(tag == null
                ? $"Truncated save block: expected {length} bytes, got {data.Length}."
                : $"存档块 [{tag}] 需要 {length} 字节，实际只读取到 {data.Length} 字节。");
        }

        return data;
    }

    private static void SkipPayload(BinaryReader reader, string? tag, int length)
    {
        int remaining = length;
        if (remaining == 0)
        {
            return;
        }

        if (reader.BaseStream.CanSeek)
        {
            reader.BaseStream.Seek(remaining, SeekOrigin.Current);
            return;
        }

        byte[] scratch = new byte[Math.Min(remaining, MaximumSkipChunk)];
        while (remaining > 0)
        {
            int read = reader.BaseStream.Read(scratch, 0, Math.Min(scratch.Length, remaining));
            if (read <= 0)
            {
                throw new EndOfStreamException(tag == null
                    ? "Truncated save block."
                    : $"存档块 [{tag}] 跳过时数据不足。");
            }

            remaining -= read;
        }
    }
}
