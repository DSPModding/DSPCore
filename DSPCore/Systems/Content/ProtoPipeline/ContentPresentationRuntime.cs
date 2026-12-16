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

    private static readonly Dictionary<int, UnlockEffectEntry> UnlockEffects = new();
    private static readonly Dictionary<long, ItemPropertyEntry> ItemProperties = new();
    private static Action? install;

    internal static bool HasUnlockEffects => UnlockEffects.Count > 0;

    internal static bool HasItemProperties => ItemProperties.Count > 0;

    internal static void OnFirstRegistration(Action installer)
    {
        if (UnlockEffects.Count == 0 && ItemProperties.Count == 0) install = installer;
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

    internal static bool RegisterItemProperty(int itemId, int descField, string ownerModGuid, Func<string>? name, Func<string>? value)
    {
        if (itemId <= 0) throw new ArgumentOutOfRangeException(nameof(itemId));
        if (descField < FirstCustomItemDescField) throw new ArgumentOutOfRangeException(nameof(descField));
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("A mod GUID is required.", nameof(ownerModGuid));
        if (name == null && value == null) throw new ArgumentException("A name or value provider is required.");
        install?.Invoke();
        install = null;

        long key = ItemPropertyKey(itemId, descField);
        if (!ItemProperties.TryGetValue(key, out var entry))
        {
            entry = new ItemPropertyEntry { Owner = ownerModGuid };
            ItemProperties[key] = entry;
        }
        else if (!string.Equals(entry.Owner, ownerModGuid, StringComparison.OrdinalIgnoreCase))
        {
            DspCore.Diagnostics.Warn(ownerModGuid, "item.propertyDisplay.conflict",
                $"Item {itemId} property field {descField} is already registered by {entry.Owner}.",
                $"item.propertyDisplay/{itemId}/{descField}");
            return false;
        }

        if (name != null) entry.Name = name;
        if (value != null) entry.Value = value;
        return true;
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
        if (fields == null || (uint)index >= (uint)fields.Length ||
            !ItemProperties.TryGetValue(ItemPropertyKey(item.ID, fields[index]), out var entry)) return vanilla;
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
        ItemProperties.Clear();
        install = null;
    }

    private static long ItemPropertyKey(int itemId, int descField) => ((long)itemId << 32) | (uint)descField;
}
