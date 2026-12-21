#nullable disable
using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiWindow modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiWindowCtl.cs
// 大部分UI来源为UXAssist，感谢@soarqin的源码以供参考！
/// <summary>提供受游戏界面生命周期管理的窗口和控件创建方法。Provides a game-managed window and helpers to create controls.</summary>
public partial class UiWindow : ManualBehaviour {
    private const int MinFontSize = 15;
    private float _maxX;
    /// <summary>记录自动调整窗口高度所需的最低位置。Tracks the bottom extent used for automatic sizing.</summary>
    protected float MaxY;

    // 固定窗口尺寸常量
    /// <summary>默认窗口宽度。Gets the default window width.</summary>
    protected const float WindowWidth = UiPageLayout.DesignWidth;
    /// <summary>默认窗口高度。Gets the default window height.</summary>
    protected const float WindowHeight = UiPageLayout.DesignHeight;

    // 布局常量
    /// <summary>标题栏高度。Gets the title bar height.</summary>
    protected const float TitleHeight = 48f;
    /// <summary>导航标签宽度。Gets the navigation tab width.</summary>
    protected const float TabWidth = 130f;
    /// <summary>导航标签高度。Gets the navigation tab height.</summary>
    protected const float TabHeight = 27f;
    /// <summary>窗口内容边距。Gets the window content margin.</summary>
    protected const float Margin = 30f;
    /// <summary>导航与内容之间的距离。Gets the gap between navigation and content.</summary>
    protected const float Spacing = 10f;
    /// <summary>左侧导航栏宽度。Gets the left navigation width.</summary>
    protected const float LeftNavWidth = 130f;
    /// <summary>窗口外边距。Gets the outer window margin.</summary>
    protected const float OuterMargin = 24f;
    /// <summary>分区间距。Gets the gap between sections.</summary>
    protected const float SectionGap = 16f;
    /// <summary>行间距。Gets the gap between rows.</summary>
    protected const float RowGap = 8f;

    /// <summary>窗口释放时通知订阅者清理资源。Notifies subscribers to release resources when the window is freed.</summary>
    public event Action OnFree;
    private static GameObject _baseObject;

    internal static void InitBaseObject() {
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

    internal ModContext Owner { get; private set; }

    internal static T InstantiateWindow<T>(string name, string title, ModContext owner) where T : UiWindow {
        if (!UIRoot.instance || !UIRoot.instance.uiGame)
            throw new InvalidOperationException("Create the window after the game UI is available.");
        InitBaseObject();
        var go = Instantiate(_baseObject, UIRoot.instance.uiGame.tankWindow.transform.parent, false);
        T win = null;
        try {
            go.name = name;
            go.SetActive(false);
            win = go.AddComponent<T>();
            if (!win) throw new InvalidOperationException($"Cannot attach {typeof(T).FullName} to the window.");
            win.Owner = owner;
            // VFInput uses the topmost UI raycast, including empty space inside a window.
            var backdrop = go.GetComponent<Graphic>();
            if (backdrop == null) {
                backdrop = go.AddComponent<Image>();
                backdrop.color = Color.clear;
            }
            backdrop.raycastTarget = true;
            var btn = go.transform.Find("panel-bg")?.gameObject.GetComponentInChildren<Button>(true);
            if (btn) btn.onClick.AddListener(win._Close);

            UiLayoutRuntime.AssignOwner(win);
            win.SetTitle(title);
            win.ApplyFixedWindowSize();
            win._Create();
            if (UiWindowManager.Initialized) {
                win._Init(win.data);
                if (!win.inited) throw new InvalidOperationException($"Window '{name}' failed to initialize.");
            }
            return win;
        } catch {
            if (win && win.created) win._Destroy();
            else if (go) Destroy(go);
            throw;
        }
    }

    /// <summary>释放窗口订阅并通知清理回调。Releases window subscriptions and notifies cleanup handlers.</summary>
    protected override void _OnFree() {
        OnFree?.Invoke();
    }

    /// <summary>尝试关闭当前窗口。Attempts to close this window.</summary>
    public virtual void TryClose() {
        _Close();
    }

    /// <summary>判断窗口是否参与功能窗口关闭流程。Indicates whether the window participates in functional window closing.</summary>
    public virtual bool IsWindowFunctional() {
        return true;
    }

    /// <summary>打开窗口并移到同级最前方。Opens this window and brings it to the front of its siblings.</summary>
    public void Open() {
        RefreshTitle();
        _Open();
        transform.SetAsLastSibling();
    }

    /// <summary>关闭窗口并保留实例。Closes this window while retaining its instance.</summary>
    public void Close() => _Close();

    internal string LayoutTitle { get; private set; } = string.Empty;
    internal bool HasLayoutSize { get; set; }
    private Text titleText;
    private int titleLanguageId = int.MinValue;
    private int titleRevision = -1;

    /// <summary>设置窗口标题或本地化键。Sets the window title or its localization key.</summary>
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

    /// <summary>更新已打开窗口的显示状态。Updates the open window's presentation.</summary>
    protected override void _OnUpdate() {
        base._OnUpdate();
        RefreshTitle();
    }

    /// <summary>恢复默认窗口尺寸并居中。Restores the default window size and centers the window.</summary>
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

    /// <summary>根据已添加控件的范围调整窗口尺寸。Sizes the window to the controls added so far.</summary>
    public void AutoFitWindowSize() {
        var trans = GetComponent<RectTransform>();
        trans.sizeDelta = new(_maxX + Margin + TabWidth + Spacing + Margin, MaxY + TitleHeight + Margin);
    }

    internal static Text CreateLabel(float x, float y, RectTransform parent, string label, int fontSize = 15,
        string objName = "label") {
        var src = UIRoot.instance.uiGame.assemblerWindow.stateText;
        var txt = Instantiate(src, parent, false);
        txt.gameObject.name = objName;
        UiControlLocalization.SetLabel(txt, label);
        txt.color = new(1f, 1f, 1f, 0.4f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.fontSize = Math.Max(MinFontSize, fontSize);
        txt.supportRichText = true;
        txt.rectTransform.sizeDelta = new(txt.preferredWidth + 8f, txt.preferredHeight + 8f);
        NormalizeRectWithMidLeft(txt.rectTransform, x, y, parent);
        return txt;
    }

    /// <summary>添加本地化标签并记录自动布局尺寸。Adds a localized label and tracks its extent for automatic sizing.</summary>
    public Text AddText(float x, float y, RectTransform parent, string label, int fontSize = 15,
        string objName = "label") {
        var text = CreateLabel(x, y, parent, label, fontSize, objName);
        _maxX = Math.Max(_maxX, x + text.rectTransform.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + text.rectTransform.sizeDelta.y);
        return text;
    }

    private static UIButton CreateTipsButton(float x, float y, RectTransform parent, string tipTitle, string tipContent,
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

    /// <summary>添加悬停提示按钮并记录尺寸。Adds a tooltip button and tracks its extent.</summary>
    public UIButton AddTipsButton(float x, float y, RectTransform parent, string tipTitle, string tipContent,
        string objName = "tips-button") {
        var tipsButton = CreateTipsButton(x, y, parent, tipTitle, tipContent, objName);
        var rect = tipsButton.transform as RectTransform;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return tipsButton;
    }

    /// <summary>添加带本地化标签和可选点击事件的按钮。Adds a button with a localized label and an optional click handler.</summary>
    public UIButton AddButton(float x, float y, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "button", Action onClick = null) {
        return AddButton(x, y, 150f, parent, text, fontSize, objName, onClick);
    }

    /// <summary>添加带本地化标签和可选点击事件的按钮。Adds a button with a localized label and an optional click handler.</summary>
    public UIButton AddButton(int xIdx, int xCount, float y, RectTransform parent, string text = "",
        int fontSize = 16,
        string objName = "button", Action onClick = null) {
        (float, float) location = GetPosition(xIdx, xCount);
        return AddButton(location.Item1, y, location.Item2, parent, text, fontSize, objName, onClick);
    }

    /// <summary>添加带本地化标签和可选点击事件的按钮。Adds a button with a localized label and an optional click handler.</summary>
    public UIButton AddButton(float x, float y, float width, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "button", Action onClick = null) {
        var panel = UIRoot.instance.uiGame.statWindow.performancePanelUI;
        var btn = Instantiate(panel.cpuActiveButton, parent, false);
        btn.gameObject.name = objName;
        var rect = NormalizeRectWithMidLeft(btn, x, y, parent);
        rect.sizeDelta = new(width, rect.sizeDelta.y);
        btn.SetText(text);
        var label = btn.transform.Find("button-text")?.GetComponent<Text>();
        if (label != null) label.fontSize = Math.Max(MinFontSize, fontSize);
        btn.CloseTip();
        btn.tips = new();
        btn.button.onClick.RemoveAllListeners();
        if (onClick != null) btn.button.onClick.AddListener(onClick.Invoke);

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return btn;
    }

    /// <summary>添加带原型图标的按钮。Adds a button with a proto icon.</summary>
    public UiImageButton AddImageButton(float x, float y, RectTransform parent, Proto proto = null,
        string objName = "image-button") {
        var btn = UiImageButton.CreateImageButton(x, y, parent, proto);
        btn.gameObject.name = objName;

        _maxX = Math.Max(_maxX, x + btn.Width);
        MaxY = Math.Max(MaxY, y + btn.Height);
        return btn;
    }

    /// <summary>添加扁平文字按钮。Adds a flat text button.</summary>
    public UiFlatButton AddFlatButton(float x, float y, RectTransform parent, string text = "", int fontSize = 15,
        string objName = "button", Action onClick = null) {
        var btn = UiFlatButton.CreateFlatButton(x, y, parent, text, Math.Max(MinFontSize, fontSize), onClick);
        btn.gameObject.name = objName;

        _maxX = Math.Max(_maxX, x + btn.Width);
        MaxY = Math.Max(MaxY, y + btn.Height);
        return btn;
    }

    /// <summary>添加绑定配置项的勾选框。Adds a checkbox bound to a configuration entry.</summary>
    public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, ConfigEntry<bool> config, string label = "",
        int fontSize = 15) {
        var cb = UiCheckBox.CreateCheckBox(x, y, parent, config, label, Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + cb.Width);
        MaxY = Math.Max(MaxY, y + cb.Height);
        return cb;
    }

    /// <summary>添加标准下拉框。Adds a standard dropdown.</summary>
    public UiComboBox AddComboBox(float x, float y, RectTransform parent, int fontSize = 15) {
        var comboBox = UiComboBox.CreateComboBox(x, y, parent).WithFontSize(Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + comboBox.Width);
        MaxY = Math.Max(MaxY, y + comboBox.Height);
        return comboBox;
    }

    /// <summary>添加角落样式的下拉框。Adds a corner-style dropdown.</summary>
    public UiCornerComboBox AddCornerComboBox(float x, float y, RectTransform parent, int fontSize = 15) {
        var comboBox = UiCornerComboBox.CreateComboBox(x, y, parent).WithFontSize(Math.Max(MinFontSize, fontSize));
        _maxX = Math.Max(_maxX, x + comboBox.Width);
        MaxY = Math.Max(MaxY, y + comboBox.Height);
        return comboBox;
    }

    #region Slider

    /// <summary>在滑条整数下标与配置值之间转换。Converts between integer slider indices and setting values.</summary>
    public class ValueMapper<T> {
        /// <summary>获取最小下标。Gets the minimum index.</summary>
        public virtual int Min => 1;
        /// <summary>获取最大下标。Gets the maximum index.</summary>
        public virtual int Max => 100;

        /// <summary>将配置值转为下标。Converts a setting value to an index.</summary>
        public virtual int ValueToIndex(T value) =>
            (int)Convert.ChangeType(value, typeof(int), CultureInfo.InvariantCulture);

        /// <summary>将下标转为配置值。Converts an index to a setting value.</summary>
        public virtual T IndexToValue(int index) =>
            (T)Convert.ChangeType(index, typeof(T), CultureInfo.InvariantCulture);

        /// <summary>生成显示配置值的标签。Formats a setting value for the label.</summary>
        public virtual string FormatValue(string format, T value) {
            return string.Format($"{{0:{format}}}", value);
        }
    }

    /// <summary>使用指定的最小和最大下标映射滑条值。Maps slider values using the specified index bounds.</summary>
    public class RangeValueMapper<T>(int min, int max) : ValueMapper<T> {
        /// <summary>获取最小下标。Gets the minimum index.</summary>
        public override int Min => min;
        /// <summary>获取最大下标。Gets the maximum index.</summary>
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

        /// <summary>获取最小下标。Gets the minimum index.</summary>
        public override int Min => 0;
        /// <summary>获取最大下标。Gets the maximum index.</summary>
        public override int Max => _values.Length - 1;

        /// <summary>将配置值转为下标。Converts a setting value to an index.</summary>
        public override int ValueToIndex(T value) {
            return Array.BinarySearch(_values, value);
        }

        /// <summary>将下标转为配置值。Converts an index to a setting value.</summary>
        public override T IndexToValue(int index) {
            return _values[index >= 0 && index < _values.Length ? index : 0];
        }
    }

    /// <summary>添加带数值标签的滑条。Adds a slider with a numeric label.</summary>
    public UiSlider AddSlider(float x, float y, RectTransform parent, float value, float minValue, float maxValue,
        string format = "G", float width = 0f) {
        var slider = UiSlider.CreateSlider(x, y, parent, value, minValue, maxValue, format, width);
        var rect = slider.RectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;
    }

    /// <summary>添加侧边数值滑条，正的文字宽度使标签右对齐。Adds a side slider whose label aligns right for a positive text width.</summary>
    public UiSideSlider AddSideSlider(float x, float y, RectTransform parent, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float textWidth = 0f) {
        var slider = UiSideSlider.CreateSlider(x, y, parent, value, minValue, maxValue, format, width, textWidth);
        var rect = slider.RectTrans;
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

    /// <summary>添加带数值标签的滑条。Adds a slider with a numeric label.</summary>
    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f) {
        var slider = UiSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, config.Value), valueMapper.Min, valueMapper.Max,
            format, width);
        slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        config.SettingChanged += SettingsChanged;
        OnFree += () => config.SettingChanged -= SettingsChanged;
        slider.OnValueChanged += value => {
            var index = Mathf.RoundToInt(value);
            config.Value = valueMapper.IndexToValue(index);
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        };

        var rect = slider.RectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        void SettingsChanged(object o, EventArgs a) {
            slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, config.Value));
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        }
    }

    /// <summary>添加侧边数值滑条，正的文字宽度使标签右对齐。Adds a side slider whose label aligns right for a positive text width.</summary>
    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f, float textWidth = 0f) {
        var slider = UiSideSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, config.Value), valueMapper.Min,
            valueMapper.Max, format, width, textWidth);
        slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        config.SettingChanged += SettingsChanged;
        OnFree += () => config.SettingChanged -= SettingsChanged;
        slider.OnValueChanged += value => {
            var index = Mathf.RoundToInt(value);
            config.Value = valueMapper.IndexToValue(index);
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        };

        var rect = slider.RectTrans;
        if (rect != null) {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        void SettingsChanged(object o, EventArgs a) {
            slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, config.Value));
            slider.SetLabelText(valueMapper.FormatValue(format, config.Value));
        }
    }

    /// <summary>添加带数值标签的滑条。Adds a slider with a numeric label.</summary>
    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f) {
        return AddSlider(x, y, parent, config, new ArrayMapper<T>(valueList), format, width);
    }

    /// <summary>添加侧边数值滑条，正的文字宽度使标签右对齐。Adds a side slider whose label aligns right for a positive text width.</summary>
    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f, float textWidth = 0f) {
        return AddSideSlider(x, y, parent, config, new ArrayMapper<T>(valueList), format, width, textWidth);
    }

    #endregion

    /// <summary>添加可编辑的文本输入框。Adds an editable text input field.</summary>
    public InputField AddInputField(float x, float y, RectTransform parent, string text = "", int fontSize = 16,
        string objName = "input", Action<string> onChanged = null,
        Action<string> onEditEnd = null) {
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
        if (onChanged != null) inputField.onValueChanged.AddListener(onChanged.Invoke);
        inputField.onEndEdit.RemoveAllListeners();
        if (onEditEnd != null) inputField.onEndEdit.AddListener(onEditEnd.Invoke);

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return inputField;
    }

    /// <summary>添加可编辑的文本输入框。Adds an editable text input field.</summary>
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
