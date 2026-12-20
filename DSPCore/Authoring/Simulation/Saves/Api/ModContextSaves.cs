using System;
using System.IO;

namespace DSPCore;

/// <summary>使用绑定模组的身份管理存档。Manages saves for the bound mod.</summary>
public static class ModContextSaves
{
    private static string Owner(ModContext mod) => mod?.Guid ?? throw new ArgumentNullException(nameof(mod));

    /// <summary>注册已准备好的存档状态并返回原实例。Registers prepared save state and returns the same instance.</summary>
    public static TState SaveAuto<TState>(this ModContext mod, TState state, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? intoOtherSave = null,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload, DspModSaveImport? legacyDspModSaveImport = null) where TState : class =>
        Saves.Auto(Owner(mod), state, version, migrate, intoOtherSave, loadOrder, legacyDspModSaveImport);

    /// <summary>注册已准备好的跨存档状态并返回原实例。Registers prepared global state and returns the same instance.</summary>
    public static TState GlobalSaveAuto<TState>(this ModContext mod, TState state, int version = 1,
        Action<int, TState>? migrate = null, Action<TState>? initialize = null) where TState : class =>
        Saves.GlobalAuto(Owner(mod), state, version, migrate, initialize);

    /// <summary>注册跨存档读写和初始化回调。Registers global export, import and initialization callbacks.</summary>
    public static void GlobalSave(this ModContext mod, Action<BinaryWriter> export, Action<BinaryReader> import, Action? initialize = null) =>
        Saves.GlobalRegister(Owner(mod), export, import, initialize);

    /// <summary>登记本模组的存档编号转换回调。Registers this mod's saved ID remapping callback.</summary>
    public static void OnProtoIdsRemapped(this ModContext mod, Action<ProtoIdRemapTable> callback) =>
        Saves.OnProtoIdsRemapped(Owner(mod), callback);

    /// <summary>为本次读档激活本模组的旧编号规则。Activates this mod's legacy ID rules for the current load.</summary>
    public static void ActivateLegacyProtoIds(this ModContext mod, string migration) =>
        Saves.ActivateLegacyProtoIds(Owner(mod), migration);
}
