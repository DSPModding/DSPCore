#nullable disable
using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 可复用文本下拉框控件。
/// Reusable text dropdown control with optional ConfigEntry or OptionEntry two-way binding.
/// </summary>
public class UiComboBox : MonoBehaviour {
    private RectTransform _rectTrans;
    private UIComboBox _comboBox;
    private bool _refreshingItems;
    public Action<int> OnSelChanged;

    private static GameObject _baseObject;

    public static void InitBaseObject() {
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

    public static UiComboBox CreateComboBox(float x, float y, RectTransform parent) {
        InitBaseObject();
        var gameObject = Instantiate(_baseObject, parent, false);
        gameObject.name = "dspcore-combo-box";
        gameObject.SetActive(true);
        var cb = gameObject.AddComponent<UiComboBox>();
        var rtrans = NormalizeRectWithMidLeft(cb, x, y, parent);
        cb._rectTrans = rtrans;
        var box = rtrans.GetComponent<UIComboBox>();
        cb._comboBox = box;
        box.onItemIndexChange.AddListener(() => { if (!cb._refreshingItems) cb.OnSelChanged?.Invoke(box.itemIndex); });
        cb.UpdateComboBoxPosition();

        return cb;
    }

    protected void OnDestroy() {
        UnbindAll();
    }

    private void UpdateComboBoxPosition() {
        var rtrans = (RectTransform)_comboBox.transform;
        _rectTrans.sizeDelta = new(rtrans.sizeDelta.x, _rectTrans.sizeDelta.y);
    }

    public void SetFontSize(int size) {
        foreach (var text in _comboBox.m_DropDownContent.GetComponentsInChildren<Text>(true)) {
            text.fontSize = size;
        }

        _comboBox.m_ListItemRes.GetComponentInChildren<Text>(true).fontSize = size;
        var txtComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        if (txtComp) txtComp.fontSize = size;
        UpdateComboBoxPosition();
    }

    public void SetItems(params string[] items) {
        string[] source = items ?? Array.Empty<string>();
        _comboBox.Items = [.. source.Select(s => (s ?? string.Empty).Translate())];
        _comboBox.StartItemIndex = 0;
        int count = _comboBox.Items.Count;
        _comboBox.DropDownCount = Math.Min(count, 8);
        int selected = _comboBox.itemIndex;
        if (selected < 0) return;
        selected = count == 0 ? 0 : Math.Min(selected, count - 1);
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try { _comboBox.itemIndex = selected; }
        finally { _refreshingItems = previous; }
    }

    internal void SetEditable(bool editable) {
        foreach (var button in _comboBox.GetComponentsInChildren<Button>(true)) button.interactable = editable;
    }

    /// <summary>
    /// 绑定具名选项并在控件销毁时解除订阅。
    /// Binds a named choice and releases the subscription when the control is destroyed.
    /// </summary>
    public UiComboBox WithOptionEntry(OptionEntry<string> option) {
        if (option == null) throw new ArgumentNullException(nameof(option));
        if (!Options.TryGetOption(option.OwnerModGuid, option.Section, option.Key, out var descriptor)
            || !OptionRuntime.HasChoices(descriptor))
            throw new ArgumentException("Bind a string choice with BindChoice first.", nameof(option));
        UnbindAll();
        SetItems(OptionRuntime.ResolveChoiceLabels(descriptor));
        void Sync(string value) {
            if (descriptor != null) SetIndex(Math.Max(0, OptionRuntime.FindChoiceIndex(descriptor, value)));
        }
        void RefreshPresentation() {
            if (descriptor == null) return;
            gameObject.SetActive(OptionRuntime.IsVisible(descriptor));
            SetEditable(OptionRuntime.IsEditable(descriptor));
        }
        Sync(option.Value);
        RefreshPresentation();
        _selChanged = index => {
            if (descriptor == null || (uint)index >= (uint)OptionRuntime.ResolveChoiceCount(descriptor) || !OptionRuntime.IsEditable(descriptor)) return;
            var next = OptionRuntime.ResolveChoiceValue(descriptor, index);
            if (option.Value != next) option.Value = next;
        };
        OnSelChanged += _selChanged;
        option.Changed += Sync;
        Action<string, string, string> onPresentation = (owner, section, key) => {
            if (owner != option.OwnerModGuid || section != option.Section || key != option.Key) return;
            if (!Options.TryGetOption(option.OwnerModGuid, option.Section, option.Key, out var updated)
                || !OptionRuntime.HasChoices(updated))
                return;
            descriptor = updated;
            SetItems(OptionRuntime.ResolveChoiceLabels(descriptor));
            Sync(option.Value);
            RefreshPresentation();
        };
        OptionRuntime.PresentationChanged += onPresentation;
        _unbindOption = () => {
            option.Changed -= Sync;
            OptionRuntime.PresentationChanged -= onPresentation;
        };
        return this;
    }

    public void SetIndex(int index) {
        // Vanilla Start otherwise overwrites explicit selections and raises a change event.
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try {
            _comboBox.InitItemIndexSelf = false;
            _comboBox.itemIndex = index;
        }
        finally {
            _refreshingItems = previous;
        }
    }

    public void SetSize(float width, float height) {
        var rtrans = (RectTransform)_comboBox.transform;
        rtrans.sizeDelta =
            new(width > 0f ? width : rtrans.sizeDelta.x, height > 0f ? height : rtrans.sizeDelta.y);
        _rectTrans.sizeDelta = new(rtrans.sizeDelta.x, _rectTrans.sizeDelta.y);
    }

    public void AddOnSelChanged(Action<int> action) => OnSelChanged += action;

    private EventHandler _configChanged;
    private Action<int> _selChanged;
    private ConfigEntry<int> _config;
    private Action _unbindOption;

    private void UnbindAll() {
        if (_selChanged != null) {
            OnSelChanged -= _selChanged;
            _selChanged = null;
        }
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        _config = null;
        _configChanged = null;
        if (_unbindOption != null) {
            _unbindOption();
            _unbindOption = null;
        }
    }

    public void SetConfigEntry(ConfigEntry<int> config) {
        UnbindAll();
        if (config == null) return;
        SetIndex(config.Value);
        _config = config;
        _selChanged = value => config.Value = value;
        OnSelChanged += _selChanged;
        _configChanged = (_, _) => SetIndex(config.Value);
        config.SettingChanged += _configChanged;
    }

    private static OptionDescriptor ResolveDescriptor<T>(OptionEntry<T> option)
    {
        return Options.TryGetOption(option.OwnerModGuid, option.Section, option.Key, out var descriptor) ? descriptor : null;
    }

    /// <summary>
    /// 将下拉框双向绑定到 DSPCore 响应式整数索引配置项，并在控件销毁时自动退订。
    /// Two-way binds this dropdown to a DSPCore reactive integer option entry and unsubscribes on destroy.
    /// </summary>
    public void SetOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) {
        UnbindAll();
        if (option == null) return;
        var descriptor = ResolveDescriptor(option);
        void RefreshPresentation() {
            if (descriptor == null) return;
            gameObject.SetActive(OptionRuntime.IsVisible(descriptor));
            SetEditable(OptionRuntime.IsEditable(descriptor));
        }
        SetIndex(option.Value);
        RefreshPresentation();
        _selChanged = value => option.Value = value;
        OnSelChanged += _selChanged;
        Action<int> listener = value => {
            SetIndex(value);
            onChanged?.Invoke(value);
        };
        option.Changed += listener;
        Action<string, string, string> onPresentation = (owner, section, key) => {
            if (owner != option.OwnerModGuid || section != option.Section || key != option.Key) return;
            descriptor = ResolveDescriptor(option);
            RefreshPresentation();
        };
        OptionRuntime.PresentationChanged += onPresentation;
        _unbindOption = () => {
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        };
    }

    /// <summary>
    /// 将下拉框双向绑定到 DSPCore 响应式枚举配置项，并在控件销毁时自动退订。
    /// Two-way binds this dropdown to a DSPCore reactive enum option entry and unsubscribes on destroy.
    /// </summary>
    public void SetOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum {
        UnbindAll();
        if (option == null) return;
        var values = (TEnum[])Enum.GetValues(typeof(TEnum));
        int IndexOf(TEnum v) {
            int idx = Array.IndexOf(values, v);
            return idx >= 0 ? idx : 0;
        }
        var descriptor = ResolveDescriptor(option);
        void RefreshPresentation() {
            if (descriptor == null) return;
            gameObject.SetActive(OptionRuntime.IsVisible(descriptor));
            SetEditable(OptionRuntime.IsEditable(descriptor));
        }
        SetIndex(IndexOf(option.Value));
        RefreshPresentation();
        _selChanged = index => {
            if (index >= 0 && index < values.Length) option.Value = values[index];
        };
        OnSelChanged += _selChanged;
        Action<TEnum> listener = value => {
            SetIndex(IndexOf(value));
            onChanged?.Invoke(value);
        };
        option.Changed += listener;
        Action<string, string, string> onPresentation = (owner, section, key) => {
            if (owner != option.OwnerModGuid || section != option.Section || key != option.Key) return;
            descriptor = ResolveDescriptor(option);
            RefreshPresentation();
        };
        OptionRuntime.PresentationChanged += onPresentation;
        _unbindOption = () => {
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        };
    }

    public UiComboBox WithFontSize(int size) {
        SetFontSize(size);
        return this;
    }

    public UiComboBox WithItems(params string[] items) {
        SetItems(items);
        return this;
    }

    public UiComboBox WithIndex(int index) {
        SetIndex(index);
        return this;
    }

    public UiComboBox WithSize(float width, float height) {
        SetSize(width, height);
        return this;
    }

    public UiComboBox WithOnSelChanged(params Action<int>[] action) {
        foreach (var act in action)
            AddOnSelChanged(act);
        return this;
    }

    public UiComboBox WithConfigEntry(ConfigEntry<int> config) {
        SetConfigEntry(config);
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式整数索引配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive integer option entry.
    /// </summary>
    public UiComboBox WithOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式枚举配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive enum option entry.
    /// </summary>
    public UiComboBox WithOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum {
        SetOptionEntry(option, onChanged);
        return this;
    }

    public float Width => _rectTrans.sizeDelta.x;
    public float Height => _rectTrans.sizeDelta.y;
}
