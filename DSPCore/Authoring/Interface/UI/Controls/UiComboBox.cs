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
        _comboBox.Items = [.. items.Select(s => s.Translate())];
        _comboBox.StartItemIndex = 0;
        _comboBox.DropDownCount = Math.Min(items.Length, 8);
        int selected = _comboBox.itemIndex;
        if (selected < 0) return;
        _refreshingItems = true;
        try { _comboBox.itemIndex = selected; }
        finally { _refreshingItems = false; }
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
            || descriptor.Choices is not { Length: > 0 } choices)
            throw new ArgumentException("Bind a string choice with BindChoice first.", nameof(option));
        UnbindAll();
        SetItems(OptionRuntime.ResolveChoiceLabels(descriptor));
        void Sync(string value) => SetIndex(Math.Max(0, OptionRuntime.FindChoiceIndex(descriptor, value)));
        Sync(option.Value);
        gameObject.SetActive(OptionRuntime.IsVisible(descriptor));
        SetEditable(OptionRuntime.IsEditable(descriptor));
        _selChanged = index => {
            if ((uint)index < (uint)choices.Length && OptionRuntime.IsEditable(descriptor) && option.Value != choices[index])
                option.Value = choices[index];
        };
        OnSelChanged += _selChanged;
        option.Changed += Sync;
        _unbindOption = () => option.Changed -= Sync;
        return this;
    }

    public void SetIndex(int index) {
        // Vanilla Start otherwise overwrites explicit selections and raises a change event.
        _comboBox.InitItemIndexSelf = false;
        _comboBox.itemIndex = index;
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
        if (_config != null && _configChanged != null) {
            _config.SettingChanged -= _configChanged;
            _config = null;
            _configChanged = null;
        }
        if (_unbindOption != null) {
            _unbindOption();
            _unbindOption = null;
        }
    }

    public void SetConfigEntry(ConfigEntry<int> config) {
        UnbindAll();
        SetIndex(config.Value);
        _config = config;
        _selChanged = value => config.Value = value;
        OnSelChanged += _selChanged;
        _configChanged = (_, _) => SetIndex(config.Value);
        config.SettingChanged += _configChanged;
    }

    /// <summary>
    /// 将下拉框双向绑定到 DSPCore 响应式整数索引配置项，并在控件销毁时自动退订。
    /// Two-way binds this dropdown to a DSPCore reactive integer option entry and unsubscribes on destroy.
    /// </summary>
    public void SetOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) {
        UnbindAll();
        if (option == null) return;
        SetIndex(option.Value);
        _selChanged = value => option.Value = value;
        OnSelChanged += _selChanged;
        Action<int> listener = value => {
            SetIndex(value);
            onChanged?.Invoke(value);
        };
        option.Changed += listener;
        _unbindOption = () => option.Changed -= listener;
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
        SetIndex(IndexOf(option.Value));
        _selChanged = index => {
            if (index >= 0 && index < values.Length) option.Value = values[index];
        };
        OnSelChanged += _selChanged;
        Action<TEnum> listener = value => {
            SetIndex(IndexOf(value));
            onChanged?.Invoke(value);
        };
        option.Changed += listener;
        _unbindOption = () => option.Changed -= listener;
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
