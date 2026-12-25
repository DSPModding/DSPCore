#nullable enable
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static DSPCore.OptionBindingCleanup;

namespace DSPCore;

public static partial class Ui
{
    /// <summary>创建单行文本输入框，占位符可传本地化键。Creates a single-line text field with an optional localized placeholder.</summary>
    public static UiInputField InputField(RectTransform parent, float left, float top, float width,
        string text = "", string placeholder = "") => new(parent, left, top, width, text, placeholder);

    /// <summary>创建双向绑定的文本框，提交后写回选项，选项变化时通知调用方。Creates a text field that commits edits to an option and reports option changes.</summary>
    public static UiInputField InputField(RectTransform parent, float left, float top, float width,
        OptionEntry<string> option, Action<string>? onChanged = null, string placeholder = "")
    {
        if (option == null) throw new ArgumentNullException(nameof(option));
        return new UiInputField(parent, left, top, width, option.Value, placeholder, option: option, onChanged: onChanged);
    }

    /// <summary>创建有闭区间限制的数值框，非法编辑恢复原值。Creates a numeric field with inclusive bounds that reverts invalid edits.</summary>
    public static UiInputField NumberField(RectTransform parent, float left, float top, float width,
        double value = 0, double min = double.MinValue, double max = double.MaxValue, string placeholder = "")
    {
        if (double.IsNaN(min) || double.IsInfinity(min)) throw new ArgumentOutOfRangeException(nameof(min));
        if (double.IsNaN(max) || double.IsInfinity(max) || max < min) throw new ArgumentOutOfRangeException(nameof(max));
        if (!(value >= min && value <= max)) throw new ArgumentOutOfRangeException(nameof(value));
        return new UiInputField(parent, left, top, width, string.Empty, placeholder, value, min, max);
    }
}

/// <summary>带提交校验和独立编辑状态的文本或数值框。A text or number field with independent edit state and commit validation.</summary>
public sealed class UiInputField
{
    internal const float Height = 30f;
    private readonly double min;
    private readonly double max;
    private string committed;

    internal UiInputField(RectTransform parent, float left, float top, float width, string text, string placeholder,
        double? number = null, double min = 0, double max = 0,
        OptionEntry<string>? option = null, Action<string>? onChanged = null)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        UiPagingValidation.RequireFinite(left, nameof(left));
        UiPagingValidation.RequireFinite(top, nameof(top));
        UiPagingValidation.RequirePositiveFinite(width, nameof(width));
        this.min = min;
        this.max = max;
        Number = number;
        committed = number?.ToString("R", CultureInfo.InvariantCulture) ?? text ?? string.Empty;
        var go = new GameObject("input-field", typeof(RectTransform), typeof(Image));
        Root = UiRectTransformUtils.NormalizeRectWithTopLeft(go.transform, left, top, parent);
        Root.sizeDelta = new Vector2(width, Height);
        var background = go.GetComponent<Image>()!;
        background.color = new Color(1f, 1f, 1f, 0.05f);
        Field = go.AddComponent<InputField>();
        Field.targetGraphic = background;
        Text Label(string name, UiTextTone tone)
        {
            var label = UiPageLayout.AddCenteredText(Root, 6f, 0, Math.Max(1f, width - 12f), Height,
                string.Empty, UiPageLayout.BodyFontSize, tone, TextAnchor.MiddleLeft, name);
            label.supportRichText = false;
            label.raycastTarget = false;
            return label;
        }
        Field.textComponent = Label("value", UiTextTone.Body);
        if (!string.IsNullOrEmpty(placeholder))
        {
            var hint = Label("placeholder", UiTextTone.Muted);
            Field.placeholder = hint;
            void Refresh() => hint.text = UiControlLocalization.Translate(placeholder);
            Refresh();
            UiLocalizationWatcher.Attach(Root, Refresh);
        }
        Field.SetTextWithoutNotify(committed);
        Field.onEndEdit.AddListener(Commit);
        var window = FindWindow(parent);
        if (window != null) window.TrackControlBounds(left, top + Height / 2f, Root.sizeDelta);
        if (option != null) BindOption(window, option, onChanged);
    }

    private void BindOption(UiWindow? window, OptionEntry<string> option, Action<string>? onChanged)
    {
        void Refresh()
        {
            var descriptor = ResolveOptionDescriptor(option);
            if (committed != option.Value) SetText(option.Value);
            ApplyOptionState(descriptor, Root.gameObject, enabled => Field.interactable = enabled);
        }
        void Write(string value)
        {
            if (Field.interactable && Root.gameObject.activeSelf) option.Value = value;
            if (Field != null && committed != option.Value) SetText(option.Value);
        }
        void Sync(string value)
        {
            if (Field == null) return;
            SetText(option.Value);
            onChanged?.Invoke(value);
        }
        void PresentationChanged(string owner, string section, string key)
        {
            if (Field != null && (MatchesOption(option, owner, section, key) || HasConditions(ResolveOptionDescriptor(option)))) Refresh();
        }
        Refresh();
        AttachCleanup(Root.gameObject, window, () =>
        {
            OnEndEdit -= Write;
            option.Changed -= Sync;
            OptionRuntime.PresentationChanged -= PresentationChanged;
        });
        OnEndEdit += Write;
        option.Changed += Sync;
        OptionRuntime.PresentationChanged += PresentationChanged;
    }

    /// <summary>输入框根节点。The input field root.</summary>
    public RectTransform Root { get; }
    /// <summary>承载实时编辑和焦点的 Unity 输入框。The Unity field holding live edits and focus.</summary>
    public InputField Field { get; }
    /// <summary>最近提交的数值，文本模式为空。The last committed number, or null in text mode.</summary>
    public double? Number { get; private set; }
    /// <summary>有效编辑提交后返回文本，数值以小数点格式返回。Reports accepted edits as text with a decimal point for numbers.</summary>
    public event Action<string>? OnEndEdit;

    /// <summary>静默设置文本模式的值。Sets a text field without submitting an edit.</summary>
    public void SetText(string text)
    {
        if (Number.HasValue) throw new InvalidOperationException("Use SetNumber for numeric fields.");
        committed = text ?? string.Empty;
        Field.SetTextWithoutNotify(committed);
    }

    /// <summary>静默设置范围内的数值。Sets an in-range number without submitting an edit.</summary>
    public void SetNumber(double value)
    {
        if (!Number.HasValue) throw new InvalidOperationException("Use SetText for text fields.");
        if (!(value >= min && value <= max)) throw new ArgumentOutOfRangeException(nameof(value));
        Number = value;
        committed = value.ToString("R", CultureInfo.InvariantCulture);
        Field.SetTextWithoutNotify(committed);
    }

    private void Commit(string value)
    {
        bool canceled = Field.wasCanceled;
        if (canceled && VFInput.escape && EventSystem.current?.currentSelectedGameObject == Field.gameObject)
            VFInput.UseEscape();
        ReleaseFocus(Root);
        if (canceled)
        {
            Field.SetTextWithoutNotify(committed);
            return;
        }
        if (Number.HasValue)
        {
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                !(number >= min && number <= max))
            {
                Field.SetTextWithoutNotify(committed);
                return;
            }
            SetNumber(number);
        }
        else SetText(value);
        OnEndEdit?.Invoke(committed);
    }

    internal static void ReleaseFocus(Transform owner)
    {
        var system = EventSystem.current;
        if (system == null || system.alreadySelecting || owner == null) return;
        var selected = system.currentSelectedGameObject;
        if (selected == null || selected.GetComponent<InputField>() == null) return;
        for (Transform? node = selected.transform; node != null; node = node.parent)
        {
            if (node != owner) continue;
            // OnDeselect ends an active edit. Never clear a new selection made by the submit handler.
            system.SetSelectedGameObject(null);
            return;
        }
    }

    internal static bool HasInputFocus()
    {
        if (VFInput.inputing) return true;
        var system = EventSystem.current;
        var selected = system != null ? system.currentSelectedGameObject : null;
        var field = selected != null ? selected.GetComponent<InputField>() : null;
        return field != null && field.isActiveAndEnabled && field.isFocused;
    }
}
