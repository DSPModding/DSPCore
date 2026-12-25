#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DSPCore;

// Keep the scroll view and surviving rows alive even when a predicate inserts/removes a neighbour.
internal sealed class OptionRows(UiScrollView scroll, float width, float controlWidth, float gap,
    Func<OptionDescriptor, string> read, Action<OptionDescriptor, string> write)
{
    private const float RowHeight = 42f;
    private const float ResetWidth = 76f;
    private readonly Dictionary<object, Row> mounted = new();
    private readonly List<object> removed = new();
    private int pass;
    private float top;

    private sealed class Row(RectTransform root, bool editable)
    {
        internal readonly RectTransform Root = root;
        internal readonly bool Editable = editable;
        internal Action<string> Sync;
        internal string LastValue;
        internal int Pass;

        internal void Release()
        {
            Root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(Root.gameObject);
        }
    }

    internal void Begin()
    {
        pass++;
        top = gap;
    }

    internal void End()
    {
        foreach (var pair in mounted)
            if (pair.Value.Pass != pass) removed.Add(pair.Key);
        foreach (var key in removed)
        {
            mounted[key].Release();
            mounted.Remove(key);
        }
        removed.Clear();
        scroll.SetContentHeight(top + 12f);
    }

    private Row Create(object key, bool editable, float height)
    {
        var go = new GameObject("option-row", typeof(RectTransform));
        var root = UiRectTransformUtils.NormalizeRectWithTopLeft(go.transform, 0f, top, scroll.Content);
        root.sizeDelta = new Vector2(width, height);
        return mounted[key] = new Row(root, editable);
    }

    private void Place(Row row)
    {
        row.Pass = pass;
        if (row.Root.anchoredPosition.y != -top) row.Root.anchoredPosition = new Vector2(0f, -top);
        top += row.Root.sizeDelta.y + gap;
    }

    internal void Decoration(object key, float height, Action<RectTransform, float, float> build)
    {
        if (!mounted.TryGetValue(key, out var row))
        {
            row = Create(key, false, height);
            build(row.Root, 0f, width);
        }
        Place(row);
    }

    internal void Option(OptionDescriptor option, bool editable)
    {
        if (!mounted.TryGetValue(option, out var row) || row.Editable != editable)
        {
            row?.Release();
            float x = Math.Max(160f, width - controlWidth - (option.CanReset ? ResetWidth + 16f : 8f));
            float labelWidth = x - 24f;
            float height = RowHeight + OptionRuntime.ResolveTooltipHeight(option, labelWidth, UiPageLayout.HintFontSize, 20f);
            row = Create(option, editable, height);
            Build(row, option, x, labelWidth);
        }
        Place(row);
        var current = read(option);
        if (row.LastValue == current) return;
        row.Sync(current);
        row.LastValue = current;
    }

    private void Build(Row row, OptionDescriptor option, float x, float labelWidth)
    {
        var parent = row.Root;
        const float middle = RowHeight / 2f;
        string label = string.IsNullOrEmpty(option.DisplayName) ? option.Key : option.DisplayName;
        UiPageLayout.AddCenteredText(parent, 12f, 0f, labelWidth, RowHeight, OptionRuntime.ResolveLabel(label),
            UiPageLayout.BodyFontSize, UiTextTone.Body, TextAnchor.MiddleLeft, "option-row-label", wrap: true);
        if (OptionRuntime.ResolveTooltip(option) is { } tooltip)
            UiPageLayout.AddCenteredText(parent, 12f, RowHeight - 4f, labelWidth, parent.sizeDelta.y - RowHeight,
                OptionRuntime.ResolveLabel(tooltip), UiPageLayout.HintFontSize, UiTextTone.Muted, TextAnchor.MiddleLeft,
                "option-row-tooltip", wrap: true);
        UiPageLayout.AddHorizontalDivider(parent, 12f, parent.sizeDelta.y + 1f, width - 16f,
            UiPageLayout.RowDividerColor, 1f, "option-row-line");

        void Commit(string raw)
        {
            if (!row.Editable || !parent || !parent.gameObject.activeInHierarchy) return;
            if (OptionRuntime.IsValidValue(option.Kind, raw)) write(option, raw);
            if (!parent || !parent.gameObject.activeInHierarchy) return;
            row.LastValue = read(option);
            row.Sync(row.LastValue);
        }

        if (row.Editable && option.CanReset)
            UiWindow.CreateButton(parent, width - ResetWidth, middle, OptionText.Reset.Translate(),
                () => Commit(option.DefaultValue), ResetWidth, UiPageLayout.BodyFontSize, "option-row-reset");

        if (option.Kind == OptionValueKind.Bool)
        {
            var box = UiCheckBox.CreateCheckBox(parent, x, middle, false, string.Empty, UiPageLayout.BodyFontSize);
            box.SetEnable(row.Editable);
            box.OnChecked += value => Commit(value.ToString());
            row.Sync = raw => box.Checked = bool.TryParse(raw, out var value) ? value : bool.TryParse(option.DefaultValue, out value) && value;
        }
        else if (option.Kind == OptionValueKind.Enum && OptionRuntime.HasChoices(option))
        {
            var combo = UiComboBox.CreateComboBox(parent, x, middle).WithItems(OptionRuntime.ResolveChoiceLabels(option))
                .WithSize(controlWidth, 0f).WithFontSize(UiPageLayout.BodyFontSize);
            combo.SetEditable(row.Editable);
            combo.WithOnSelChanged(index =>
            {
                if ((uint)index < (uint)OptionRuntime.ResolveChoiceCount(option)) Commit(OptionRuntime.ResolveChoiceValue(option, index));
            });
            row.Sync = raw =>
            {
                int index = OptionRuntime.FindChoiceIndex(option, raw);
                combo.SetIndex(index >= 0 ? index : Math.Max(0, OptionRuntime.FindChoiceIndex(option, option.DefaultValue)));
            };
        }
        else if (option.Minimum.HasValue && option.Maximum.HasValue &&
                 option.Kind is OptionValueKind.IntRange or OptionValueKind.FloatRange or OptionValueKind.DoubleRange)
        {
            float valueWidth = option.Kind == OptionValueKind.DoubleRange ? 116f : 80f;
            var slider = UiSlider.CreateSlider(parent, x, middle, 0f, 0f, 1f, "G", controlWidth - valueWidth - 10f, valueWidth);
            UiPageLayout.Apply(slider.LabelText, UiTextTone.Body);
            slider.SetEnable(row.Editable && option.Minimum < option.Maximum);
            slider.OnValueChanged += position =>
            {
                var value = OptionRuntime.RangeValue(option, position);
                Commit(option.Kind switch
                {
                    OptionValueKind.IntRange => ((int)value).ToString(CultureInfo.InvariantCulture),
                    OptionValueKind.FloatRange => ((float)value).ToString("R", CultureInfo.InvariantCulture),
                    _ => value.ToString("R", CultureInfo.InvariantCulture)
                });
            };
            row.Sync = raw =>
            {
                var value = Options.ParseDouble(raw, Options.ParseDouble(option.DefaultValue, option.Minimum.Value));
                value = Math.Max(option.Minimum.Value, Math.Min(option.Maximum.Value, value));
                slider.Value = OptionRuntime.RangePosition(option, value);
                slider.SetLabelText(OptionRuntime.FormatNumber(option, value, option.Kind == OptionValueKind.IntRange ? "F0" : "G"));
            };
        }
        else
        {
            var input = Ui.InputField(parent, x, middle - UiInputField.Height / 2f, controlWidth);
            input.Root.gameObject.name = "option-row-input";
            input.Field.interactable = row.Editable;
            input.OnEndEdit += Commit;
            row.Sync = input.SetText;
        }
    }
}
