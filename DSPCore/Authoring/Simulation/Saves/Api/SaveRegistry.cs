using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理 DSPCore 模块化存档处理器。
/// Manages modular save handlers for DSPCore.
/// </summary>
internal sealed class SaveRegistry
{
    private readonly List<(string Owner, Action<ProtoIdRemapTable> Callback)> remappers = new();

    internal IDisposable RegisterRemap(string owner, Action<ProtoIdRemapTable> callback)
    {
        ProtoIdSnapshot.CheckName(owner);
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        // A distinct delegate keeps repeated subscriptions to the same method independently disposable.
        Action<ProtoIdRemapTable> registration = table => callback(table);
        lock (remappers) remappers.Add((owner, registration));
        return new SimulationSubscription(() =>
        {
            lock (remappers) remappers.Remove((owner, registration));
        });
    }

    internal void NotifyRemapped(ProtoIdRemapTable table)
    {
        (string Owner, Action<ProtoIdRemapTable> Callback)[] snapshot;
        lock (remappers) snapshot = remappers.ToArray();
        foreach (var (owner, callback) in snapshot)
        {
            try { callback(table); }
            catch (Exception ex) { DspCore.Errors.ReportException(owner, ex); }
        }
    }

    private readonly Dictionary<string, SaveRegistration> handlers = new(StringComparer.Ordinal);

    internal event Action<string>? RegistrationChanged;

    internal bool IsCurrent(SaveRegistration registration) =>
        handlers.TryGetValue(registration.ModGuid, out var current) && ReferenceEquals(current, registration);

    /// <summary>
    /// 注册一个存档处理器。
    /// Registers a save handler.
    /// </summary>
    /// <param name="modGuid">模组 GUID。Mod GUID.</param>
    /// <param name="handler">存档处理器。Save handler.</param>
    /// <param name="loadOrder">加载顺序。Load order.</param>
    /// <param name="legacyDspModSaveImport">旧 DSPModSave 兜底导入选项；为 null 时不做兜底。Legacy DSPModSave fallback import option; null disables the fallback.</param>
    public void Register(
        string modGuid,
        ICoreSaveHandler handler,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload,
        DspModSaveImport? legacyDspModSaveImport = null)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        if (loadOrder is not (CoreLoadOrder.Preload or CoreLoadOrder.Postload))
            throw new ArgumentOutOfRangeException(nameof(loadOrder));
        if (string.IsNullOrWhiteSpace(modGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(modGuid));
        }

        modGuid = modGuid.Trim();
        if (ReferenceEquals(this, DspCore.Saves) && System.Text.Encoding.UTF8.GetByteCount(modGuid) > SaveRuntime.MaxModGuidBytes)
        {
            throw new ArgumentException($"Save GUID exceeds {SaveRuntime.MaxModGuidBytes} UTF-8 bytes.", nameof(modGuid));
        }

        if (legacyDspModSaveImport != null)
        {
            if (legacyDspModSaveImport.MaxBlockBytes <= 0 || legacyDspModSaveImport.MaxBlockBytes > LegacyModSaveReader.MaxBlockBytesLimit)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(legacyDspModSaveImport),
                    legacyDspModSaveImport.MaxBlockBytes,
                    "Legacy save block limit must be between 1 byte and 64 MB.");
            }

            if (!string.IsNullOrWhiteSpace(legacyDspModSaveImport.FileKey) && legacyDspModSaveImport.FileKey!.Length > 256)
            {
                throw new ArgumentException("Legacy save key is too long.", nameof(legacyDspModSaveImport));
            }
        }

        bool global = ReferenceEquals(this, DspCore.GlobalSaves);
        if (global) GlobalSaveRuntime.CheckThread();
        var registration = new SaveRegistration(modGuid, handler, loadOrder, legacyDspModSaveImport);
        if (handlers.ContainsKey(modGuid))
        {
            string scope = global ? "GlobalSave" : "Save";
            DspCore.Diagnostics.Warn(modGuid, "Save.HandlerReplaced",
                $"A new {scope} registration replaced the previous handler for {modGuid}.", scope);
        }
        handlers[modGuid] = registration;
        RegistrationChanged?.Invoke(modGuid);
        if (global && IsCurrent(registration)) GlobalSaveRuntime.BindIfReady(registration);
    }

    /// <summary>
    /// 注销一个存档处理器。
    /// Removes a save handler registration.
    /// </summary>
    /// <param name="modGuid">模组 GUID。Mod GUID.</param>
    /// <returns>存在并移除时返回 true。Returns true when an existing registration was removed.</returns>
    public bool Remove(string modGuid)
    {
        if (ReferenceEquals(this, DspCore.GlobalSaves)) GlobalSaveRuntime.CheckThread();
        if (string.IsNullOrWhiteSpace(modGuid) || !handlers.Remove(modGuid.Trim())) return false;
        RegistrationChanged?.Invoke(modGuid.Trim());
        return true;
    }

    /// <summary>
    /// 获取所有存档处理器注册。
    /// Gets all save handler registrations.
    /// </summary>
    /// <returns>注册快照。Snapshot of registrations.</returns>
    public IReadOnlyCollection<SaveRegistration> GetAll()
    {
        if (ReferenceEquals(this, DspCore.GlobalSaves)) GlobalSaveRuntime.CheckThread();
        return new List<SaveRegistration>(handlers.Values);
    }
}
