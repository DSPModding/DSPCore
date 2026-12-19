using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理作者声明的配置项。
/// Manages author-declared options.
/// </summary>
public sealed class OptionRegistry
{
    private readonly OptionRegistry? root;
    private readonly string ownerModGuid = string.Empty;
    private readonly Dictionary<string, OptionRegistry> scopes = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Owner, string Section, string Key), OptionDescriptor> descriptors = new();
    private readonly Dictionary<(string Owner, string Page), OptionPageDescriptor> pages = new();
    private readonly Dictionary<(string Section, string Key), string> legacyOwners = new();
    private readonly Dictionary<string, OptionVersionDescriptor> versions = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Owner, string Section, string Key), string> fallbackValues = new();
    private readonly Dictionary<(string Owner, string Section, string Key), List<Action<string>>> changeListeners = new();
    private readonly object listenerSync = new();

    /// <summary>
    /// 创建旧版全局配置项注册表。
    /// Creates a legacy global option registry.
    /// </summary>
    public OptionRegistry()
    {
    }

    private OptionRegistry(OptionRegistry root, string ownerModGuid)
    {
        this.root = root;
        this.ownerModGuid = ownerModGuid;
    }

    /// <summary>
    /// 所属模组 GUID；全局注册表为空字符串。
    /// Owning mod GUID; empty for the global registry.
    /// </summary>
    public string OwnerModGuid => root == null ? string.Empty : ownerModGuid;

    private OptionRegistry Storage => root ?? this;

    /// <summary>
    /// 获取指定模组 GUID 的配置项作用域视图。
    /// Gets a mod-scoped option registry view for the specified mod GUID.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <returns>该模组的作用域注册表。Scoped registry for the mod.</returns>
    public OptionRegistry Scope(string ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(ownerModGuid));
        }

        var storage = Storage;
        var normalized = ownerModGuid.Trim();
        if (storage.scopes.TryGetValue(normalized, out var existing))
        {
            return existing;
        }

        var scope = new OptionRegistry(storage, normalized);
        storage.scopes[normalized] = scope;
        return scope;
    }

    /// <summary>
    /// 注册或替换一个配置项。
    /// Registers or replaces an option.
    /// </summary>
    /// <param name="descriptor">配置项描述。Option descriptor.</param>
    public void Register(OptionDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Section))
        {
            throw new ArgumentException("Option section cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Key))
        {
            throw new ArgumentException("Option key cannot be empty.", nameof(descriptor));
        }

        var storage = Storage;
        var owner = root != null ? ownerModGuid : NormalizeOwner(descriptor.OwnerModGuid);
        var stored = string.Equals(owner, descriptor.OwnerModGuid ?? string.Empty, StringComparison.Ordinal)
            ? descriptor
            : descriptor with { OwnerModGuid = owner };
        storage.descriptors[KeyOf(owner, stored.Section, stored.Key)] = stored;
        var legacy = (stored.Section, stored.Key);
        if (owner.Length == 0 || !storage.legacyOwners.ContainsKey(legacy)) storage.legacyOwners[legacy] = owner;
        OptionRuntime.BindIfReady(stored);
    }

    internal void UpdateSettingsPagePresentation(
        string? ownerModGuid,
        string section,
        string key,
        bool showInSettingsPage,
        string? displayName = null,
        int? order = null,
        bool? canReset = null)
    {
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        var optionKey = KeyOf(owner, section, key);
        if (!storage.descriptors.TryGetValue(optionKey, out var existing))
        {
            return;
        }

        storage.descriptors[optionKey] = existing with
        {
            ShowInSettingsPage = showInSettingsPage,
            DisplayName = displayName ?? existing.DisplayName,
            Order = order ?? existing.Order,
            CanReset = canReset ?? existing.CanReset
        };
    }

    /// <summary>
    /// 注册或替换一个设置页面描述。
    /// Registers or replaces an option page descriptor.
    /// </summary>
    /// <param name="descriptor">页面描述。Page descriptor.</param>
    public void RegisterPage(OptionPageDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        var storage = Storage;
        var owner = root != null ? ownerModGuid : NormalizeOwner(descriptor.OwnerModGuid);
        var stored = string.Equals(owner, descriptor.OwnerModGuid ?? string.Empty, StringComparison.Ordinal)
            ? descriptor
            : descriptor with { OwnerModGuid = owner };
        storage.pages[(owner, stored.PageId)] = stored;
    }

    /// <summary>
    /// 注册或替换一个设置版本描述。
    /// Registers or replaces an option version descriptor.
    /// </summary>
    /// <param name="descriptor">版本描述。Version descriptor.</param>
    public void RegisterVersion(OptionVersionDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        var storage = Storage;
        var owner = root != null ? ownerModGuid : NormalizeOwner(descriptor.OwnerModGuid);
        storage.versions[owner] = new OptionVersionDescriptor(owner, descriptor.Version);
    }

    /// <summary>
    /// 获取配置项字符串值。
    /// Gets an option string value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <returns>当前值，未绑定时返回空字符串。Current value, or empty string when unbound.</returns>
    public string GetString(string section, string key)
    {
        return GetStringForOwner(ResolveOwner(section, key), section, key);
    }

    /// <summary>
    /// 写入配置项字符串值。
    /// Writes an option string value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="value">写入值。Value to write.</param>
    /// <returns>配置项已注册且绑定可写时返回 true。True when the option is registered and bound for writes.</returns>
    public bool SetString(string section, string key, string value)
    {
        var owner = ResolveOwner(section, key);
        return OptionRuntime.SetString(owner, section, key, value);
    }

    internal string GetStringForOwner(string? ownerModGuid, string section, string key)
    {
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        if (OptionRuntime.TryGetString(owner, section, key, out var value))
        {
            return value;
        }

        var optionKey = KeyOf(owner, section, key);
        if (storage.fallbackValues.TryGetValue(optionKey, out var fallback))
        {
            return fallback;
        }

        if (!storage.descriptors.TryGetValue(optionKey, out var descriptor))
        {
            return string.Empty;
        }

        return descriptor.DefaultValue;
    }

    internal void SetFallbackValue(string section, string key, string value)
    {
        SetFallbackValue(string.Empty, section, key, value);
    }

    internal void SetFallbackValue(string? ownerModGuid, string section, string key, string value)
    {
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        storage.fallbackValues[KeyOf(owner, section, key)] = value;
        NotifyChanged(owner, section, key, value);
    }

    internal void SubscribeChanged(string section, string key, Action<string> listener)
    {
        SubscribeChanged(string.Empty, section, key, listener);
    }

    internal void SubscribeChanged(string? ownerModGuid, string section, string key, Action<string> listener)
    {
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        var optionKey = KeyOf(owner, section, key);
        lock (storage.listenerSync)
        {
            if (!storage.changeListeners.TryGetValue(optionKey, out var listeners))
            {
                listeners = new List<Action<string>>();
                storage.changeListeners[optionKey] = listeners;
            }

            listeners.Add(listener);
        }
    }

    internal void NotifyChanged(string section, string key, string newValue)
    {
        NotifyChangedCore(KeyOf(ResolveOwner(section, key), section, key), newValue);
    }

    internal void NotifyChanged(string? ownerModGuid, string section, string key, string newValue)
    {
        NotifyChangedCore(KeyOf(NormalizeOwner(ownerModGuid), section, key), newValue);
    }

    private void NotifyChangedCore((string Owner, string Section, string Key) optionKey, string newValue)
    {
        var storage = Storage;
        Action<string>[] snapshot;
        lock (storage.listenerSync)
        {
            if (!storage.changeListeners.TryGetValue(optionKey, out var listeners) || listeners.Count == 0)
            {
                return;
            }

            snapshot = listeners.ToArray();
        }

        for (var i = 0; i < snapshot.Length; i++)
        {
            snapshot[i](newValue);
        }
    }

    /// <summary>
    /// 获取布尔配置值。
    /// Gets a boolean option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前布尔值。Current boolean value.</returns>
    public bool GetBool(string section, string key, bool fallback = false)
    {
        return bool.TryParse(GetString(section, key), out var value) ? value : fallback;
    }

    /// <summary>
    /// 获取整数配置值。
    /// Gets an integer option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public int GetInt(string section, string key, int fallback = 0)
    {
        return int.TryParse(GetString(section, key), out var value) ? value : fallback;
    }

    /// <summary>
    /// 获取浮点配置值。
    /// Gets a floating-point option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public float GetFloat(string section, string key, float fallback = 0f)
    {
        var text = GetString(section, key);
        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        return float.TryParse(text, out var value) ? value : fallback;
    }

    /// <summary>
    /// 获取双精度浮点配置值。
    /// Gets a double-precision floating-point option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前双精度浮点值。Current double-precision value.</returns>
    public double GetDouble(string section, string key, double fallback = 0d)
    {
        var text = GetString(section, key);
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        return double.TryParse(text, out var value) ? value : fallback;
    }

    /// <summary>
    /// 获取所有配置项描述快照。
    /// Gets a snapshot of all option descriptors.
    /// </summary>
    /// <returns>配置项描述集合。Option descriptor collection.</returns>
    public IReadOnlyCollection<OptionDescriptor> GetAll()
    {
        var storage = Storage;
        if (root == null)
        {
            return storage.descriptors.Values.ToArray();
        }

        return storage.descriptors.Values
            .Where(descriptor => string.Equals(descriptor.OwnerModGuid, ownerModGuid, StringComparison.Ordinal))
            .ToArray();
    }

    /// <summary>
    /// 获取所有设置页面描述快照。
    /// Gets a snapshot of all option page descriptors.
    /// </summary>
    /// <returns>页面描述集合。Page descriptor collection.</returns>
    public IReadOnlyCollection<OptionPageDescriptor> GetPages()
    {
        var storage = Storage;
        if (root == null)
        {
            return storage.pages.Values.ToArray();
        }

        return storage.pages.Values
            .Where(page => string.Equals(page.OwnerModGuid, ownerModGuid, StringComparison.Ordinal))
            .ToArray();
    }

    /// <summary>
    /// 获取所有设置版本描述快照。
    /// Gets a snapshot of all option version descriptors.
    /// </summary>
    /// <returns>版本描述集合。Version descriptor collection.</returns>
    public IReadOnlyCollection<OptionVersionDescriptor> GetVersions()
    {
        var storage = Storage;
        if (root == null)
        {
            return storage.versions.Values.ToArray();
        }

        return storage.versions.Values
            .Where(version => string.Equals(version.OwnerModGuid, ownerModGuid, StringComparison.Ordinal))
            .ToArray();
    }

    /// <summary>
    /// 导出当前注册表配置项的值快照。
    /// Exports value snapshots for options in this registry.
    /// </summary>
    /// <returns>配置值快照集合。Option value snapshot list.</returns>
    public IReadOnlyList<OptionValueSnapshot> ExportValues()
    {
        return Options.ExportValues(this);
    }

    /// <summary>
    /// 导出当前注册表配置项的文本快照。
    /// Exports a text snapshot for options in this registry.
    /// </summary>
    /// <returns>可回读的配置文本。Option text that can be imported back.</returns>
    public string ExportText()
    {
        return Options.ExportText(this);
    }

    /// <summary>
    /// 导入配置值快照到当前注册表已注册的配置项。
    /// Imports option value snapshots into registered options in this registry.
    /// </summary>
    /// <param name="values">配置值快照。Option value snapshots.</param>
    /// <returns>导入结果。Import result.</returns>
    public OptionImportReport ImportValues(IEnumerable<OptionValueSnapshot> values)
    {
        return Options.ImportValues(this, values);
    }

    /// <summary>
    /// 导入配置文本到当前注册表已注册的配置项。
    /// Imports option text into registered options in this registry.
    /// </summary>
    /// <param name="text">配置文本。Option text.</param>
    /// <returns>导入结果。Import result.</returns>
    public OptionImportReport ImportText(string text)
    {
        return Options.ImportText(this, text);
    }

    internal bool TryGetDescriptor(string? ownerModGuid, string section, string key, out OptionDescriptor descriptor)
    {
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        return storage.descriptors.TryGetValue(KeyOf(owner, section, key), out descriptor!);
    }

    internal bool UpdateDescriptor(string? ownerModGuid, string section, string key, Func<OptionDescriptor, OptionDescriptor> update)
    {
        if (update == null) return false;
        var storage = Storage;
        var owner = root != null ? this.ownerModGuid : NormalizeOwner(ownerModGuid);
        var optionKey = KeyOf(owner, section, key);
        if (!storage.descriptors.TryGetValue(optionKey, out var existing))
        {
            return false;
        }

        storage.descriptors[optionKey] = update(existing);
        return true;
    }

    internal static string NormalizeOwner(string? ownerModGuid)
    {
        return string.IsNullOrWhiteSpace(ownerModGuid) ? string.Empty : ownerModGuid!.Trim();
    }

    internal string ResolveOwner(string section, string key) => root != null ? ownerModGuid :
        legacyOwners.TryGetValue((section, key), out var owner) ? owner : string.Empty;

    internal static (string Owner, string Section, string Key) KeyOf(string? ownerModGuid, string section, string key) =>
        (NormalizeOwner(ownerModGuid), section, key);
}
