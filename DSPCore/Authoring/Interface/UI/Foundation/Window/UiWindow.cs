#nullable disable
﻿using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiWindow modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiWindowCtl.cs
// 大部分UI来源为UXAssist，感谢@soarqin的源码以供参考！
/// <summary>
/// DSPCore 自定义窗口的基础布局、控件创建和刷新框架。
/// </summary>
public partial class UiWindow : ManualBehaviour {
    private const int MinFontSize = 15;
    private float _maxX;
    protected float MaxY;

    // 固定窗口尺寸常量
    protected const float WindowWidth = UiPageLayout.DesignWidth;
    protected const float WindowHeight = UiPageLayout.DesignHeight;

    // 布局常量
    protected const float TitleHeight = 48f;
    protected const float TabWidth = 130f;
    protected const float TabHeight = 27f;
    protected const float Margin = 30f;
    protected const float Spacing = 10f;
    protected const float LeftNavWidth = 130f;
    protected const float OuterMargin = 24f;
    protected const float SectionGap = 16f;
    protected const float RowGap = 8f;

    public event Action OnFree;
    private static GameObject _baseObject;

    public static void InitBaseObject() {
        if (_baseObject) return;
        var source = UIRoot.instance.uiGame.inserterWindow;
        var go = Instantiate(source.gameObject, source.transform.parent, false);
        go.SetActive(false);
        go.name = "dspcore-ui-window";
        DestroyImmediate(go.GetComponent<UIInserterWindow>());
        // The inserter's root Localizer restores its vanilla width on every OnEnable.
        DestroyImmediate(go.GetComponent<Localizer>());
        for (var i = go.transform.childCount - 1; i >= 0; i--) {
            var child = go.transform.GetChild(i).gameObject;
            if (child.name != "panel-bg" && child.name != "shadow") {
                DestroyImmediate(child);
            }
        }

        _baseObject = go;
    }

    public static T Create<T>(string name, string title = "") where T : UiWindow {
        InitBaseObject();
        var go = Instantiate(_baseObject, UIRoot.instance.uiGame.tankWindow.transform.parent, false);
        go.name = name;
        go.SetActive(false);
        UiWindow win = go.AddComponent<T>();
        if (!win) return null;

        var btn = go.transform.Find("panel-bg")?.gameObject.GetComponentInChildren<Button>(true);
        if (btn) btn.onClick.AddListener(win._Close);

        UiLayoutRuntime.AssignOwner(win);
        win.SetTitle(title);
        win.ApplyFixedWindowSize();
        win._Create();
        if (UiWindowManager.Initialized) {
            win._Init(win.data);
        }
        return (T)win;
    }

    protected override void _OnFree() {
        OnFree?.Invoke();
    }

    public virtual void TryClose() {
        _Close();
    }

    public virtual bool IsWindowFunctional() {
        return true;
    }

    public void Open() {
        RefreshTitle();
        _Open();
        transform.SetAsLastSibling();
    }

    public void Close() => _Close();

    internal string LayoutTitle { get; private set; } = string.Empty;
    internal bool HasLayoutSize { get; set; }
    private Text titleText;
    private int titleLanguageId = int.MinValue;
    private int titleRevision = -1;

    public void SetTitle(string title) {
        LayoutTitle = title ?? string.Empty;
        var root = this is UiDualNavWindow dual ? dual.VisiblePanelRoot : (RectTransform)transform;
        titleText = root.Find("panel-bg/title-text")?.GetComponent<Text>();
        if (!titleText) return;
        var localizer = titleText.GetComponent<Localizer>();
        if (localizer) localizer.enabled = false;
        if (this is UiDualNavWindow) titleText.gameObject.SetActive(LayoutTitle.Length != 0);
        RefreshTitle(true);
    }

    private void RefreshTitle(bool force = false) {
        if (!titleText) return;
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var revision = DspCore.Resources.LocalizationRevision;
        if (!force && language == titleLanguageId && revision == titleRevision) return;
        titleLanguageId = language;
        titleRevision = revision;
        var rendered = LayoutTitle.Length == 0 ? string.Empty :
            ModResources.TryTranslate(LayoutTitle, out var value) ? value : LayoutTitle.Translate();
        if (!string.Equals(titleText.text, rendered, StringComparison.Ordinal)) titleText.text = rendered;
    }

    protected override void _OnUpdate() {
        base._OnUpdate();
        RefreshTitle();
    }

    public void ApplyFixedWindowSize() {
        var trans = GetComponent<RectTransform>();
        trans.anchorMin = new Vector2(0.5f, 0.5f);
        trans.anchorMax = new Vector2(0.5f, 0.5f);
        trans.pivot = new Vector2(0.5f, 0.5f);
        trans.anchoredPosition = Vector2.zero;
        trans.sizeDelta = new(WindowWidth, WindowHeight);
        StretchWindowChild("panel-bg");
        StretchWindowChild("shadow");
    }

    private void StretchWindowChild(string childName) {
        var child = transform.Find(childName);
        if (child) {
            NormalizeRectWithMargin(child, 0f, 0f, 0f, 0f);
        }
    }

    public void AutoFitWindowSize() {
        var trans = GetComponent<RectTransform>();
        trans.sizeDelta = new(_maxX + Margin + TabWidth + Spacing + Margin, MaxY + TitleHeight + Margin);
    }

    public static Text AddText(float x, float y, RectTransform parent, string label, int fontSize = 15,
        string objName = "label") {
        var src = UIRoot.instance.uiGame.assemblerWindow.stateText;
        var txt = Instantiate(src, parent, false);
        txt.gameObject.name = objName;
        txt.text = label.Translate();
        txt.color = new(1f, 1f, 1f, 0.4f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.fontSize = Math.Max(MinFontSize, fontSize);
        txt.supportRichText = true;
        txt.rectTransform.sizeDelta = new(txt.preferredWidth + 8f, txt.preferredHeight + 8f);
        NormalizeRectWithMidLeft(txt.rectTransform, x, y, parent);
        return txt;
    }

    public Text AddText2(float x, float y, RectTransform parent, string label, int fontSize = 15,
        string objName = "label") {
        var text = AddText(x, y, parent, label, fontSize, objName);
        _maxX = Math.Max(_maxX, x + text.rectTransform.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + text.rectTransform.sizeDelta.y);
        return text;
    }

    public static UIButton AddTipsButton(float x, float y, RectTransform parent, string tipTitle, string tipContent,
        string objName = "tips-button") {
        var src = UIRoot.instance.galaxySelect.sandboxToggle.gameObject.transform.parent.Find("tip-button");
        var dst = Instantiate(src, parent, false);
        dst.gameObject.name = objName;
        var btn = dst.GetComponent<UIButton>();
        NormalizeRectWithMidLeft(btn, x, y, parent);
        btn.tips.topLevel = true;
        btn.tips.tipTitle = tipTitle;
        btn.tips.tipText = tipContent;
        btn.UpdateTip();
        return btn;
    }

    public UIButton AddTipsButton2(float x, float y, RectTransform parent, string tipTitle, string tipContent,
        string objName = "tips-button") {
        var tipsButton = AddTipsButton(x, y, parent, tipTitle, tipContent, objName);
        var rect = tipsButton.transform as RectTransform;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return tipsButton;
    }

    public UIButton AddButton(float x, float y, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "button", UnityAction onClick = null) {
        return AddButton(x, y, 150f, parent, text, fontSize, objName, onClick);
    }

    public UIButton AddButton(int xIdx, int xCount, float y, RectTransform parent, string text = "",
        int fontSize = 16,
        string objName = "button", UnityAction onClick = null) {
        (float, float) location = GetPosition(xIdx, xCount);
        return AddButton(location.Item1, y, location.Item2, parent, text, fontSize, objName, onClick);
    }

    public UIButton AddButton(float x, float y, float width, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "button", UnityAction onClick = null) {
        var panel = UIRoot.instance.uiGame.statWindow.performancePanelUI;
        var btn = Instantiate(panel.cpuActiveButton, parent, false);
        btn.gameObject.name = objName;
        var rect = NormalizeRectWithMidLeft(btn, x, y, parent);
        rect.sizeDelta = new(width, rect.sizeDelta.y);
        var textNode = btn.gameObject.transform.Find("button-text");
        var l = textNode != null ? textNode.GetComponent<Localizer>() : null;
        var t = textNode != null ? textNode.GetComponent<Text>() : null;
        if (l != null) {
            l.stringKey = text;
            l.translation = text.Translate();
        }

        if (t != null)
        {
            t.text = text.Translate();
            t.fontSize = Math.Max(MinFontSize, fontSize);
        }
        btn.CloseTip();
        btn.tips = new();
        btn.button.onClick.RemoveAllListeners();
        if (onClick != null) btn.button.onClick.AddListener(onClick);

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return btn;
    }

    public UiImageButton AddImageButton(float x, float y, RectTransform parent, Proto proto = null,
        string objName = "image-button") {
        var btn = UiImageButton.CreateImageButton(x, y, parent, proto);
        btn.gameObject.name = objName;

        _maxX = Math.Max(_maxX, x + btn.Width);
        MaxY = Math.Max(MaxY, y + btn.Height);
        return btn;
    }

    public UiFlatButton AddFlatButton(float x, float y, RectTransform parent, string text = "", int fontSize = 15,
        string objName = "button", UnityAction onClick = null) {
        var btn = UiFlatButton.CreateFlatButton(x, y, parent, text, Math.Max(MinFontSize, fontSize), _ => onClick?.Invoke());
        btn.gameObject.name = objName;

        _maxX = Math.Max(_maxX, x + btn.Width);
        MaxY = Math.Max(MaxY, y + btn.Height);
        return btn;
    }

    public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, ConfigEntry<bool> config, string label = "",
        int fontSize = 15) {
        var cb = UiCheckBox.CreateCheckBox(x, y, parent, config, label, Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + cb.Width);
        MaxY = Math.Max(MaxY, y + cb.Height);
        return cb;
    }

    // public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, bool check, string label = "",
    //     int fontSize = 15) {
    //     var cb = UiCheckBox.CreateCheckBox(x, y, parent, check, label, fontSize);
    //     _maxX = Math.Max(_maxX, x + cb.Width);
    //     MaxY = Math.Max(MaxY, y + cb.Height);
    //     return cb;
    // }

    public UiComboBox AddComboBox(float x, float y, RectTransform parent, int fontSize = 15) {
        var comboBox = UiComboBox.CreateComboBox(x, y, parent).WithFontSize(Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + comboBox.Width);
        MaxY = Math.Max(MaxY, y + comboBox.Height);
        return comboBox;
    }

    public UiCornerComboBox AddCornerComboBox(float x, float y, RectTransform parent, int fontSize = 15) {
        var comboBox = UiCornerComboBox.CreateComboBox(x, y, parent).WithFontSize(Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + comboBox.Width);
        MaxY = Math.Max(MaxY, y + comboBox.Height);
        return comboBox;
    }

    #region Slider

    /// <summary>
    /// 滑条索引与业务值之间的映射基类。
    /// </summary>
    public class ValueMapper<T> {
        public virtual int Min => 1;
        public virtual int Max => 100;

        public virtual int ValueToIndex(T value) =>
            (int)Convert.ChangeType(value, typeof(int), CultureInfo.InvariantCulture);

        public virtual T IndexToValue(int index) =>
            (T)Convert.ChangeType(index, typeof(T), CultureInfo.InvariantCulture);

        public virtual string FormatValue(string format, T value) {
            return string.Format($"{{0:{format}}}", value);
        }
    }

    /// <summary>
    /// 滑条位置是index，滑块显示数字是value
    /// </summary>
    public class RangeValueMapper<T>(int min, int max) : ValueMapper<T> {
        public override int Min => min;
        public override int Max => max;
    }

    /// <summary>
    /// 滑条位置是index，滑块显示数字是value
    /// </summary>
    private class ArrayMapper<T> : ValueMapper<T> {
        private readonly T[] _values;

        public ArrayMapper(T[] values) {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (values.Length == 0) throw new ArgumentException("Provide at least one slider value.", nameof(values));
            _values = (T[])values.Clone();
            Array.Sort(_values);
        }

        public override int Min => 0;
        public override int Max => _values.Length - 1;

        public override int ValueToIndex(T value) {
            return Array.BinarySearch(_values, value);
        }

        public override T IndexToValue(int index) {
            return _values[index >= 0 && index < _values.Length ? index : 0];
        }
    }

    public UiSlider AddSlider(float x, float y, RectTransform parent, float value, float minValue, float maxValue,
        string format = "G", float width = 0f) {
        var slider = UiSlider.CreateSlider(x, y, parent, value, minValue, maxValue, format, width);
        var rect = slider.rectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;
    }

    public UiSideSlider AddSideSlider(float x, float y, RectTransform parent, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float textWidth = 0f) {
        var slider = UiSideSlider.CreateSlider(x, y, parent, value, minValue, maxValue, format, width, textWidth);
        var rect = slider.rectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;
    }

    private static int SliderIndex<T>(ValueMapper<T> mapper, T value) {
        int index = mapper.ValueToIndex(value);
        if (mapper is ArrayMapper<T> && index < 0) index = ~index;
        return Math.Max(mapper.Min, Math.Min(mapper.Max, index));
    }

    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f) {
        var slider = UiSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, config.Value), valueMapper.Min, valueMapper.Max,
            format, width);
        slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        config.SettingChanged += SettingsChanged;
        OnFree += () => config.SettingChanged -= SettingsChanged;
        slider.OnValueChanged += () => {
            var index = Mathf.RoundToInt(slider.Value);
            config.Value = valueMapper.IndexToValue(index);
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        };

        var rect = slider.rectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        void SettingsChanged(object o, EventArgs a) {
            slider.slider.SetValueWithoutNotify(SliderIndex(valueMapper, config.Value));
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        }
    }

    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f, float textWidth = 0f) {
        var slider = UiSideSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, config.Value), valueMapper.Min,
            valueMapper.Max, format, width, textWidth);
        slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        config.SettingChanged += SettingsChanged;
        OnFree += () => config.SettingChanged -= SettingsChanged;
        slider.OnValueChanged += () => {
            var index = Mathf.RoundToInt(slider.Value);
            config.Value = valueMapper.IndexToValue(index);
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        };

        var rect = slider.rectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        void SettingsChanged(object o, EventArgs a) {
            slider.slider.SetValueWithoutNotify(SliderIndex(valueMapper, config.Value));
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        }
    }

    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f) {
        return AddSlider(x, y, parent, config, new ArrayMapper<T>(valueList), format, width);
    }

    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f) {
        return AddSideSlider(x, y, parent, config, new ArrayMapper<T>(valueList), format, width);
    }

    #endregion

    public InputField AddInputField(float x, float y, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "input", UnityAction<string> onChanged = null,
        UnityAction<string> onEditEnd = null) {
        var stationWindow = UIRoot.instance.uiGame.stationWindow;
        //public InputField nameInput;
        var inputField = Instantiate(stationWindow.nameInput, parent, false);
        inputField.gameObject.name = objName;
        var existingButton = inputField.GetComponent<UIButton>();
        if (existingButton != null) DestroyImmediate(existingButton);
        foreach (var trigger in inputField.GetComponentsInChildren<UnityEngine.UI.Youthcat.TextEventTrigger>(true)) {
            if (trigger != null) DestroyImmediate(trigger);
        }
        inputField.GetComponent<Image>().color = new(1f, 1f, 1f, 0.05f);
        var rect = NormalizeRectWithMidLeft(inputField, x, y, parent);
        rect.sizeDelta = new(210, rect.sizeDelta.y);
        inputField.text = text;
        inputField.textComponent.fontSize = fontSize;

        inputField.onValueChanged.RemoveAllListeners();
        if (onChanged != null) inputField.onValueChanged.AddListener(onChanged);
        inputField.onEndEdit.RemoveAllListeners();
        if (onEditEnd != null) inputField.onEndEdit.AddListener(onEditEnd);

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return inputField;
    }

    public InputField AddInputField(float x, float y, float width, RectTransform parent, ConfigEntry<string> config,
        int fontSize = 16, string objName = "input") {
        var stationWindow = UIRoot.instance.uiGame.stationWindow;
        //public InputField nameInput;
        var inputField = Instantiate(stationWindow.nameInput, parent, false);
        inputField.gameObject.name = objName;
        var existingButton = inputField.GetComponent<UIButton>();
        if (existingButton != null) DestroyImmediate(existingButton);
        foreach (var trigger in inputField.GetComponentsInChildren<UnityEngine.UI.Youthcat.TextEventTrigger>(true)) {
            if (trigger != null) DestroyImmediate(trigger);
        }
        inputField.GetComponent<Image>().color = new(1f, 1f, 1f, 0.05f);
        var rect = NormalizeRectWithMidLeft(inputField, x, y, parent);
        rect.sizeDelta = new(width, rect.sizeDelta.y);
        inputField.text = config.Value;
        inputField.textComponent.fontSize = fontSize;

        inputField.onValueChanged.RemoveAllListeners();
        inputField.onEndEdit.RemoveAllListeners();
        inputField.onEndEdit.AddListener(value => config.Value = value);

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return inputField;
    }
}
