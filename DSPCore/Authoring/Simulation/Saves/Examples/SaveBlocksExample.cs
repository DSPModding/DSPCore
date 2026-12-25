using System.Collections.Generic;
using System.IO;
using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - SaveBlockFormat 用于“标签化分块保存”。
// - SaveField.Read 支持当前名称和历史别名，读取时当前名称优先、重复标签只应用一次。
// - WriteList / ReadList 为每个元素写入独立的 Item 块和长度边界。
// - 在模组启动时调用 Register。导入时先清理旧状态，缺块时也执行同一重置。
// - Call Register at startup. Reset previous state before import and when the block is missing.
public static class SaveBlocksExample
{
    private static bool enabled;
    private static int counter;
    private static readonly List<Entry> entries = new();

    public static void Register(ModContext mod) =>
        mod.Save.Register(reader =>
        {
            if (reader == null) Reset();
            else if (Import(reader) == SaveRecoveryStatus.Failed) throw new SaveImportRejectedException("Invalid blocks.");
        }, Export, options => options.LoadOrder = CoreLoadOrder.Preload);

    private static void Reset()
    {
        enabled = false;
        counter = 0;
        entries.Clear();
    }

    public static void Export(BinaryWriter writer)
    {
        // 每个具名块会写入 tag、Int32 长度和载荷字节。
        // Each named block carries a tag, an Int32 length and payload bytes.
        writer.WriteBlocks(
            ("Settings", blockWriter => blockWriter.Write(enabled)),
            ("Counter", blockWriter => blockWriter.Write(counter)),
            ("Entries", blockWriter => blockWriter.WriteList(entries, (itemWriter, entry) =>
            {
                itemWriter.WriteBlocks(
                    ("Id", fieldWriter => fieldWriter.Write(entry.Id)),
                    ("Name", fieldWriter => fieldWriter.Write(entry.Name)));
            })));
    }

    public static SaveRecoveryStatus Import(BinaryReader reader)
    {
        // 字段改名时保留旧名称作为别名：当前名称优先，别名按声明顺序优先。
        // Keep the old name as an alias after a rename: the current name wins and aliases follow declaration order.
        Reset();
        SaveRecoveryStatus status = reader.ReadBlocks(
            SaveField.Read("Settings", r => enabled = r.ReadBoolean()),
            SaveField.Read("Counter", r =>
            {
                // 负数表示不兼容的计数方式，不允许继续载入。
                // A negative value signals an incompatible counter format.
                int value = r.ReadInt32();
                if (value < 0) throw new SaveImportRejectedException("Unsupported counter format.");
                counter = value;
            }, "LegacyCounter"),
            SaveField.Read("Entries", r => entries.AddRange(r.ReadList(itemReader =>
            {
                int id = 0;
                string name = string.Empty;
                itemReader.ReadBlocks(
                    SaveField.Read("Id", f => id = f.ReadInt32()),
                    SaveField.Read("Name", f => name = f.ReadString()));
                return new Entry(id, name);
            }))));
        return status;
    }

    private sealed class Entry
    {
        public Entry(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public int Id { get; }

        public string Name { get; }
    }
}
