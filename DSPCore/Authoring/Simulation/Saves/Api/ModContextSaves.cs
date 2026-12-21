using System;
using System.IO;

namespace DSPCore;

/// <summary>使用绑定模组的身份管理存档。Manages saves for the bound mod.</summary>
public static class ModContextSaves
{
    private static string Owner(ModContext mod) => mod?.Guid ?? throw new ArgumentNullException(nameof(mod));

    /// <summary>创建并注册自动存档状态。Creates and registers automatic save state.</summary>
    public static TState SaveAuto<TState>(this ModContext mod, Action<AutoSaveOptions<TState>>? configure = null) where TState : class, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return mod.SaveAuto(new TState(), configure);
    }

    /// <summary>注册已准备好的存档状态并返回原实例。Registers prepared save state and returns the same instance.</summary>
    public static TState SaveAuto<TState>(this ModContext mod, TState state, Action<AutoSaveOptions<TState>>? configure = null) where TState : class
    {
        var owner = Owner(mod);
        if (state == null) throw new ArgumentNullException(nameof(state));
        var options = new AutoSaveOptions<TState>();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, new AutoSaveHandler<TState>(owner, state, options.Version, options.Migrate, options.IntoOtherSave),
            options.LoadOrder, options.LegacyDspModSaveImport);
        return state;
    }

    /// <summary>创建并注册跨存档自动状态。Creates and registers automatic global state.</summary>
    public static TState GlobalSaveAuto<TState>(this ModContext mod, Action<GlobalAutoSaveOptions<TState>>? configure = null) where TState : class, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return mod.GlobalSaveAuto(new TState(), configure);
    }

    /// <summary>注册已准备好的跨存档状态并返回原实例。Registers prepared global state and returns the same instance.</summary>
    public static TState GlobalSaveAuto<TState>(this ModContext mod, TState state, Action<GlobalAutoSaveOptions<TState>>? configure = null) where TState : class
    {
        var owner = Owner(mod);
        if (state == null) throw new ArgumentNullException(nameof(state));
        var options = new GlobalAutoSaveOptions<TState>();
        configure?.Invoke(options);
        DspCore.GlobalSaves.Register(owner, new AutoSaveHandler<TState>(owner, state, options.Version, options.Migrate, options.Initialize, remapProtoIds: false));
        return state;
    }

    /// <summary>注册存档回调，可选用旧版侧车兜底导入。Registers save callbacks with optional legacy sidecar import.</summary>
    public static void Save(this ModContext mod, Action<BinaryWriter> export, Action<BinaryReader> import, Action<SaveCallbackOptions>? configure = null)
    {
        var owner = Owner(mod);
        var options = new SaveCallbackOptions();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, new DelegateSaveHandler(export, import, options.IntoOtherSave), options.LoadOrder, options.LegacyDspModSaveImport);
    }

    /// <summary>注册存档处理器，可选用旧版侧车兜底导入。Registers a save handler with optional legacy sidecar import.</summary>
    public static void Save(this ModContext mod, ICoreSaveHandler handler, Action<SaveOptions>? configure = null)
    {
        var owner = Owner(mod);
        var options = new SaveOptions();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, handler, options.LoadOrder, options.LegacyDspModSaveImport);
    }

    /// <summary>注销本模组的存档处理器，已移除时返回 true。Removes this mod's per-save handler and returns true on removal.</summary>
    public static bool RemoveSave(this ModContext mod) => DspCore.Saves.Remove(Owner(mod));

    /// <summary>注册跨存档读写和初始化回调。Registers global export, import and initialization callbacks.</summary>
    public static void GlobalSave(this ModContext mod, Action<BinaryWriter> export, Action<BinaryReader> import, Action? initialize = null) =>
        DspCore.GlobalSaves.Register(Owner(mod), new DelegateSaveHandler(export, import, initialize));

    /// <summary>注册跨存档处理器。Registers a global save handler.</summary>
    public static void GlobalSave(this ModContext mod, ICoreSaveHandler handler) => DspCore.GlobalSaves.Register(Owner(mod), handler);

    /// <summary>替换编号转换回调，释放句柄只移除本次注册。Replaces the remapping callback and returns a handle for this registration only.</summary>
    public static IDisposable OnProtoIdsRemapped(this ModContext mod, Action<ProtoIdRemapTable> callback) =>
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

/// <summary>设置单个游戏存档的读取方式。Configures per-save import behavior.</summary>
public class SaveOptions
{
    internal SaveOptions() { }
    /// <summary>默认在原版读档后导入。Imports after vanilla loading by default.</summary>
    public CoreLoadOrder LoadOrder { get; set; } = CoreLoadOrder.Postload;
    /// <summary>缺块时可从旧侧车读取，默认关闭。Enables legacy sidecar fallback for missing blocks, disabled by default.</summary>
    public DspModSaveImport? LegacyDspModSaveImport { get; set; }
}

/// <summary>配置委托存档的读取和重置。Configures import and reset for delegate saves.</summary>
public sealed class SaveCallbackOptions : SaveOptions
{
    internal SaveCallbackOptions() { }
    /// <summary>没有对应数据时初始化状态。Initializes state when no data is available.</summary>
    public Action? IntoOtherSave { get; set; }
}

/// <summary>配置自动存档的版本、迁移和重置。Configures automatic save versioning, migration and reset.</summary>
public sealed class AutoSaveOptions<TState> : SaveOptions where TState : class
{
    internal AutoSaveOptions() { }
    /// <summary>写出的非负版本号，默认为 1。Nonnegative version written to saves, defaulting to 1.</summary>
    public int Version { get; set; } = 1;
    /// <summary>完整读取后按存档版本迁移状态。Migrates state using the saved version after a complete read.</summary>
    public Action<int, TState>? Migrate { get; set; }
    /// <summary>缺块时在恢复默认值后运行。Runs after restoring defaults for a missing block.</summary>
    public Action<TState>? IntoOtherSave { get; set; }
}

/// <summary>配置跨存档状态的版本、迁移和初始化。Configures global state versioning, migration and initialization.</summary>
public sealed class GlobalAutoSaveOptions<TState> where TState : class
{
    internal GlobalAutoSaveOptions() { }
    /// <summary>写出的非负版本号，默认为 1。Nonnegative version written to global saves, defaulting to 1.</summary>
    public int Version { get; set; } = 1;
    /// <summary>完整读取后按存档版本迁移状态。Migrates state using the saved version after a complete read.</summary>
    public Action<int, TState>? Migrate { get; set; }
    /// <summary>没有全局数据时在恢复默认值后运行。Runs after restoring defaults when global data is missing.</summary>
    public Action<TState>? Initialize { get; set; }
}
