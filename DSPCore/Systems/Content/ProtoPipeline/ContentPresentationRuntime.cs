using System;
using System.Collections.Generic;

namespace DSPCore;

// 存放自定义科技效果键与物品属性行的注册表，补丁只在有模组注册时安装。
// Stores custom tech effect keys and item property rows; patches install only after a mod registers.
internal static class ContentPresentationRuntime
{
    internal const int FirstCustomUnlockEffectKey = 100;
    internal const int FirstCustomItemDescField = 80;

    private sealed class UnlockEffectEntry
    {
        internal string Owner = string.Empty;
        internal Action<GameHistoryData, double, int>? Applied;
        internal Func<TechProto, double, string>? Text;
    }

    private sealed class ItemPropertyEntry
    {
        internal string Owner = string.Empty;
        internal Func<string>? Name;
        internal Func<string>? Value;
    }

    private sealed class ItemProtoReferenceComparer : IEqualityComparer<ItemProto>
    {
        internal static readonly ItemProtoReferenceComparer Instance = new();

        public bool Equals(ItemProto? x, ItemProto? y) => ReferenceEquals(x, y);

        public int GetHashCode(ItemProto obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }

    private static readonly Dictionary<int, UnlockEffectEntry> UnlockEffects = new();
    private static readonly Dictionary<long, ItemPropertyEntry> ItemIdProperties = new();
    private static readonly Dictionary<ItemProto, Dictionary<int, ItemPropertyEntry>> ItemObjectProperties = new(ItemProtoReferenceComparer.Instance);
    private static Action? install;

    internal static bool HasUnlockEffects => UnlockEffects.Count > 0;

    internal static bool HasItemProperties => ItemIdProperties.Count > 0 || ItemObjectProperties.Count > 0;

    internal static void OnFirstRegistration(Action installer)
    {
        if (UnlockEffects.Count == 0 && ItemIdProperties.Count == 0 && ItemObjectProperties.Count == 0) install = installer;
        else installer();
    }

    internal static bool RegisterUnlockEffect(int effectKey, string ownerModGuid, Action<GameHistoryData, double, int>? applied,
        Func<TechProto, double, string>? text)
    {
        if (effectKey < FirstCustomUnlockEffectKey) throw new ArgumentOutOfRangeException(nameof(effectKey));
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("A mod GUID is required.", nameof(ownerModGuid));
        if (applied == null && text == null) throw new ArgumentException("An effect callback or text provider is required.");
        install?.Invoke();
        install = null;

        if (!UnlockEffects.TryGetValue(effectKey, out var entry))
        {
            entry = new UnlockEffectEntry { Owner = ownerModGuid };
            UnlockEffects[effectKey] = entry;
        }
        else if (!string.Equals(entry.Owner, ownerModGuid, StringComparison.OrdinalIgnoreCase))
        {
            DspCore.Diagnostics.Warn(ownerModGuid, "tech.unlockEffect.conflict",
                $"Tech unlock effect key {effectKey} is already registered by {entry.Owner}.",
                $"tech.unlockEffect/{effectKey}");
            return false;
        }

        if (applied != null) entry.Applied = applied;
        if (text != null) entry.Text = text;
        return true;
    }

    internal static bool RegisterItemProperty(ItemProto item, int descField, string ownerModGuid, Func<string>? name, Func<string>? value)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        ValidateItemProperty(descField, ownerModGuid, name, value);
        install?.Invoke();
        install = null;

        ItemObjectProperties.TryGetValue(item, out var fields);
        if (fields != null && fields.TryGetValue(descField, out var existing) && HasOtherOwner(existing.Owner, ownerModGuid))
        {
            WarnItemPropertyConflict(item.ID, descField, existing.Owner, ownerModGuid);
            return false;
        }

        ItemPropertyEntry? idEntry = null;
        if (item.ID > 0 && ItemIdProperties.TryGetValue(ItemPropertyKey(item.ID, descField), out var matchedId))
        {
            if (HasOtherOwner(matchedId.Owner, ownerModGuid))
            {
                WarnItemPropertyConflict(item.ID, descField, matchedId.Owner, ownerModGuid);
                return false;
            }
            idEntry = matchedId;
        }

        if (fields == null)
        {
            fields = new Dictionary<int, ItemPropertyEntry>();
            ItemObjectProperties[item] = fields;
        }
        if (!fields.TryGetValue(descField, out var entry))
        {
            entry = new ItemPropertyEntry { Owner = ownerModGuid };
            fields[descField] = entry;
        }
        if (idEntry != null)
        {
            entry.Name ??= idEntry.Name;
            entry.Value ??= idEntry.Value;
        }
        if (name != null) entry.Name = name;
        if (value != null) entry.Value = value;
        return true;
    }

    internal static bool RegisterItemProperty(int itemId, int descField, string ownerModGuid, Func<string>? name, Func<string>? value)
    {
        if (itemId <= 0) throw new ArgumentOutOfRangeException(nameof(itemId));
        ValidateItemProperty(descField, ownerModGuid, name, value);
        install?.Invoke();
        install = null;

        long key = ItemPropertyKey(itemId, descField);
        ItemIdProperties.TryGetValue(key, out var existing);
        if (existing != null && HasOtherOwner(existing.Owner, ownerModGuid))
        {
            WarnItemPropertyConflict(itemId, descField, existing.Owner, ownerModGuid);
            return false;
        }

        List<ItemPropertyEntry>? matchingObjects = null;
        foreach (var pair in ItemObjectProperties)
        {
            if (pair.Key.ID != itemId || !pair.Value.TryGetValue(descField, out var objectEntry)) continue;
            if (HasOtherOwner(objectEntry.Owner, ownerModGuid))
            {
                WarnItemPropertyConflict(itemId, descField, objectEntry.Owner, ownerModGuid);
                return false;
            }
            (matchingObjects ??= new List<ItemPropertyEntry>()).Add(objectEntry);
        }

        if (existing == null)
        {
            existing = new ItemPropertyEntry { Owner = ownerModGuid };
            ItemIdProperties[key] = existing;
            if (matchingObjects != null)
            {
                existing.Name = matchingObjects[0].Name;
                existing.Value = matchingObjects[0].Value;
            }
        }
        if (name != null) existing.Name = name;
        if (value != null) existing.Value = value;
        if (matchingObjects != null)
        {
            foreach (var objectEntry in matchingObjects)
            {
                if (name != null) objectEntry.Name = name;
                if (value != null) objectEntry.Value = value;
            }
        }
        return true;
    }

    private static void ValidateItemProperty(int descField, string ownerModGuid, Func<string>? name, Func<string>? value)
    {
        if (descField < FirstCustomItemDescField) throw new ArgumentOutOfRangeException(nameof(descField));
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("A mod GUID is required.", nameof(ownerModGuid));
        if (name == null && value == null) throw new ArgumentException("A name or value provider is required.");
    }

    private static bool HasOtherOwner(string existingOwner, string ownerModGuid) =>
        !string.Equals(existingOwner, ownerModGuid, StringComparison.OrdinalIgnoreCase);

    private static void WarnItemPropertyConflict(int itemId, int descField, string existingOwner, string ownerModGuid)
    {
        DspCore.Diagnostics.Warn(ownerModGuid, "item.propertyDisplay.conflict",
            $"Item {itemId} property field {descField} is already registered by {existingOwner}.",
            $"item.propertyDisplay/{itemId}/{descField}");
    }

    internal static void ApplyUnlockEffect(GameHistoryData history, int func, double value, int level)
    {
        if (UnlockEffects.Count == 0 || !UnlockEffects.TryGetValue(func, out var entry) || entry.Applied == null) return;
        try
        {
            entry.Applied(history, value, level);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(entry.Owner, ex);
        }
    }

    // 原版文本保持在前，自定义效果行按 UnlockFunctions 顺序追加到末尾。
    // Vanilla text stays in front; custom effect lines append in UnlockFunctions order.
    internal static string AppendUnlockEffectText(TechProto tech, string vanilla)
    {
        if (UnlockEffects.Count == 0) return vanilla;
        var functions = tech.UnlockFunctions;
        if (functions == null || functions.Length == 0) return vanilla;
        var values = tech.UnlockValues;
        string? custom = null;
        for (int i = 0; i < functions.Length; i++)
        {
            if (!UnlockEffects.TryGetValue(functions[i], out var entry) || entry.Text == null) continue;
            double value = values != null && i < values.Length ? values[i] : 0.0;
            string line;
            try
            {
                line = entry.Text(tech, value) ?? string.Empty;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(entry.Owner, ex, new ErrorDiagnosticContext(ProtoId: tech.ID));
                continue;
            }
            if (line.Length == 0) continue;
            custom = custom == null ? line : custom + "\r\n" + line;
        }
        if (custom == null) return vanilla;
        return string.IsNullOrEmpty(vanilla) ? custom : vanilla + "\r\n" + custom;
    }

    internal static string ResolveItemPropertyName(ItemProto item, int index, string vanilla) =>
        ResolveProperty(item, index, vanilla, true);

    internal static string ResolveItemPropertyValue(ItemProto item, int index, string vanilla) =>
        ResolveProperty(item, index, vanilla, false);

    private static string ResolveProperty(ItemProto item, int index, string vanilla, bool name)
    {
        var fields = item.DescFields;
        if (fields == null || (uint)index >= (uint)fields.Length) return vanilla;
        int descField = fields[index];
        ItemPropertyEntry? entry = null;
        if (ItemObjectProperties.TryGetValue(item, out var objectFields) &&
            objectFields.TryGetValue(descField, out var objectEntry))
        {
            entry = objectEntry;
        }
        if (entry == null && item.ID > 0 &&
            ItemIdProperties.TryGetValue(ItemPropertyKey(item.ID, descField), out var idEntry))
        {
            entry = idEntry;
        }
        if (entry == null) return vanilla;
        try
        {
            return (name ? entry.Name : entry.Value)?.Invoke() ?? vanilla;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(entry.Owner, ex, new ErrorDiagnosticContext(ProtoId: item.ID));
            return vanilla;
        }
    }

    internal static void ResetForTests()
    {
        UnlockEffects.Clear();
        ItemIdProperties.Clear();
        ItemObjectProperties.Clear();
        install = null;
    }

    private static long ItemPropertyKey(int itemId, int descField) => ((long)itemId << 32) | (uint)descField;
}
