#nullable disable
using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;
using static DSPCore.UiPageLayout;

namespace DSPCore;

// UiCheckBox modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiCheckBox.cs
/// <summary>
/// 勾选框控件。
/// Checkbox control with optional ConfigEntry or OptionEntry two-way binding.
/// </summary>
public class UiCheckBox : MonoBehaviour {
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>处理点击和提示的原版按钮。Gets the vanilla button handling clicks and tooltips.</summary>
    public UIButton UiButton { get; internal set; }
    /// <summary>勾选框底图。Gets the checkbox background.</summary>
    public Image BoxImage { get; internal set; }
    /// <summary>表示选中状态的勾号图像。Gets the check mark image.</summary>
    public Image CheckImage { get; internal set; }
    /// <summary>显示当前标签的文本组件。Gets the text component displaying the label.</summary>
    public Text LabelText { get; internal set; }
    /// <summary>用户点击后报告当前勾选状态。Reports the resulting checked state after a user click.</summary>
    public event Action<bool> OnChecked;
    private bool _checked;
    private int _syncDepth;

    private static GameObject _baseObject;

    private static readonly Color BoxColor = new(1f, 1f, 1f, 100f / 255f);
    private static readonly Color CheckColor = new(1f, 1f, 1f, 1f);
    private static readonly Color TextColor = new(178f / 255f, 178f / 255f, 178f / 255f, 168f / 255f);

    internal static void InitBaseObject() {
        if (_baseObject) return;
        var go = Instantiate(UIRoot.instance.uiGame.buildMenu.uxFacilityCheck.gameObject);
        go.name = "dspcore-check-box";
        go.SetActive(false);
        var comp = go.transform.Find("text");
        if (comp) {
            var txt = comp.GetComponent<Text>();
            if (txt) txt.text = "";
            var localizer = comp.GetComponent<Localizer>();
            if (localizer) DestroyImmediate(localizer);
        }
        _baseObject = go;
    }

    /// <summary>销毁时解除配置订阅。Removes configuration subscriptions on destruction.</summary>
    protected void OnDestroy() {
        UnbindAll();
    }

    /// <summary>在指定位置创建勾选框。Creates a checkbox at the given position.</summary>
    public static UiCheckBox CreateCheckBox(RectTransform parent, float x, float y, ConfigEntry<bool> config,
        string label = "", int fontSize = 15) {
        if (config == null) return CreateCheckBox(parent, x, y, false, label, fontSize).BindConfig(null);
        return CreateCheckBox(parent, x, y, config.Value, label, fontSize).BindConfig(config);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式布尔配置项的勾选框。
    /// Creates a checkbox two-way bound to a reactive DSPCore boolean option entry.
    /// </summary>
    public static UiCheckBox CreateCheckBox(RectTransform parent, float x, float y, OptionEntry<bool> option,
        string label = "", Action<bool> onChanged = null, int fontSize = 15) {
        if (option == null) return CreateCheckBox(parent, x, y, false, label, fontSize).BindOption(null, onChanged);
        return CreateCheckBox(parent, x, y, option.Value, label, fontSize).BindOption(option, onChanged);
    }

    /// <summary>在指定位置创建勾选框。Creates a checkbox at the given position.</summary>
    public static UiCheckBox CreateCheckBox(RectTransform parent, float x, float y, bool check, string label = "",
        int fontSize = 15) {
        return CreateCheckBox(parent, x, y, fontSize).WithCheck(check).WithLabelText(label);
    }

    /// <summary>在指定位置创建勾选框。Creates a checkbox at the given position.</summary>
    public static UiCheckBox CreateCheckBox(RectTransform parent, float x, float y, int fontSize = 15) {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-check-box";
        go.SetActive(true);
        var cb = go.AddComponent<UiCheckBox>();
        var rect = NormalizeRectWithMidLeft(cb, x, y, parent);

        cb.RectTrans = rect;
        cb.UiButton = go.GetComponent<UIButton>();
        cb.BoxImage = go.transform.GetComponent<Image>();
        cb.CheckImage = go.transform.Find("checked")?.GetComponent<Image>();
        NormalizeRectWithTopLeft(cb.CheckImage, 0f, 0f);

        var child = go.transform.Find("text");
        if (child != null) {
            cb.LabelText = child.GetComponent<Text>();
            if (cb.LabelText) {
                cb.LabelText.text = "";
                cb.LabelText.fontSize = fontSize;
                cb.UpdateLabelTextWidth();
            }
        }

        cb.UiButton.onClick += cb.OnClick;
        return cb;
    }

    private void UpdateLabelTextWidth() {
        if (LabelText)
            LabelText.rectTransform.sizeDelta =
                new(LabelText.preferredWidth, LabelText.rectTransform.sizeDelta.y);
    }

    /// <summary>读取或写入勾选状态，写入会同步绑定的配置。Gets or sets the checked state and synchronizes the bound setting.</summary>
    public bool Checked {
        get => _checked;
        set {
            bool changed = _checked != value;
            _checked = value;
            if (CheckImage != null) CheckImage.enabled = value;
            if (changed && _syncDepth == 0) SyncBoundValue();
        }
    }

    /// <summary>设置控件的标签文本。Sets the control label.</summary>
    internal void SetLabelText(string val) {
        if (LabelText != null) {
            UiControlLocalization.SetLabel(LabelText, val, UpdateLabelTextWidth);
        }
    }

    /// <summary>设置控件能否交互。Sets whether the control accepts input.</summary>
    internal void SetEnable(bool on) {
        if (UiButton) UiButton.enabled = on;
        if (on) {
            if (BoxImage) BoxImage.color = BoxColor;
            if (CheckImage) CheckImage.color = CheckColor;
            if (LabelText) LabelText.color = TextColor;
        } else {
            if (BoxImage) BoxImage.color = MultiplyRgb(BoxColor, 0.5f);
            if (CheckImage) CheckImage.color = MultiplyRgb(CheckColor, 0.5f);
            if (LabelText) LabelText.color = MultiplyRgb(TextColor, 0.5f);
        }
    }

    private EventHandler _configChanged;
    private ConfigEntry<bool> _config;
    private OptionEntry<bool> _option;
    private Action<bool> _optionChanged;

    /// <summary>双向绑定配置项，传空值解除原绑定。Binds a configuration entry in both directions or unbinds it when null.</summary>
    internal void SetConfigEntry(ConfigEntry<bool> config) {
        UnbindAll();
        if (config == null) return;
        _config = config;
        RunSync(() => Checked = config.Value);
        _configChanged = (_, _) => {
            if (_config != config) return;
            RunSync(() => Checked = config.Value);
        };
        config.SettingChanged += _configChanged;
    }

    /// <summary>
    /// 将勾选框双向绑定到 DSPCore 响应式布尔配置项，并在控件销毁时自动退订。
    /// Two-way binds this checkbox to a DSPCore reactive boolean option entry and unsubscribes on destroy.
    /// </summary>
    internal void SetOptionEntry(OptionEntry<bool> option, Action<bool> onChanged = null) {
        UnbindAll();
        if (option == null) return;
        _option = option;
        RunSync(() => Checked = option.Value);
        _optionChanged = value => {
            if (_option != option) return;
            RunSync(() => Checked = value);
            onChanged?.Invoke(value);
        };
        option.Changed += _optionChanged;
    }

    /// <summary>解除当前配置绑定并停止接收变更。Releases the current binding and stops receiving changes.</summary>
    public void Unbind() => UnbindAll();

    private void UnbindAll() {
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        _config = null;
        _configChanged = null;
        if (_option != null && _optionChanged != null) _option.Changed -= _optionChanged;
        _option = null;
        _optionChanged = null;
    }

    private void SyncBoundValue() {
        if (_config != null) {
            var config = _config;
            RunSync(() => config.Value = _checked);
        } else if (_option != null) {
            var option = _option;
            RunSync(() => option.Value = _checked);
        }
    }

    private void RunSync(Action action) {
        _syncDepth++;
        try {
            action();
        } finally {
            _syncDepth--;
        }
    }

    /// <summary>设置标签并返回当前控件。Sets the label and returns this control.</summary>
    public UiCheckBox WithLabelText(string val) {
        SetLabelText(val);
        return this;
    }

    /// <summary>设置勾选状态并返回当前控件。Sets the checked state and returns this control.</summary>
    public UiCheckBox WithCheck(bool check) {
        Checked = check;
        return this;
    }

    /// <summary>调整勾选框大小并移动文字。Resizes the checkbox and repositions the label.</summary>
    public UiCheckBox WithSmallerBox(float boxSize = 20f) {
        var oldWidth = RectTrans.sizeDelta.x;
        RectTrans.sizeDelta = new(boxSize, boxSize);
        CheckImage.rectTransform.sizeDelta = new(boxSize, boxSize);
        LabelText.rectTransform.sizeDelta = new(LabelText.rectTransform.sizeDelta.x, boxSize);
        LabelText.rectTransform.localPosition =
            new(LabelText.rectTransform.localPosition.x + boxSize - oldWidth,
                LabelText.rectTransform.localPosition.y, LabelText.rectTransform.localPosition.z);
        return this;
    }

    /// <summary>设置控件能否交互并返回当前控件。Configures interaction and returns this control.</summary>
    public UiCheckBox WithEnable(bool on) {
        SetEnable(on);
        return this;
    }

    /// <summary>绑定配置项并返回当前控件。Binds a configuration entry and returns this control.</summary>
    public UiCheckBox BindConfig(ConfigEntry<bool> config) {
        SetConfigEntry(config);
        return this;
    }

    /// <summary>
    /// 链式绑定到 DSPCore 响应式布尔配置项。
    /// Fluently two-way binds this checkbox to a DSPCore reactive boolean option entry.
    /// </summary>
    public UiCheckBox BindOption(OptionEntry<bool> option, Action<bool> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    private void OnClick(int obj) {
        Checked = !Checked;
        OnChecked?.Invoke(Checked);
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => RectTrans.sizeDelta.x + (LabelText != null ? LabelText.rectTransform.sizeDelta.x : 0f);
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => LabelText != null ? Math.Max(RectTrans.sizeDelta.y, LabelText.rectTransform.sizeDelta.y) : RectTrans.sizeDelta.y;
}
