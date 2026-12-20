#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>使用星球详情模板的角落下拉框。A corner dropdown based on the star details template.</summary>
public class UiCornerComboBox : MonoBehaviour {
    private RectTransform _rectTrans;
    private UIComboBox _comboBox;
    private bool _refreshingItems;
    /// <summary>用户选择条目时报告从零开始的下标。Reports the zero-based index when the user selects an item.</summary>
    public event Action<int> OnSelChanged;

    private static GameObject _baseObject;

    internal static void InitBaseObject() {
        if (_baseObject) return;
        var go = Instantiate(UIRoot.instance.uiGame.starDetail.displayCombo.gameObject);
        go.name = "dspcore-corner-combo-box";
        go.SetActive(false);

        var cbctrl = go.transform.GetComponent<UIComboBox>();
        cbctrl.onSubmit.RemoveAllListeners();
        cbctrl.onItemIndexChange.RemoveAllListeners();
        cbctrl.Items.Clear();
        cbctrl.UpdateItems();
        _baseObject = go;
    }

    /// <summary>在指定位置创建下拉框。Creates a dropdown at the given position.</summary>
    public static UiCornerComboBox CreateComboBox(float x, float y, RectTransform parent) {
        InitBaseObject();
        var gameObject = Instantiate(_baseObject, parent, false);
        gameObject.name = "dspcore-corner-combo-box";
        gameObject.SetActive(true);
        var cb = gameObject.AddComponent<UiCornerComboBox>();
        RectTransform rtrans = NormalizeRectWithMidLeft(cb, x, y, parent);
        cb._rectTrans = rtrans;
        var box = rtrans.GetComponent<UIComboBox>();
        cb._comboBox = box;
        box.onItemIndexChange.AddListener(() => cb.SelectionChanged(box.itemIndex));

        return cb;
    }

    /// <summary>销毁时解除配置订阅。Removes configuration subscriptions on destruction.</summary>
    protected void OnDestroy() {
        UnbindAll();
    }

    /// <summary>设置下拉框标签和条目的字号。Sets the font size of the dropdown label and items.</summary>
    public void SetFontSize(int size) {
        var textComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        if (textComp) textComp.fontSize = size;
        foreach (var text in _comboBox.m_DropDownContent.GetComponentsInChildren<Text>(true)) {
            text.fontSize = size;
        }

        _comboBox.m_ListItemRes.GetComponentInChildren<Text>(true).fontSize = size;
    }

    /// <summary>翻译并替换条目，静默收回越界下标。Translates and replaces items and silently clamps the selection.</summary>
    public void SetItems(params string[] items) {
        string[] source = items ?? Array.Empty<string>();
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try {
            int selected = _comboBox.itemIndex;
            _comboBox.Items = [.. source.Select(s => (s ?? string.Empty).Translate())];
            _comboBox.StartItemIndex = 0;
            int count = _comboBox.Items.Count;
            _comboBox.DropDownCount = count;
            if (selected >= 0) _comboBox.itemIndex = count == 0 ? 0 : Math.Min(selected, count - 1);
        } finally {
            _refreshingItems = previous;
        }
    }

    /// <summary>获取当前显示的选项文本。Gets the current choice labels.</summary>
    public IReadOnlyList<string> Items => _comboBox.Items;

    /// <summary>按当前选择刷新主按钮文字。Refreshes the main button label from the current selection.</summary>
    public void UpdateLabelText() {
        var textComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        int index = _comboBox.itemIndex;
        if (textComp) textComp.text = (uint)index < (uint)_comboBox.Items.Count ? _comboBox.Items[index] : string.Empty;
    }

    /// <summary>静默设置当前条目下标。Sets the current item index without raising a selection event.</summary>
    public void SetIndex(int index) {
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

    /// <summary>调整下拉框尺寸，非正值保留对应原尺寸。Resizes the dropdown while keeping dimensions with nonpositive arguments.</summary>
    public void SetSize(float width, float height) {
        _rectTrans.sizeDelta = new(width > 0f ? width : _rectTrans.sizeDelta.x,
            height > 0f ? height : _rectTrans.sizeDelta.y);
    }

    private UiComboBinding _binding;
    private UiComboBinding Binding => _binding ??= new UiComboBinding(_comboBox, SetIndex, SetItems, UnbindAll);

    private void SelectionChanged(int index) {
        if (_refreshingItems) return;
        if (_config != null) _config.Value = index;
        else _binding?.Select(index);
        OnSelChanged?.Invoke(index);
    }

    /// <summary>双向绑定配置项，传空值解除原绑定。Binds a configuration entry in both directions or unbinds it when null.</summary>
    public void SetConfigEntry(ConfigEntry<int> config) {
        UnbindAll();
        if (config == null) return;
        SetIndex(config.Value);
        _config = config;
        _configChanged = (_, _) => {
            if (_config == config) SetIndex(config.Value);
        };
        config.SettingChanged += _configChanged;
    }

    private ConfigEntry<int> _config;
    private EventHandler _configChanged;

    private void UnbindAll() {
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        _config = null;
        _configChanged = null;
        _binding?.UnbindOption();
    }

    /// <summary>绑定整数下标，传空值解除绑定。Binds an integer index or clears the binding when null.</summary>
    public void SetOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) => Binding.SetOptionEntry(option, onChanged);

    /// <summary>按枚举值顺序绑定选项。Binds choices in enumeration value order.</summary>
    public void SetOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum => Binding.SetOptionEntry(option, onChanged);

    /// <summary>绑定字符串选项并刷新显示名，传空值解除绑定。Binds string choices and their labels or clears the binding when null.</summary>
    public void SetOptionEntry(OptionEntry<string> option, Action<string> onChanged = null) => Binding.SetOptionEntry(option, onChanged);

    /// <summary>链式绑定具名字符串选项。Fluently binds a named string choice.</summary>
    public UiCornerComboBox WithOptionEntry(OptionEntry<string> option, Action<string> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>设置字号并返回当前控件。Sets the font size and returns this control.</summary>
    public UiCornerComboBox WithFontSize(int size) {
        SetFontSize(size);
        return this;
    }

    /// <summary>替换条目并返回当前下拉框。Replaces items and returns this dropdown.</summary>
    public UiCornerComboBox WithItems(params string[] items) {
        SetItems(items);
        return this;
    }

    /// <summary>静默设置下标并返回当前下拉框。Sets the index silently and returns this dropdown.</summary>
    public UiCornerComboBox WithIndex(int index) {
        SetIndex(index);
        return this;
    }

    /// <summary>设置控件尺寸并返回当前控件。Sets the dimensions and returns this control.</summary>
    public UiCornerComboBox WithSize(float width, float height) {
        SetSize(width, height);
        return this;
    }

    /// <summary>添加用户选择监听并返回当前下拉框。Subscribes to user selections and returns this dropdown.</summary>
    public UiCornerComboBox WithOnSelChanged(Action<int> action) {
        OnSelChanged += action;
        return this;
    }

    /// <summary>绑定配置项并返回当前控件。Binds a configuration entry and returns this control.</summary>
    public UiCornerComboBox WithConfigEntry(ConfigEntry<int> config) {
        SetConfigEntry(config);
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式整数索引配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive integer option entry.
    /// </summary>
    public UiCornerComboBox WithOptionEntry(OptionEntry<int> option, Action<int> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>
    /// 链式双向绑定到 DSPCore 响应式枚举配置项。
    /// Fluently two-way binds this dropdown to a DSPCore reactive enum option entry.
    /// </summary>
    public UiCornerComboBox WithOptionEntry<TEnum>(OptionEntry<TEnum> option, Action<TEnum> onChanged = null)
        where TEnum : struct, Enum {
        SetOptionEntry(option, onChanged);
        return this;
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => _rectTrans.sizeDelta.x;
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => _rectTrans.sizeDelta.y;
}
