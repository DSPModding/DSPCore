using System.Collections.Generic;
using System.IO;
using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 在启动时为每个模组选一种存档方式。跨存档数据单独注册。
// Pick one per-save registration at startup. Register global data separately.
// Register 使用自动存档，RegisterDelegates 读取旧侧车，RegisterHandler 复用实例方法。
// Register uses automatic saves, RegisterDelegates imports legacy data, and RegisterHandler reuses instance methods.
public sealed class SaveHandlerExample
{
    private static GlobalState? global;
    private static int counter;

    public static void Register(ModContext mod)
    {
        mod.SaveAuto<ExampleState>();
    }

    public static void RegisterGlobal(ModContext mod)
    {
        global = mod.GlobalSaveAuto<GlobalState>();
    }

    public static void RegisterDelegates(ModContext mod)
    {
        mod.Save(
            export: writer => writer.Write(counter),
            import: reader => counter = reader.ReadInt32(),
            configure: options =>
            {
                options.IntoOtherSave = () => counter = 0;
                options.LegacyDspModSaveImport = new DspModSaveImport(reader => counter = reader.ReadInt32());
            });
    }

    public static SaveHandlerExample RegisterHandler(ModContext mod)
    {
        var state = new SaveHandlerExample();
        mod.Save(state.Export, state.Import, options => options.IntoOtherSave = state.IntoOtherSave);
        return state;
    }

    public static bool UnregisterHandler(ModContext mod) => mod.RemoveSave();

    public static void RecordProfileEvent(ModContext mod)
    {
        if (global == null) throw new System.InvalidOperationException("Call RegisterGlobal first.");
        global.TotalRuns++;
        mod.SaveGlobal();
    }

    private sealed class ExampleState
    {
        [CoreSaveField("selected_item"), CoreSaveProtoId(ProtoKind.Item)]
        public int SelectedItemId { get; set; }

        [CoreSaveField("recipes"), CoreSaveProtoKey(ProtoKind.Item), CoreSaveProtoValue(ProtoKind.Recipe)]
        public Dictionary<int, int> RecipesByItem { get; set; } = new();

        // 数量保持原值，只转换物品编号。
        // Keep counts unchanged and remap only the item IDs.
        [CoreSaveField("counts"), CoreSaveProtoKey(ProtoKind.Item)]
        public Dictionary<int, int> CountsByItem { get; set; } = new();

        [CoreSaveField("counter")]
        public int Counter { get; set; }

        [CoreSaveField("enabled")]
        public bool Enabled = true;
    }

    private sealed class GlobalState
    {
        [CoreSaveField("total_runs")]
        public int TotalRuns { get; set; }
    }

    public int Counter { get; set; }

    public void Export(BinaryWriter writer)
    {
        // 先写格式版本。后续增删字段时用它做迁移。
        // Write a format version first for future migrations.
        writer.Write(2);
        writer.Write(Counter);
    }

    public void Import(BinaryReader reader)
    {
        // 读取版本后根据版本分支处理旧字段。
        // Read the version and branch migration logic from it.
        int version = reader.ReadInt32();
        Counter = version switch
        {
            1 => 0,
            2 => reader.ReadInt32(),
            _ => throw new InvalidDataException("Unsupported save version.")
        };
    }

    public void IntoOtherSave()
    {
        // 在这里重置为默认状态，避免上一个存档的数据泄漏到新存档。
        // Reset to defaults here so previous-save state does not leak.
        Counter = 0;
    }
}
