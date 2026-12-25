#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

public static partial class Ui {
    /// <summary>创建下拉框，按需使用星球详情的角落样式。Creates a dropdown with an optional corner style from the star details panel.</summary>
    public static UiComboBox ComboBox(RectTransform parent, float x, float y, int fontSize = 15, bool corner = false) {
        var window = OptionBindingCleanup.FindWindow(parent);
        var combo = corner ? UiCornerComboBox.CreateComboBox(parent, x, y) : UiComboBox.CreateComboBox(parent, x, y);
        combo.WithFontSize(Math.Max(15, fontSize));
        if (window != null) {
            window.TrackControlBounds(x, y, new Vector2(combo.Width, combo.Height));
            OptionBindingCleanup.AttachCleanup(combo.gameObject, window, combo.Unbind);
        }
        return combo;
    }
}

/// <summary>
/// 可复用文本下拉框控件。
/// Reusable text dropdown control with optional OptionEntry two-way binding.
/// </summary>
public class UiComboBox : MonoBehaviour {
    private RectTransform _rectTrans;
    private UIComboBox _comboBox;
    private bool _refreshingItems;
    /// <summary>用户选择条目时报告从零开始的下标。Reports the zero-based index when the user selects an item.</summary>
    public event Action<int> OnSelChanged;

    private static GameObject _baseObject;

    internal static void InitBaseObject() {
        if (_baseObject) return;
        var fontSource = UIRoot.instance.uiGame.buildMenu.uxFacilityCheck.transform.Find("text")?.GetComponent<Text>();
        var go = Instantiate(UIRoot.instance.optionWindow.resolutionComp.gameObject);
        go.name = "dspcore-combo-box";
        go.SetActive(false);

        var rect = (RectTransform)go.transform;
        var cbctrl = rect.GetComponent<UIComboBox>();
        cbctrl.Items.Clear();
        cbctrl.UpdateItems();
        if (fontSource) {
            var txtComp = cbctrl.m_ListItemRes.GetComponentInChildren<Text>(true);
            if (txtComp) {
                txtComp.font = fontSource.font;
                txtComp.fontSize = fontSource.fontSize;
                txtComp.fontStyle = fontSource.fontStyle;
            }
            txtComp = rect.Find("Main Button/Text")?.GetComponent<Text>();
            if (txtComp) {
                txtComp.font = fontSource.font;
                txtComp.fontSize = fontSource.fontSize;
                txtComp.fontStyle = fontSource.fontStyle;
            }
        }
        cbctrl.onSubmit.RemoveAllListeners();
        cbctrl.onItemIndexChange.RemoveAllListeners();
        _baseObject = go;
    }

    /// <summary>在指定位置创建下拉框。Creates a dropdown at the given position.</summary>
    internal static UiComboBox CreateComboBox(RectTransform parent, float x, float y) {
        InitBaseObject();
        var gameObject = Instantiate(_baseObject, parent, false);
        gameObject.name = "dspcore-combo-box";
        gameObject.SetActive(true);
        var cb = gameObject.AddComponent<UiComboBox>();
        cb.Initialize(parent, x, y);
        return cb;
    }

    internal void Initialize(RectTransform parent, float x, float y) {
        _rectTrans = NormalizeRectWithMidLeft(this, x, y, parent);
        _comboBox = _rectTrans.GetComponent<UIComboBox>();
        _comboBox.onItemIndexChange.AddListener(() => SelectionChanged(_comboBox.itemIndex));
    }

    /// <summary>销毁时解除配置订阅。Removes configuration subscriptions on destruction.</summary>
    protected void OnDestroy() {
        Unbind();
    }

    /// <summary>设置下拉框标签和条目的字号。Sets the font size of the dropdown label and items.</summary>
    internal void SetFontSize(int size) {
        foreach (var text in _comboBox.m_DropDownContent.GetComponentsInChildren<Text>(true)) {
            text.fontSize = size;
        }

        var item = _comboBox.m_ListItemRes.GetComponentInChildren<Text>(true);
        if (item) item.fontSize = size;
        var txtComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        if (txtComp) txtComp.fontSize = size;
    }

    /// <summary>获取当前下拉框中已翻译的条目。Gets the translated items currently shown in the dropdown.</summary>
    public IReadOnlyList<string> Items => _comboBox.Items;

    /// <summary>获取当前选中项从零开始的下标。Gets the zero-based index of the current selection.</summary>
    public int Index => _comboBox.itemIndex;

    /// <summary>翻译并替换条目，静默收回越界下标。Translates and replaces items and silently clamps the selection.</summary>
    internal void SetItems(params string[] items) {
        UiControlLocalization.SetItems(_comboBox, items, this is UiCornerComboBox ? int.MaxValue : 8, RefreshSilently);
    }

    private void RefreshSilently(Action refresh) {
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try {
            refresh();
        } finally {
            _refreshingItems = previous;
        }
    }

    internal void SetEditable(bool editable) => Binding.SetEditable(editable);

    /// <summary>静默设置当前条目下标。Sets the current item index without raising a selection event.</summary>
    internal void SetIndex(int index) {
        // Vanilla Start otherwise overwrites explicit selections and raises a change event.
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try {
            _comboBox.InitItemIndexSelf = false;
            _comboBox.itemIndex = index;
            if (this is UiCornerComboBox) UiControlLocalization.UpdateLabelText(_comboBox);
        }
        finally {
            _refreshingItems = previous;
        }
    }

    /// <summary>调整下拉框尺寸，非正值保留对应原尺寸。Resizes the dropdown while keeping dimensions with nonpositive arguments.</summary>
    internal void SetSize(float width, float height) {
        _rectTrans.sizeDelta = new(width > 0f ? width : _rectTrans.sizeDelta.x,
            height > 0f ? height : _rectTrans.sizeDelta.y);
    }

    private UiComboBinding _binding;
    private UiComboBinding Binding => _binding ??= new UiComboBinding(_comboBox, SetIndex, SetItems);

    private void SelectionChanged(int index) {
        if (_refreshingItems) return;
        if (this is UiCornerComboBox) UiControlLocalization.UpdateLabelText(_comboBox);
        _binding?.Select(index);
        OnSelChanged?.Invoke(index);
    }

    /// <summary>解除当前配置绑定并停止接收变更。Releases the current binding and stops receiving changes.</summary>
    public void Unbind() {
        _binding?.UnbindOption();
    }

    /// <summary>绑定整数下标，传空值解除绑定。Binds an integer index or clears the binding when null.</summary>
    internal void SetOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) => Binding.SetOptionEntry(option, onChanged);

    /// <summary>按枚举值顺序绑定选项。Binds choices in enumeration value order.</summary>
    internal void SetOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum => Binding.SetOptionEntry(option, onChanged);

    /// <summary>绑定字符串选项并刷新显示名，传空值解除绑定。Binds string choices and their labels or clears the binding when null.</summary>
    internal void SetOptionEntry(OptionEntry<string> option, Action<string> onChanged = null) => Binding.SetOptionEntry(option, onChanged);

    /// <summary>链式绑定具名字符串选项。Fluently binds a named string choice.</summary>
    public UiComboBox BindOption(OptionEntry<string> option, Action<string> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>设置字号并返回当前控件。Sets the font size and returns this control.</summary>
    public UiComboBox WithFontSize(int size) {
        SetFontSize(size);
        return this;
    }

    /// <summary>替换条目并返回当前下拉框。Replaces items and returns this dropdown.</summary>
    public UiComboBox WithItems(params string[] items) {
        SetItems(items);
        return this;
    }

    /// <summary>静默设置下标并返回当前下拉框。Sets the index silently and returns this dropdown.</summary>
    public UiComboBox WithIndex(int index) {
        SetIndex(index);
        return this;
    }

    /// <summary>设置控件尺寸并返回当前控件。Sets the dimensions and returns this control.</summary>
    public UiComboBox WithSize(float width, float height) {
        SetSize(width, height);
        return this;
    }

    /// <summary>添加用户选择监听并返回当前下拉框。Subscribes to user selections and returns this dropdown.</summary>
    internal UiComboBox WithOnSelChanged(Action<int> action) {
        OnSelChanged += action;
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式整数索引配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive integer option entry.
    /// </summary>
    public UiComboBox BindOption(OptionEntry<int> option, Action<int> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式枚举配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive enum option entry.
    /// </summary>
    public UiComboBox BindOption<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => _rectTrans.sizeDelta.x;
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => _rectTrans.sizeDelta.y;
}

internal sealed class UiComboBinding(UIComboBox combo, Action<int> setIndex, Action<string[]> setItems) {
    internal void SetEditable(bool editable) {
        foreach (var button in combo.GetComponentsInChildren<Button>(true)) button.interactable = editable;
    }

    private Action _unbind;
    private int _revision;
    private Action<int> _writeSelection;

    internal void UnbindOption() {
        _revision++;
        _writeSelection = null;
        _unbind?.Invoke();
        _unbind = null;
    }

    internal void Select(int index) => _writeSelection?.Invoke(index);

    /// <summary>绑定整数下标，传空值解除绑定。Binds an integer index or clears the binding when null.</summary>
    internal void SetOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) {
        BindOption(option, onChanged, (_, value) => value, (_, index) => option.Value = index);
    }

    /// <summary>按枚举值顺序绑定选项。Binds choices in enumeration value order.</summary>
    internal void SetOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum {
        var values = (TEnum[])Enum.GetValues(typeof(TEnum));
        BindOption(option, onChanged, (_, value) => Math.Max(0, Array.IndexOf(values, value)), (_, index) => {
            if ((uint)index < (uint)values.Length) option.Value = values[index];
        });
    }

    /// <summary>绑定字符串选项并刷新显示名，传空值解除绑定。Binds string choices and their labels or clears the binding when null.</summary>
    internal void SetOptionEntry(OptionEntry<string> option, Action<string> onChanged = null) {
        BindOption(option, onChanged,
            (descriptor, value) => Math.Max(0, OptionRuntime.FindChoiceIndex(descriptor, value)),
            (descriptor, index) => {
                if ((uint)index < (uint)OptionRuntime.ResolveChoiceCount(descriptor)) {
                    var next = OptionRuntime.ResolveChoiceValue(descriptor, index);
                    if (option.Value != next) option.Value = next;
                }
            }, true);
    }

    private void BindOption<T>(OptionEntry<T> option, Action<T> onChanged,
        Func<OptionDescriptor, T, int> indexOf, Action<OptionDescriptor, int> select, bool useChoices = false) {
        if (option == null) { UnbindOption(); return; }
        OptionDescriptor Resolve() => DspCore.Options.TryGetDescriptor(option.OwnerModGuid, option.Section, option.Key, out var current) ? current : null;
        var descriptor = Resolve();
        if (useChoices && (descriptor == null || !OptionRuntime.HasChoices(descriptor)))
            throw new ArgumentException("Bind a string option with choices first.", nameof(option));
        UnbindOption();
        int revision = _revision;
        void Refresh() {
            if (useChoices) setItems(OptionRuntime.ResolveChoiceLabels(descriptor));
            setIndex(indexOf(descriptor, option.Value));
            if (descriptor == null) return;
            bool visible = OptionRuntime.IsVisible(descriptor);
            bool editable = OptionRuntime.IsEditable(descriptor);
            if (revision != _revision) return;
            combo.gameObject.SetActive(visible);
            if (revision == _revision) SetEditable(editable);
        }
        void Sync(T value) {
            if (revision != _revision || (useChoices && descriptor == null)) return;
            setIndex(indexOf(descriptor, option.Value));
            onChanged?.Invoke(value);
        }
        void PresentationChanged(string owner, string section, string key) {
            if (revision != _revision) return;
            if (!OptionBindingCleanup.MatchesOption(option, owner, section, key)) {
                if (OptionBindingCleanup.HasConditions(descriptor))
                    OptionBindingCleanup.ApplyOptionState(descriptor, combo.gameObject, SetEditable);
                return;
            }
            var updated = Resolve();
            if (useChoices && (updated == null || !OptionRuntime.HasChoices(updated))) {
                setItems(Array.Empty<string>());
                SetEditable(false);
                descriptor = null;
                return;
            }
            descriptor = updated;
            Refresh();
        }
        void Unsubscribe() {
            option.Changed -= Sync;
            OptionRuntime.PresentationChanged -= PresentationChanged;
        }
        Refresh();
        if (revision != _revision) return;
        _writeSelection = index => {
            if (useChoices && descriptor == null) return;
            bool editable = descriptor == null || OptionRuntime.IsEditable(descriptor);
            if (revision != _revision) return;
            if (editable) select(descriptor, index);
            else setIndex(indexOf(descriptor, option.Value));
        };
        _unbind = Unsubscribe;
        option.Changed += Sync;
        OptionRuntime.PresentationChanged += PresentationChanged;
    }
}
