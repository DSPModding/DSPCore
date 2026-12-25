using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理作者声明的配置项、页面作用域与值快照。
/// Manages author-declared options, page scopes and value snapshots.
/// </summary>
internal sealed class OptionRegistry
{
    private readonly OptionRegistry? root;
    private readonly string ownerModGuid = string.Empty;
    private readonly Dictionary<string, OptionRegistry> scopes = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Owner, string Section, string Key), OptionDescriptor> descriptors = new();
    private readonly Dictionary<(string Owner, string Section, string Key), OptionDescriptor> buttons = new();
    private readonly Dictionary<(string Owner, string Page), OptionPageDescriptor> pages = new();
    private readonly Dictionary<(string Section, string Key), string> legacyOwners = new();
    private readonly Dictionary<(string Owner, string Section, string Key), string> fallbackValues = new();
    private readonly Dictionary<(string Owner, string Section, string Key), ValueSource> sources = new();
    private readonly object listenerSync = new();

    public OptionRegistry()
    {
    }

    private OptionRegistry(OptionRegistry root, string ownerModGuid)
    {
        this.root = root;
        this.ownerModGuid = ownerModGuid;
    }

    public string OwnerModGuid => root == null ? string.Empty : ownerModGuid;
    internal int LayoutRevision { get; private set; }

    private OptionRegistry Storage => root ?? this;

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
        storage.LayoutRevision++;
        var legacy = (stored.Section, stored.Key);
        if (owner.Length == 0 || !storage.legacyOwners.ContainsKey(legacy)) storage.legacyOwners[legacy] = owner;
        OptionRuntime.BindIfReady(stored);
    }

    public void RegisterPage(OptionPageDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.PageId))
        {
            throw new ArgumentException("Option page ID cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Title))
        {
            throw new ArgumentException("Option page title cannot be empty.", nameof(descriptor));
        }

        var storage = Storage;
        var owner = root != null ? ownerModGuid : NormalizeOwner(descriptor.OwnerModGuid);
        var stored = string.Equals(owner, descriptor.OwnerModGuid ?? string.Empty, StringComparison.Ordinal)
            ? descriptor
            : descriptor with { OwnerModGuid = owner };
        storage.pages[(owner, stored.PageId)] = stored;
        storage.LayoutRevision++;
    }

    public string GetString(string section, string key)
    {
        return GetStringForOwner(ResolveOwner(section, key), section, key);
    }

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

    // Handles without listeners read the shared value lazily and are not rooted by the registry.
    internal sealed class ValueSource(string value)
    {
        internal string Raw { get; private set; } = value;
        internal event Action<string>? Changed;

        internal void Publish(string next)
        {
            Raw = next;
            Changed?.Invoke(next);
        }
    }

    internal string LastValidValue(OptionDescriptor option)
    {
        var storage = Storage;
        var key = KeyOf(option.OwnerModGuid, option.Section, option.Key);
        lock (storage.listenerSync)
            return storage.sources.TryGetValue(key, out var source) && OptionRuntime.IsValidValue(option.Kind, source.Raw)
                ? source.Raw : option.DefaultValue;
    }

    internal ValueSource SourceFor(string owner, string section, string key)
    {
        var storage = Storage;
        var optionKey = KeyOf(owner, section, key);
        lock (storage.listenerSync)
        {
            if (!storage.sources.TryGetValue(optionKey, out var source))
                storage.sources[optionKey] = source = new ValueSource(GetStringForOwner(owner, section, key));
            return source;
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
        ValueSource? source;
        lock (storage.listenerSync) storage.sources.TryGetValue(optionKey, out source);
        source?.Publish(newValue);
        OptionRuntime.NotifyPresentationChanged(optionKey.Owner, optionKey.Section, optionKey.Key);
    }

    public bool GetBool(string section, string key, bool fallback = false)
    {
        return bool.TryParse(GetString(section, key), out var value) ? value : fallback;
    }

    public int GetInt(string section, string key, int fallback = 0)
    {
        return int.TryParse(GetString(section, key), out var value) ? value : fallback;
    }

    public float GetFloat(string section, string key, float fallback = 0f)
    {
        return Options.ParseFloat(GetString(section, key), fallback);
    }

    public double GetDouble(string section, string key, double fallback = 0d)
    {
        return Options.ParseDouble(GetString(section, key), fallback);
    }

    internal void RegisterButton(OptionPage page, string section, string key, string labelKey, Action onClick)
    {
        var owner = page.OwnerModGuid;
        Storage.LayoutRevision++;
        Storage.buttons[KeyOf(owner, section, key)] = new OptionDescriptor(section, key, string.Empty, string.Empty,
            page.PageId, DisplayName: labelKey)
        {
            OwnerModGuid = owner,
            ShowInSettings = true,
            CanReset = false,
            OnClick = onClick
        };
        OptionRuntime.NotifyPresentationChanged(owner, section, key);
    }

    // Only the page combines actions and values. Binding, Apply and snapshot import/export use GetAll().
    internal IEnumerable<OptionDescriptor> GetPageItems()
    {
        return GetAll().Concat(Storage.buttons.Values.Where(button => root == null || button.OwnerModGuid == ownerModGuid));
    }

    internal void InvokeButton(OptionDescriptor row)
    {
        if (row.OnClick == null || !Storage.buttons.TryGetValue(KeyOf(row.OwnerModGuid, row.Section, row.Key), out var button)) return;
        try
        {
            button.OnClick!();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(button.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"Option button {button.Section}/{button.Key} from {button.OwnerModGuid} failed: {ex}");
        }
    }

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

    public IReadOnlyList<OptionValueSnapshot> ExportValues()
    {
        return Options.ExportValues(this);
    }

    public string ExportText()
    {
        return Options.ExportText(this);
    }

    public OptionImportReport ImportValues(IEnumerable<OptionValueSnapshot> values)
    {
        return Options.ImportValues(this, values);
    }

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

        var updated = update(existing);
        if (updated == null)
        {
            return false;
        }

        storage.descriptors[optionKey] = updated with { OwnerModGuid = owner, Section = existing.Section, Key = existing.Key };
        storage.LayoutRevision++;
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
