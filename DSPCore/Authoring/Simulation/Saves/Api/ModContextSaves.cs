using System;
using System.IO;

namespace DSPCore;

public sealed partial class ModContext
{
    private SaveContext? save;
    private GlobalSaveContext? globalSave;

    /// <summary>管理本模组随游戏存档保存的数据。Manages this mod's data for each game save.</summary>
    public SaveContext Save => save ??= new SaveContext(Guid);

    /// <summary>管理本模组在各存档间共享的数据。Manages this mod's data shared across game saves.</summary>
    public GlobalSaveContext GlobalSave => globalSave ??= new GlobalSaveContext(Guid);
}

/// <summary>为绑定模组注册存档状态和编号转换回调。Registers per-save state and ID remapping callbacks for the bound mod.</summary>
public sealed class SaveContext
{
    private readonly string owner;

    internal SaveContext(string owner) => this.owner = owner;

    /// <summary>创建并注册自动存档状态。Creates and registers automatic save state.</summary>
    public TState RegisterAuto<TState>(Action<AutoSaveOptions<TState>>? configure = null) where TState : class, new() =>
        RegisterAuto(new TState(), configure);

    /// <summary>注册已准备好的存档状态并返回原实例。Registers prepared save state and returns the same instance.</summary>
    public TState RegisterAuto<TState>(TState state, Action<AutoSaveOptions<TState>>? configure = null) where TState : class
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        var options = new AutoSaveOptions<TState>();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, new AutoSaveHandler<TState>(owner, state, options.Version, options.Migrate, options.IntoOtherSave),
            options.LoadOrder, options.LegacyDspModSaveImport);
        return state;
    }

    /// <summary>注册读写回调，可在新游戏或缺块时重置状态。Registers save callbacks with an optional reset for new games and missing blocks.</summary>
    public void Register(Action<BinaryWriter> export, Action<BinaryReader> import, Action? reset = null) =>
        DspCore.Saves.Register(owner, new DelegateSaveHandler(export, import, reset));

    /// <summary>注册读写回调并配置导入阶段、重置或旧存档导入。Registers save callbacks with import timing, reset or legacy import options.</summary>
    public void Register(Action<BinaryWriter> export, Action<BinaryReader> import, Action<SaveOptions> configure)
    {
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        var options = new SaveOptions();
        configure(options);
        DspCore.Saves.Register(owner, new DelegateSaveHandler(export, import, options.IntoOtherSave), options.LoadOrder, options.LegacyDspModSaveImport);
    }

    internal void Register(ICoreSaveHandler handler, Action<SaveOptions>? configure = null)
    {
        var options = new SaveOptions();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, handler, options.LoadOrder, options.LegacyDspModSaveImport);
    }

    /// <summary>注销本模组的存档处理器，已移除时返回 true。Removes this mod's per-save handler and returns true on removal.</summary>
    public bool Remove() => DspCore.Saves.Remove(owner);

    /// <summary>订阅读档编号转换通知，释放句柄只移除本次订阅。Subscribes to load-time ID remapping and returns a handle that removes only this subscription.</summary>
    public IDisposable OnProtoIdsRemapped(Action<ProtoIdRemapTable> callback) => DspCore.Saves.RegisterRemap(owner, callback);

    /// <summary>为本次读档激活本模组的旧编号规则。Activates this mod's legacy ID rules for the current load.</summary>
    public void ActivateLegacyProtoIds(string migration) => ProtoIdRemapPlanner.Activate(owner, migration);
}

/// <summary>为绑定模组注册跨存档共享状态。Registers state shared across saves for the bound mod.</summary>
public sealed class GlobalSaveContext
{
    private readonly string owner;

    internal GlobalSaveContext(string owner) => this.owner = owner;

    /// <summary>创建并注册跨存档自动状态。Creates and registers automatic global state.</summary>
    public TState RegisterAuto<TState>(Action<GlobalAutoSaveOptions<TState>>? configure = null) where TState : class, new() =>
        RegisterAuto(new TState(), configure);

    /// <summary>注册已准备好的跨存档状态并返回原实例。Registers prepared global state and returns the same instance.</summary>
    public TState RegisterAuto<TState>(TState state, Action<GlobalAutoSaveOptions<TState>>? configure = null) where TState : class
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        var options = new GlobalAutoSaveOptions<TState>();
        configure?.Invoke(options);
        Register(new AutoSaveHandler<TState>(owner, state, options.Version, options.Migrate, options.Initialize, remapProtoIds: false));
        return state;
    }

    /// <summary>注册跨存档读写和初始化回调。Registers global export, import and initialization callbacks.</summary>
    public void Register(Action<BinaryWriter> export, Action<BinaryReader> import, Action? initialize = null) =>
        Register(new DelegateSaveHandler(export, import, initialize));

    internal void Register(ICoreSaveHandler handler) => DspCore.GlobalSaves.Register(owner, handler);
}

internal sealed class DelegateSaveHandler : ICoreSaveHandler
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

/// <summary>配置存档回调的读取和重置。Configures import and reset for save callbacks.</summary>
public sealed class SaveOptions
{
    internal SaveOptions() { }
    /// <summary>默认在原版读档后导入。Imports after vanilla loading by default.</summary>
    public CoreLoadOrder LoadOrder { get; set; } = CoreLoadOrder.Postload;
    /// <summary>缺块时可从旧侧车读取，默认关闭。Enables legacy sidecar fallback for missing blocks, disabled by default.</summary>
    public DspModSaveImport? LegacyDspModSaveImport { get; set; }
    /// <summary>没有对应数据时初始化状态。Initializes state when no data is available.</summary>
    public Action? IntoOtherSave { get; set; }
}

/// <summary>配置自动存档的版本、迁移和重置。Configures automatic save versioning, migration and reset.</summary>
public sealed class AutoSaveOptions<TState> where TState : class
{
    internal AutoSaveOptions() { }
    /// <summary>默认在原版读档后导入。Imports after vanilla loading by default.</summary>
    public CoreLoadOrder LoadOrder { get; set; } = CoreLoadOrder.Postload;
    /// <summary>缺块时可从旧侧车读取，默认关闭。Enables legacy sidecar fallback for missing blocks, disabled by default.</summary>
    public DspModSaveImport? LegacyDspModSaveImport { get; set; }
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
