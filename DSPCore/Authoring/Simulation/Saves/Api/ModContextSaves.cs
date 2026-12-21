using System;
using System.IO;

namespace DSPCore;

/// <summary>使用绑定模组的身份管理存档。Manages saves for the bound mod.</summary>
public static class ModContextSaves
{
    private static string Owner(ModContext mod) => mod?.Guid ?? throw new ArgumentNullException(nameof(mod));

    /// <summary>创建并注册自动存档状态。Creates and registers automatic save state.</summary>
    public static TState SaveAuto<TState>(this ModContext mod, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? intoOtherSave = null,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload, DspModSaveImport? legacyDspModSaveImport = null) where TState : class, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return mod.SaveAuto(new TState(), version, migrate, intoOtherSave, loadOrder, legacyDspModSaveImport);
    }

    /// <summary>注册已准备好的存档状态并返回原实例。Registers prepared save state and returns the same instance.</summary>
    public static TState SaveAuto<TState>(this ModContext mod, TState state, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? intoOtherSave = null,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload, DspModSaveImport? legacyDspModSaveImport = null) where TState : class
    {
        var owner = Owner(mod);
        DspCore.Saves.Register(owner, new AutoSaveHandler<TState>(owner, state, version, migrate, intoOtherSave), loadOrder, legacyDspModSaveImport);
        return state;
    }

    /// <summary>创建并注册跨存档自动状态。Creates and registers automatic global state.</summary>
    public static TState GlobalSaveAuto<TState>(this ModContext mod, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? initialize = null) where TState : class, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return mod.GlobalSaveAuto(new TState(), version, migrate, initialize);
    }

    /// <summary>注册已准备好的跨存档状态并返回原实例。Registers prepared global state and returns the same instance.</summary>
    public static TState GlobalSaveAuto<TState>(this ModContext mod, TState state, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? initialize = null) where TState : class
    {
        var owner = Owner(mod);
        DspCore.GlobalSaves.Register(owner, new AutoSaveHandler<TState>(owner, state, version, migrate, initialize, remapProtoIds: false));
        return state;
    }

    /// <summary>注册存档回调，可选用旧版侧车兜底导入。Registers save callbacks with optional legacy sidecar import.</summary>
    public static void Save(this ModContext mod, Action<BinaryWriter> export, Action<BinaryReader> import,
        Action? intoOtherSave = null, CoreLoadOrder loadOrder = CoreLoadOrder.Postload, DspModSaveImport? legacyDspModSaveImport = null) =>
        DspCore.Saves.Register(Owner(mod), new DelegateSaveHandler(export, import, intoOtherSave), loadOrder, legacyDspModSaveImport);

    /// <summary>注册存档处理器，可选用旧版侧车兜底导入。Registers a save handler with optional legacy sidecar import.</summary>
    public static void Save(this ModContext mod, ICoreSaveHandler handler, CoreLoadOrder loadOrder = CoreLoadOrder.Postload,
        DspModSaveImport? legacyDspModSaveImport = null) => DspCore.Saves.Register(Owner(mod), handler, loadOrder, legacyDspModSaveImport);

    /// <summary>注销本模组的存档处理器，已移除时返回 true。Removes this mod's per-save handler and returns true on removal.</summary>
    public static bool RemoveSave(this ModContext mod) => DspCore.Saves.Remove(Owner(mod));

    /// <summary>注册跨存档读写和初始化回调。Registers global export, import and initialization callbacks.</summary>
    public static void GlobalSave(this ModContext mod, Action<BinaryWriter> export, Action<BinaryReader> import, Action? initialize = null) =>
        DspCore.GlobalSaves.Register(Owner(mod), new DelegateSaveHandler(export, import, initialize));

    /// <summary>注册跨存档处理器。Registers a global save handler.</summary>
    public static void GlobalSave(this ModContext mod, ICoreSaveHandler handler) => DspCore.GlobalSaves.Register(Owner(mod), handler);

    /// <summary>登记本模组的存档编号转换回调。Registers this mod's saved ID remapping callback.</summary>
    public static void OnProtoIdsRemapped(this ModContext mod, Action<ProtoIdRemapTable> callback) =>
        DspCore.Saves.RegisterRemap(Owner(mod), callback);

    /// <summary>为本次读档激活本模组的旧编号规则。Activates this mod's legacy ID rules for the current load.</summary>
    public static void ActivateLegacyProtoIds(this ModContext mod, string migration) =>
        ProtoIdRemapPlanner.Activate(Owner(mod), migration);

    private sealed class DelegateSaveHandler : ICoreSaveHandler
    {
        private readonly Action<BinaryWriter> export;
        private readonly Action<BinaryReader> import;
        private readonly Action? intoOtherSave;

        public DelegateSaveHandler(Action<BinaryWriter> export, Action<BinaryReader> import, Action? intoOtherSave)
        {
            this.export = export ?? throw new ArgumentNullException(nameof(export));
            this.import = import ?? throw new ArgumentNullException(nameof(import));
            this.intoOtherSave = intoOtherSave;
        }

        public void Export(BinaryWriter writer)
        {
            export(writer);
        }

        public void Import(BinaryReader reader)
        {
            import(reader);
        }

        public void IntoOtherSave()
        {
            intoOtherSave?.Invoke();
        }
    }
}
