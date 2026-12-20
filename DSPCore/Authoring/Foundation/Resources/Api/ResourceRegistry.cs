using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace DSPCore;

/// <summary>
/// 管理资源、图标和本地化声明。
/// Manages resource, icon, and localization declarations.
/// </summary>
internal sealed class ResourceRegistry
{
    private readonly Dictionary<string, ResourceDescriptor> resources = new(StringComparer.Ordinal);
    private readonly List<LocalizationEntry> localizations = new();
    private readonly Dictionary<string, LocalizationEntry> localizationIndex = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<int, string>> localizationByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> localizationKeyOwners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> modDefaultLanguages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<int, int>> modLanguageCounts = new(StringComparer.Ordinal);
    private readonly List<LocalizationEntry> localizationOverrides = new();
    private readonly Dictionary<string, LocalizationEntry> localizationOverrideIndex = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<int, string>> localizationOverrideByKey = new(StringComparer.Ordinal);
    private readonly object syncRoot = new();
    private int localizationRevision;

    internal int LocalizationRevision => Volatile.Read(ref localizationRevision);

    internal void NotifyLocalizationChanged() => BumpLocalizationRevision();

    /// <summary>
    /// 注册一个资源根。
    /// Registers a resource root.
    /// </summary>
    /// <param name="descriptor">资源描述。Resource descriptor.</param>
    public void RegisterResource(ResourceDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Resource id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Resource root requires an owner mod GUID.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            if (resources.TryGetValue(descriptor.Id, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Resource root '{descriptor.Id}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            resources[descriptor.Id] = descriptor;
        }
    }

    /// <summary>
    /// 尝试按资源根 ID 获取资源描述。
    /// Tries to get a resource descriptor by root id.
    /// </summary>
    /// <param name="id">资源根 ID。Resource root id.</param>
    /// <param name="descriptor">资源描述。Resource descriptor.</param>
    /// <returns>找到资源根时返回 true。Returns true when the resource root exists.</returns>
    public bool TryGetResource(string id, out ResourceDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            descriptor = null!;
            return false;
        }

        lock (syncRoot)
        {
            return resources.TryGetValue(id, out descriptor!);
        }
    }

    /// <summary>
    /// 按资源根 ID 解析相对路径。
    /// Resolves a relative path by resource root id.
    /// </summary>
    /// <param name="resourceId">资源根 ID。Resource root id.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="path">解析后的路径。Resolved path.</param>
    /// <returns>找到资源根时返回 true。Returns true when the resource root exists.</returns>
    public bool TryResolvePath(string resourceId, string relativePath, out string path)
    {
        ResourceDescriptor? resource = null;
        if (!string.IsNullOrWhiteSpace(resourceId))
        {
            lock (syncRoot)
            {
                if (resources.TryGetValue(resourceId, out var found))
                {
                    resource = found;
                }
            }
        }

        if (resource == null)
        {
            path = ResourcePaths.Normalize(relativePath);
            return false;
        }

        path = resource.ResolvePath(relativePath);
        return true;
    }

    /// <summary>
    /// 按模组 GUID 和资源关键字解析相对路径。
    /// Resolves a relative path by owner mod GUID and resource keyword.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="keyword">资源关键字。Resource keyword.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="path">解析后的路径。Resolved path.</param>
    /// <returns>找到匹配资源根时返回 true。Returns true when a matching resource root exists.</returns>
    public bool TryResolvePath(string ownerModGuid, string keyword, string relativePath, out string path)
    {
        var resource = FindResource(ownerModGuid, keyword);
        if (resource == null)
        {
            path = ResourcePaths.Normalize(relativePath);
            return false;
        }

        path = resource.ResolvePath(relativePath);
        return true;
    }

    /// <summary>
    /// 解析路径；没有匹配资源根时返回规范化后的输入路径。
    /// Resolves a path and returns the normalized input when no resource root matches.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="keyword">资源关键字；为空时使用该模组第一个资源根。Resource keyword; first root for the owner is used when omitted.</param>
    /// <returns>解析后的路径。Resolved path.</returns>
    public string ResolvePath(string ownerModGuid, string relativePath, string? keyword = null)
    {
        var resource = FindResource(ownerModGuid, keyword);
        return resource?.ResolvePath(relativePath) ?? ResourcePaths.Normalize(relativePath);
    }

    /// <summary>
    /// 解析资源根的 AssetBundle 路径。
    /// Resolves the asset bundle path for a resource root.
    /// </summary>
    /// <param name="resourceId">资源根 ID。Resource root id.</param>
    /// <param name="bundlePath">解析后的 AssetBundle 路径。Resolved AssetBundle path.</param>
    /// <returns>资源根存在且声明了 bundleName 时返回 true。Returns true when the root exists and declares bundleName.</returns>
    public bool TryResolveBundlePath(string resourceId, out string bundlePath)
    {
        ResourceDescriptor? resource = null;
        if (!string.IsNullOrWhiteSpace(resourceId))
        {
            lock (syncRoot)
            {
                if (resources.TryGetValue(resourceId, out var found))
                {
                    resource = found;
                }
            }
        }

        if (resource == null || string.IsNullOrWhiteSpace(resource.BundleName))
        {
            bundlePath = string.Empty;
            return false;
        }

        bundlePath = resource.ResolvePath(resource.BundleName!);
        return true;
    }

    /// <summary>
    /// 尝试打开资源文件。
    /// Tries to open a resource file.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="stream">打开的只读文件流。Opened read-only file stream.</param>
    /// <param name="resolvedPath">实际检查的路径。Actual resolved path.</param>
    /// <param name="keyword">资源关键字；为空时先查规范化路径，再查该模组各资源根。Resource keyword; when omitted, normalized path is checked before owner roots.</param>
    /// <returns>文件存在并成功打开时返回 true。Returns true when the file exists and opens successfully.</returns>
    public bool TryOpenRead(string ownerModGuid, string relativePath, out Stream stream, out string resolvedPath, string? keyword = null)
    {
        foreach (var candidate in EnumerateCandidatePaths(ownerModGuid, relativePath, keyword))
        {
            if (!TryResolveExistingFile(candidate, out resolvedPath))
            {
                continue;
            }

            try
            {
                stream = File.Open(resolvedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                return true;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        resolvedPath = ResourcePaths.Normalize(relativePath);
        stream = Stream.Null;
        return false;
    }

    /// <summary>
    /// 尝试读取资源文件 bytes。
    /// Tries to read resource file bytes.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="data">读取到的 bytes。Read bytes.</param>
    /// <param name="resolvedPath">实际读取路径。Actual resolved path.</param>
    /// <param name="keyword">资源关键字；为空时先查规范化路径，再查该模组各资源根。Resource keyword; when omitted, normalized path is checked before owner roots.</param>
    /// <returns>文件存在并成功读取时返回 true。Returns true when the file exists and is read successfully.</returns>
    public bool TryReadBytes(string ownerModGuid, string relativePath, out byte[] data, out string resolvedPath, string? keyword = null)
    {
        if (TryOpenRead(ownerModGuid, relativePath, out var stream, out resolvedPath, keyword))
        {
            using (stream)
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                data = buffer.ToArray();
                return true;
            }
        }

        data = Array.Empty<byte>();
        return false;
    }

    /// <summary>
    /// 尝试按资源根解析一个已经存在的文件路径。
    /// Tries to resolve an existing file path through resource roots.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <param name="resolvedPath">存在的文件路径。Existing file path.</param>
    /// <param name="keyword">资源关键字；为空时先查规范化路径，再查该模组各资源根。Resource keyword; when omitted, normalized path is checked before owner roots.</param>
    /// <returns>找到存在的文件时返回 true。Returns true when an existing file is found.</returns>
    public bool TryResolveExistingFile(string ownerModGuid, string relativePath, out string resolvedPath, string? keyword = null)
    {
        foreach (var candidate in EnumerateCandidatePaths(ownerModGuid, relativePath, keyword))
        {
            if (TryResolveExistingFile(candidate, out resolvedPath))
            {
                return true;
            }
        }

        resolvedPath = ResourcePaths.Normalize(relativePath);
        return false;
    }

    /// <summary>
    /// 注册一个本地化文本。
    /// Registers a localized text entry.
    /// </summary>
    /// <param name="entry">本地化文本条目。Localization entry.</param>
    public void RegisterLocalization(LocalizationEntry entry)
    {
        if (entry == null)
        {
            throw new ArgumentNullException(nameof(entry));
        }

        ValidateLocalizationEntry(entry);
        if (string.IsNullOrWhiteSpace(entry.Value))
        {
            return;
        }

        var lcid = LocalizationLanguages.ResolveId(entry.Language);
        var indexKey = GetLocalizationIndexKey(entry.Key, entry.Language);
        var owner = string.IsNullOrWhiteSpace(entry.OwnerModGuid) ? string.Empty : entry.OwnerModGuid.Trim();

        lock (syncRoot)
        {
            var existingEntry = localizationIndex.TryGetValue(indexKey, out var indexed) ? indexed : null;
            if (existingEntry != null)
            {
                ReplaceEntry(localizations, existingEntry, entry);
            }
            else
            {
                localizations.Add(entry);
            }

            localizationIndex[indexKey] = entry;

            if (lcid > 0)
            {
                if (!localizationByKey.TryGetValue(entry.Key, out var byLang))
                {
                    byLang = new Dictionary<int, string>();
                    localizationByKey[entry.Key] = byLang;
                }

                byLang[lcid] = entry.Value;

                if (owner.Length > 0)
                {
                    var previousOwner = existingEntry == null || string.IsNullOrWhiteSpace(existingEntry.OwnerModGuid)
                        ? string.Empty
                        : existingEntry.OwnerModGuid.Trim();
                    if (previousOwner.Length > 0 && !string.Equals(previousOwner, owner, StringComparison.Ordinal))
                    {
                        DecrementLanguageCount(previousOwner, lcid);
                    }

                    localizationKeyOwners[entry.Key] = owner;
                    if (!string.Equals(previousOwner, owner, StringComparison.Ordinal))
                    {
                        IncrementLanguageCount(owner, lcid);
                    }
                }
            }
            BumpLocalizationRevision();
        }
    }

    /// <summary>
    /// 为指定模组声明原生默认语言，供玩家翻译回退链的「模组原生语言」槽位使用。
    /// Declares a mod's native default language for the "mod" slot of the player's translation fallback order.
    /// </summary>
    public void RegisterModDefaultLanguage(string ownerModGuid, string language)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) return;
        var lcid = LocalizationLanguages.ResolveId(language);
        if (lcid <= 0) return;
        lock (syncRoot)
        {
            var guid = ownerModGuid.Trim();
            if (modDefaultLanguages.TryGetValue(guid, out var existing) && existing == lcid)
            {
                return;
            }

            modDefaultLanguages[guid] = lcid;
            BumpLocalizationRevision();
        }
    }

    internal int ResolveModDefaultLanguageId(string? ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) return 0;
        var guid = ownerModGuid!.Trim();
        lock (syncRoot)
        {
            if (modDefaultLanguages.TryGetValue(guid, out var explicitLcid) && explicitLcid > 0)
            {
                return explicitLcid;
            }

            if (modLanguageCounts.TryGetValue(guid, out var counts) && counts.Count > 0)
            {
                var bestLcid = 0;
                var bestCount = 0;
                var bestRank = int.MaxValue;
                foreach (var pair in counts)
                {
                    var rank = GetFallbackLanguageRank(pair.Key);
                    if (pair.Value > bestCount || (pair.Value == bestCount && rank < bestRank))
                    {
                        bestCount = pair.Value;
                        bestLcid = pair.Key;
                        bestRank = rank;
                    }
                }

                return bestCount > 0 ? bestLcid : 0;
            }

            return 0;
        }
    }

    internal void RegisterLocalizationOverride(LocalizationEntry entry)
    {
        if (entry == null)
        {
            throw new ArgumentNullException(nameof(entry));
        }

        ValidateLocalizationEntry(entry);
        if (string.IsNullOrWhiteSpace(entry.Value))
        {
            return;
        }

        var lcid = LocalizationLanguages.ResolveId(entry.Language);
        var indexKey = GetLocalizationIndexKey(entry.Key, entry.Language);

        lock (syncRoot)
        {
            var existingOverride = localizationOverrideIndex.TryGetValue(indexKey, out var indexed) ? indexed : null;
            if (existingOverride != null)
            {
                ReplaceEntry(localizationOverrides, existingOverride, entry);
            }
            else
            {
                localizationOverrides.Add(entry);
            }

            localizationOverrideIndex[indexKey] = entry;

            if (lcid > 0)
            {
                if (!localizationOverrideByKey.TryGetValue(entry.Key, out var byLang))
                {
                    byLang = new Dictionary<int, string>();
                    localizationOverrideByKey[entry.Key] = byLang;
                }

                byLang[lcid] = entry.Value;
            }
            BumpLocalizationRevision();
        }
    }

    /// <summary>
    /// 立即查询已注册的本地化文本。
    /// Immediately queries a registered localization text.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="value">翻译文本。Translated text.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <returns>找到文本时返回 true。Returns true when a text is found.</returns>
    public bool TryTranslate(string key, out string value, string? language = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        if (TryTranslateCore(key, language, out value))
        {
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// 查询已注册的文本，指定语言缺失时优先使用显式备用文本，否则遵循语言回退顺序。
    /// Looks up registered text, preferring an explicit fallback on a requested-language miss and otherwise using the language fallback order.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <param name="fallback">可选 fallback。Optional fallback.</param>
    /// <returns>翻译文本、fallback 或 key。Translated text, fallback, or key.</returns>
    public string Translate(string key, string? language = null, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key)) return fallback ?? string.Empty;
        if (TryTranslate(key, out var value, language)) return value;
        if (fallback != null) return fallback;
        int lcid = LocalizationLanguages.ResolveId(language);
        return lcid > 0 && TryTranslateWithFallback(key, lcid, out value) ? value : key;
    }

    /// <summary>
    /// 获取所有资源根。
    /// Gets all resource roots.
    /// </summary>
    /// <returns>资源描述快照。Snapshot of resource descriptors.</returns>
    public IReadOnlyCollection<ResourceDescriptor> GetResources()
    {
        lock (syncRoot)
        {
            return resources.Values.ToArray();
        }
    }

    /// <summary>
    /// 获取所有本地化文本。
    /// Gets all localization entries.
    /// </summary>
    /// <returns>本地化文本快照。Snapshot of localization entries.</returns>
    public IReadOnlyList<LocalizationEntry> GetLocalizations()
    {
        lock (syncRoot)
        {
            return localizations.ToArray();
        }
    }

    internal IReadOnlyList<LocalizationEntry> GetLocalizationOverrides()
    {
        lock (syncRoot)
        {
            return localizationOverrides.ToArray();
        }
    }

    internal LocalizationEntry[] GetCombinedLocalizationEntries()
    {
        lock (syncRoot)
        {
            if (localizationOverrides.Count == 0)
            {
                return localizations.ToArray();
            }

            var combined = new LocalizationEntry[localizations.Count + localizationOverrides.Count];
            localizations.CopyTo(combined, 0);
            localizationOverrides.CopyTo(combined, localizations.Count);
            return combined;
        }
    }

    private bool TryTranslateCore(string key, string? language, out string value)
    {
        if (string.IsNullOrWhiteSpace(language)) return TryTranslateWithFallback(key, ResolveCurrentLanguageId(), out value);
        var index = GetLocalizationIndexKey(key, language!);
        lock (syncRoot)
        {
            if (localizationOverrideIndex.TryGetValue(index, out var entry) || localizationIndex.TryGetValue(index, out entry))
            {
                value = entry.Value;
                return true;
            }
        }
        value = string.Empty;
        return false;
    }

    internal bool TryTranslateWithFallback(string key, int targetLanguageId, out string value, IReadOnlyList<string>? fallbackOrder = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        IReadOnlyDictionary<int, string> merged;
        string owner;
        lock (syncRoot)
        {
            var hasRegular = localizationByKey.TryGetValue(key, out var regularMap);
            var hasOverride = localizationOverrideByKey.TryGetValue(key, out var overrideMap);
            if (!hasRegular && !hasOverride)
            {
                value = string.Empty;
                return false;
            }

            if (hasOverride && hasRegular)
            {
                var combined = new Dictionary<int, string>(regularMap!.Count + overrideMap!.Count);
                foreach (var pair in regularMap) combined[pair.Key] = pair.Value;
                foreach (var pair in overrideMap) combined[pair.Key] = pair.Value;
                merged = combined;
            }
            else
            {
                merged = new Dictionary<int, string>(hasOverride ? overrideMap! : regularMap!);
            }

            owner = localizationKeyOwners.TryGetValue(key, out var ownerGuid) ? ownerGuid : string.Empty;
        }

        var modDefaultLcid = ResolveModDefaultLanguageId(owner);
        if (LocalizationFallbackPolicy.TryResolve(key, targetLanguageId, merged, modDefaultLcid, fallbackOrder, out var resolved, out _))
        {
            value = resolved;
            return true;
        }

        value = string.Empty;
        return false;
    }

    internal static int ResolveCurrentLanguageId()
    {
        if (Localization.CurrentLanguage != null && Localization.CurrentLanguage.lcId > 0)
        {
            return Localization.CurrentLanguage.lcId;
        }

        return Localization.CurrentLanguageLCID > 0 ? Localization.CurrentLanguageLCID : 0;
    }

    private static string GetLocalizationIndexKey(string key, string language)
    {
        return key + "\u001f" + NormalizeLanguage(language);
    }

    private static string NormalizeLanguage(string language)
    {
        return LocalizationLanguages.Normalize(language);
    }

    private ResourceDescriptor? FindResource(string ownerModGuid, string? keyword)
    {
        lock (syncRoot)
        {
            return resources.Values.FirstOrDefault(item =>
                string.Equals(item.OwnerModGuid, ownerModGuid, StringComparison.Ordinal)
                && (string.IsNullOrWhiteSpace(keyword) || string.Equals(item.Keyword, keyword, StringComparison.Ordinal)));
        }
    }

    private IEnumerable<string> EnumerateCandidatePaths(string ownerModGuid, string relativePath, string? keyword)
    {
        var normalized = ResourcePaths.Normalize(relativePath);
        yield return normalized;

        ResourceDescriptor[] snapshot;
        lock (syncRoot)
        {
            snapshot = resources.Values.ToArray();
        }

        for (var i = 0; i < snapshot.Length; i++)
        {
            var resource = snapshot[i];
            if (!string.Equals(resource.OwnerModGuid, ownerModGuid, StringComparison.Ordinal)) continue;
            if (!string.IsNullOrWhiteSpace(keyword) && !string.Equals(resource.Keyword, keyword, StringComparison.Ordinal)) continue;
            var path = resource.ResolvePath(relativePath);
            if (!string.Equals(path, normalized, StringComparison.Ordinal))
            {
                yield return path;
            }
        }
    }

    private static void ReplaceEntry(List<LocalizationEntry> list, LocalizationEntry existing, LocalizationEntry entry)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (!ReferenceEquals(list[i], existing)) continue;
            list[i] = entry;
            return;
        }

        list.Add(entry);
    }

    private void IncrementLanguageCount(string owner, int lcid)
    {
        if (!modLanguageCounts.TryGetValue(owner, out var counts))
        {
            counts = new Dictionary<int, int>();
            modLanguageCounts[owner] = counts;
        }

        counts[lcid] = counts.TryGetValue(lcid, out var existing) ? existing + 1 : 1;
    }

    private void DecrementLanguageCount(string owner, int lcid)
    {
        if (!modLanguageCounts.TryGetValue(owner, out var counts)) return;
        if (!counts.TryGetValue(lcid, out var count)) return;
        if (count <= 1)
        {
            counts.Remove(lcid);
            if (counts.Count == 0)
            {
                modLanguageCounts.Remove(owner);
            }
        }
        else
        {
            counts[lcid] = count - 1;
        }
    }

    private void BumpLocalizationRevision() => Interlocked.Increment(ref localizationRevision);

    private static int GetFallbackLanguageRank(int lcid)
    {
        if (!LocalizationLanguages.TryGetCanonicalCode(lcid, out var code)) return int.MaxValue;
        var order = LocalizationFallbackPolicy.DefaultOrder;
        for (var i = 0; i < order.Length; i++)
        {
            if (string.Equals(order[i], code, StringComparison.OrdinalIgnoreCase)) return i;
        }

        return int.MaxValue;
    }

    private static void ValidateLocalizationEntry(LocalizationEntry entry)
    {
        if (entry.Key == null)
        {
            throw new ArgumentNullException(nameof(entry), "Localization key cannot be null.");
        }

        if (string.IsNullOrWhiteSpace(entry.Key))
        {
            throw new ArgumentException("Localization key cannot be empty.", nameof(entry));
        }
    }

    private static bool TryResolveExistingFile(string path, out string resolvedPath)
    {
        resolvedPath = ResourcePaths.Normalize(path);
        try
        {
            return File.Exists(resolvedPath);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
