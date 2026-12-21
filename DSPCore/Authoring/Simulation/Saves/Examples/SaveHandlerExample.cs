using System.Collections.Generic;
using System.IO;
using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - mod.SaveAuto 是简单状态对象的最短入口。
// - ICoreSaveHandler 是 DSPCore 的完整模组存档处理器接口。
// - 每个模组三种注册方式只选一种。
// - 简单存档可以直接使用 BinaryReader/BinaryWriter；可变字段建议结合 SaveBlockFormat。
//
// Usage:
// - 在你的插件 Awake 或功能注册阶段调用 Register。
// - Export/Import 内部应先写版本号，方便未来迁移。
// - IntoOtherSave 用于“加载了其他存档但没有本模组数据”的初始化。
public sealed class SaveHandlerExample : ICoreSaveHandler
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

    public static void RegisterHandler(ModContext mod) => mod.Save(new SaveHandlerExample());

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

    public void Export(BinaryWriter writer)
    {
        // 先写格式版本。后续增删字段时用它做迁移。
        // Write a format version first for future migrations.
        writer.Write(1);
    }

    public void Import(BinaryReader reader)
    {
        // 读取版本后根据版本分支处理旧字段。
        // Read the version and branch migration logic from it.
        int version = reader.ReadInt32();
    }

    public void IntoOtherSave()
    {
        // 在这里重置为默认状态，避免上一个存档的数据泄漏到新存档。
        // Reset to defaults here so previous-save state does not leak.
    }
}
