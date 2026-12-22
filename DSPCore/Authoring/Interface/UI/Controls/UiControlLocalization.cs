#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class UiControlLocalization
{
    internal static string Translate(string? key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        return ModResources.TryTranslate(key!, out var value) ? value : key!.Translate();
    }

    private static void Watch(Component target, Action? refresh)
    {
        var watcher = target.GetComponent<UiLocalizationWatcher>();
        if (watcher == null && refresh == null) return;
        if (watcher == null) watcher = target.gameObject.AddComponent<UiLocalizationWatcher>();
        watcher.Bind(refresh);
    }

    internal static void SetLabel(Text label, string? key, Action? resize = null)
    {
        string rendered = Translate(key);
        label.text = rendered;
        resize?.Invoke();
        void Refresh()
        {
            if (label == null || label.text != rendered) return;
            rendered = Translate(key);
            label.text = rendered;
            resize?.Invoke();
        }
        Watch(label, string.IsNullOrEmpty(key) ? null : Refresh);
    }

    internal static void SetTip(UIButton button, string? title, string? content = null)
    {
        void Refresh()
        {
            if (button == null || button.tips.type != UIButton.ItemTipType.Other) return;
            button.tips.tipTitle = Translate(title);
            button.tips.tipText = content == null ? null : Translate(content);
            button.UpdateTip();
        }
        Refresh();
        Watch(button, string.IsNullOrEmpty(title) && string.IsNullOrEmpty(content) ? null : Refresh);
    }

    internal static void UpdateLabelText(UIComboBox combo)
    {
        var label = combo.transform.Find("Main Button")?.GetComponentInChildren<Text>(true);
        int index = combo.itemIndex;
        if (label != null) label.text = (uint)index < (uint)combo.Items.Count ? combo.Items[index] : string.Empty;
    }

    internal static void SetItems(UIComboBox combo, string[]? items, int limit, Action<Action> silently)
    {
        var keys = items == null ? Array.Empty<string>() : (string[])items.Clone();
        void Apply(bool languageChange)
        {
            int selected = combo.itemIndex;
            int start = languageChange ? combo.StartItemIndex : 0;
            var labels = new List<string>(keys.Length);
            foreach (string key in keys) labels.Add(Translate(key));
            combo.Items = labels;
            combo.StartItemIndex = start;
            combo.DropDownCount = Math.Min(keys.Length, limit);
            if (languageChange) combo.UpdateItems();
            if (selected >= 0) combo.itemIndex = keys.Length == 0 ? 0 : Math.Min(selected, keys.Length - 1);
            UpdateLabelText(combo);
        }
        silently(() => Apply(false));
        Watch(combo, keys.Length == 0 ? null : () => silently(() => Apply(true)));
    }
}

internal sealed class UiLocalizationWatcher : MonoBehaviour
{
    private Action? refresh;
    private int languageId;
    private int revision;

    internal static UiLocalizationWatcher Attach(RectTransform root, Action refresh)
    {
        var watcher = root.gameObject.AddComponent<UiLocalizationWatcher>();
        watcher.Bind(refresh);
        return watcher;
    }

    internal void Bind(Action? callback)
    {
        languageId = ResourceRegistry.ResolveCurrentLanguageId();
        revision = DspCore.Resources.LocalizationRevision;
        refresh = callback;
        enabled = callback != null;
    }

    private void Update()
    {
        int language = ResourceRegistry.ResolveCurrentLanguageId();
        int currentRevision = DspCore.Resources.LocalizationRevision;
        if (language == languageId && currentRevision == revision) return;
        languageId = language;
        revision = currentRevision;
        refresh?.Invoke();
    }

    private void OnDestroy() => refresh = null;
}
