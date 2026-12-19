#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 用于角落选择项的下拉框控件。
/// </summary>
public class UiCornerComboBox : MonoBehaviour {
    private RectTransform _rectTrans;
    private UIComboBox _comboBox;
    private bool _refreshingItems;
    public Action<int> OnSelChanged;

    private static GameObject _baseObject;

    public static void InitBaseObject() {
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
        box.onItemIndexChange.AddListener(() => { if (!cb._refreshingItems) cb.OnSelChanged?.Invoke(box.itemIndex); });

        return cb;
    }

    protected void OnDestroy() {
        UnbindAll();
    }

    public void SetFontSize(int size) {
        var textComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        if (textComp) textComp.fontSize = size;
        foreach (var text in _comboBox.m_DropDownContent.GetComponentsInChildren<Text>(true)) {
            text.fontSize = size;
        }

        _comboBox.m_ListItemRes.GetComponentInChildren<Text>(true).fontSize = size;
    }

    public void SetItems(params string[] items) {
        string[] source = items ?? Array.Empty<string>();
        _comboBox.Items = [.. source.Select(s => (s ?? string.Empty).Translate())];
        _comboBox.StartItemIndex = 0;
        int count = _comboBox.Items.Count;
        _comboBox.DropDownCount = count;
        int selected = _comboBox.itemIndex;
        if (selected < 0) return;
        selected = count == 0 ? 0 : Math.Min(selected, count - 1);
        bool previous = _refreshingItems;
        _refreshingItems = true;
        try { _comboBox.itemIndex = selected; }
        finally { _refreshingItems = previous; }
    }

    public List<string> Items => _comboBox.Items;

    public void UpdateLabelText() {
        var textComp = _comboBox.transform.Find("Main Button")?.GetComponentInChildren<Text>();
        int index = _comboBox.itemIndex;
        if (textComp) textComp.text = (uint)index < (uint)_comboBox.Items.Count ? _comboBox.Items[index] : string.Empty;
    }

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

    public void SetSize(float width, float height) {
        _rectTrans.sizeDelta = new(width > 0f ? width : _rectTrans.sizeDelta.x,
            height > 0f ? height : _rectTrans.sizeDelta.y);
    }

    public void AddOnSelChanged(Action<int> action) => OnSelChanged += action;

    private EventHandler _configChanged;
    private Action<int> _selChanged;
    private ConfigEntry<int> _config;

    private void UnbindAll() {
        if (_selChanged != null) {
            OnSelChanged -= _selChanged;
            _selChanged = null;
        }
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        _config = null;
        _configChanged = null;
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

    public UiCornerComboBox WithFontSize(int size) {
        SetFontSize(size);
        return this;
    }

    public UiCornerComboBox WithItems(params string[] items) {
        SetItems(items);
        return this;
    }

    public UiCornerComboBox WithIndex(int index) {
        SetIndex(index);
        return this;
    }

    public UiCornerComboBox WithSize(float width, float height) {
        SetSize(width, height);
        return this;
    }

    public UiCornerComboBox WithOnSelChanged(params Action<int>[] action) {
        foreach (var act in action)
            AddOnSelChanged(act);
        return this;
    }

    public UiCornerComboBox WithConfigEntry(ConfigEntry<int> config) {
        SetConfigEntry(config);
        return this;
    }

    public float Width => _rectTrans.sizeDelta.x;
    public float Height => _rectTrans.sizeDelta.y;
}
