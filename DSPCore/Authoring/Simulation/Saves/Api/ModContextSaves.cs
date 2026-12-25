using System;
using System.IO;

namespace DSPCore;

public sealed partial class ModContext
{
    private SaveContext? save;
    private GlobalDataContext? globalData;

    /// <summary>管理本模组随游戏存档保存的数据。Manages this mod's data for each game save.</summary>
    public SaveContext Save => save ??= new SaveContext(Guid);

    /// <summary>管理本模组在各存档间共享的数据。Manages this mod's data shared across game saves.</summary>
    public GlobalDataContext GlobalData => globalData ??= new GlobalDataContext(Guid);
}

/// <summary>为绑定模组注册存档状态和编号转换回调。Registers per-save state and ID remapping callbacks for the bound mod.</summary>
public sealed class SaveContext
{
    private readonly string owner;

    internal SaveContext(string owner) => this.owner = owner;

    /// <summary>创建并注册自动存档状态。Creates and registers automatic save state.</summary>
    internal TState RegisterAuto<TState>(Action<AutoSaveOptions<TState>>? configure = null) where TState : class, new() =>
        RegisterAuto(new TState(), configure);

    /// <summary>注册已准备好的存档状态并返回原实例。Registers prepared save state and returns the same instance.</summary>
    internal TState RegisterAuto<TState>(TState state, Action<AutoSaveOptions<TState>>? configure = null) where TState : class
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        var options = new AutoSaveOptions<TState>();
        configure?.Invoke(options);
        DspCore.Saves.Register(owner, new AutoSaveHandler<TState>(owner, state, options.Version, options.Migrate, options.IntoOtherSave),
            options.LoadOrder, options.LegacyDspModSaveImport);
        return state;
    }

    /// <summary>登记本模组的加载和保存回调，新游戏和缺块时读取器为空。Registers load and save callbacks with a null reader for new games or absent data.</summary>
    public void Register(Action<BinaryReader?> load, Action<BinaryWriter> save, Action<SaveOptions>? configure = null) =>
        Register(new DelegateSaveHandler(load, save), configure);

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

/// <summary>按需读写本模组在各存档间共享的数据。Reads and writes this mod's cross-save data on demand.</summary>
public sealed class GlobalDataContext
{
    private readonly string owner;

    internal GlobalDataContext(string owner) => this.owner = owner;

    /// <summary>立即读取本模组数据，首次使用时传入空读取器。Reads this mod's data now, passing a null reader on first use.</summary>
    public void Load(Action<BinaryReader?> load) => GlobalSaveRuntime.Load(owner, load);

    /// <summary>立即原子保存本模组数据，读取失败后须先成功重读。Atomically saves this mod's data after any failed read has been retried successfully.</summary>
    public void Save(Action<BinaryWriter> save) => GlobalSaveRuntime.Save(owner, save);
}

internal sealed class DelegateSaveHandler : ICoreSaveHandler
{
    private readonly Action<BinaryReader?> load;
    private readonly Action<BinaryWriter> save;

    internal DelegateSaveHandler(Action<BinaryReader?> load, Action<BinaryWriter> save)
    {
        this.load = load ?? throw new ArgumentNullException(nameof(load));
        this.save = save ?? throw new ArgumentNullException(nameof(save));
    }

    public void Export(BinaryWriter writer) => save(writer);
    public void Import(BinaryReader reader) => load(reader);
    public void IntoOtherSave() => load(null);
}

/// <summary>配置存档读取阶段和旧存档来源。Configures load timing and legacy data sources.</summary>
public sealed class SaveOptions
{
    internal SaveOptions() { }
    /// <summary>默认在原版读档后导入。Imports after vanilla loading by default.</summary>
    public CoreLoadOrder LoadOrder { get; set; } = CoreLoadOrder.Postload;
    /// <summary>缺块时可从旧侧车读取，默认关闭。Enables legacy sidecar fallback for missing blocks, disabled by default.</summary>
    public DspModSaveImport? LegacyDspModSaveImport { get; set; }
}

/// <summary>配置自动存档的版本、迁移和重置。Configures automatic save versioning, migration and reset.</summary>
internal sealed class AutoSaveOptions<TState> where TState : class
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
