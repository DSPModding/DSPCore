#nullable disable
using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>支持布尔配置双向绑定的开关按钮。A toggle button with two-way boolean configuration binding.</summary>
public class UiCheckButton : MonoBehaviour {
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>处理点击和提示的原版按钮。Gets the vanilla button handling clicks and tooltips.</summary>
    public UIButton UiButton { get; internal set; }
    /// <summary>获取可选的按钮图标。Gets the optional button icon.</summary>
    public Image Icon { get; internal set; }
    /// <summary>显示当前标签的文本组件。Gets the text component displaying the label.</summary>
    public Text LabelText { get; internal set; }
    /// <summary>用户点击后报告当前勾选状态。Reports the resulting checked state after a user click.</summary>
    public event Action<bool> OnChecked;
    private bool _checked;
    private int _syncDepth;
    private float _iconWidth = 28f;

    private static GameObject _baseObject;

    private static Color openMouseOverColor;
    private static Color openPressColor;
    private static Color openNormalColor;
    private static Color closeMouseOverColor;
    private static Color closePressColor;
    private static Color closeNormalColor;

    internal static void InitBaseObject() {
        if (_baseObject) return;
        var tankWindow = UIRoot.instance.uiGame.tankWindow;
        openMouseOverColor = tankWindow.openMouseOverColor;
        openPressColor = tankWindow.openPressColor;
        openNormalColor = tankWindow.openNormalColor;
        closeMouseOverColor = tankWindow.closeMouseOverColor;
        closePressColor = tankWindow.closePressColor;
        closeNormalColor = tankWindow.closeNormalColor;

        var go = Instantiate(UIRoot.instance.uiGame.beltWindow.reverseButton.gameObject);
        go.name = "dspcore-check-button";
        go.SetActive(false);
        var comp = go.transform.Find("text");
        if (comp) {
            var txt = comp.GetComponent<Text>();
            if (txt) {
                txt.text = "";
                txt.alignment = TextAnchor.MiddleCenter;
                txt.rectTransform.anchorMax = new(0f, 1f);
                txt.rectTransform.anchorMin = new(0f, 1f);
                txt.rectTransform.pivot = new(0f, 1f);
                txt.rectTransform.localPosition = new(0f, 0f, 0f);
            }
            var localizer = comp.GetComponent<Localizer>();
            if (localizer) DestroyImmediate(localizer);
        }
        _baseObject = go;
    }

    /// <summary>销毁时解除配置订阅。Removes configuration subscriptions on destruction.</summary>
    protected void OnDestroy() {
        UnbindAll();
    }

    /// <summary>在指定位置创建开关按钮。Creates a toggle button at the given position.</summary>
    public static UiCheckButton CreateCheckButton(RectTransform parent, float x, float y, ConfigEntry<bool> config,
        string label = "", int fontSize = 15) {
        if (config == null) return CreateCheckButton(parent, x, y, false, label, fontSize).BindConfig(null);
        return CreateCheckButton(parent, x, y, config.Value, label, fontSize).BindConfig(config);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式布尔配置项的开关按钮。
    /// Creates a toggle button two-way bound to a reactive DSPCore boolean option entry.
    /// </summary>
    public static UiCheckButton CreateCheckButton(RectTransform parent, float x, float y, OptionEntry<bool> option,
        string label = "", Action<bool> onChanged = null, int fontSize = 15) {
        if (option == null) return CreateCheckButton(parent, x, y, false, label, fontSize).BindOption(null, onChanged);
        return CreateCheckButton(parent, x, y, option.Value, label, fontSize).BindOption(option, onChanged);
    }

    /// <summary>在指定位置创建开关按钮。Creates a toggle button at the given position.</summary>
    public static UiCheckButton CreateCheckButton(RectTransform parent, float x, float y, bool check, string label = "",
        int fontSize = 15) {
        return CreateCheckButton(parent, x, y, fontSize).WithCheck(check).WithLabelText(label);
    }

    /// <summary>在指定位置创建开关按钮。Creates a toggle button at the given position.</summary>
    public static UiCheckButton CreateCheckButton(RectTransform parent, float x, float y, int fontSize = 15) {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-check-button";
        go.SetActive(true);
        var cb = go.AddComponent<UiCheckButton>();
        var rect = NormalizeRectWithMidLeft(cb, x, y, parent);

        cb.RectTrans = rect;
        cb.UiButton = go.GetComponent<UIButton>();

        var child = go.transform.Find("text");
        if (child != null) {
            cb.LabelText = child.GetComponent<Text>();
            if (cb.LabelText) {
                cb.LabelText.text = "";
                cb.LabelText.fontSize = fontSize;
            }
        }

        cb._iconWidth = Mathf.Min(cb._iconWidth > 0f ? cb._iconWidth : 32f, rect.sizeDelta.y);
        cb.UpdateCheckColor();
        cb.UiButton.onClick += cb.OnClick;
        cb.UpdateSize();
        return cb;
    }

    /// <summary>读取或写入勾选状态，写入会同步绑定的配置。Gets or sets the checked state and synchronizes the bound setting.</summary>
    public bool Checked {
        get => _checked;
        set {
            bool changed = _checked != value;
            _checked = value;
            UpdateCheckColor();
            if (changed && _syncDepth == 0) SyncBoundValue();
        }
    }

    /// <summary>设置控件的标签文本。Sets the control label.</summary>
    internal void SetLabelText(string val) {
        if (LabelText != null) {
            UiControlLocalization.SetLabel(LabelText, val);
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
    /// 将开关按钮双向绑定到 DSPCore 响应式布尔配置项，并在控件销毁时自动退订。
    /// Two-way binds this toggle button to a DSPCore reactive boolean option entry and unsubscribes on destroy.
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
    public UiCheckButton WithLabelText(string val) {
        SetLabelText(val);
        return this;
    }

    private void UpdateSize() {
        var width = RectTrans.sizeDelta.x;
        var height = RectTrans.sizeDelta.y;
        if (LabelText != null) {
            LabelText.rectTransform.localPosition = new(Icon != null ? _iconWidth : 0f, 0f, 0f);
            LabelText.rectTransform.sizeDelta = new(Icon != null ? width - _iconWidth : width, height);
        }
        if (Icon != null) {
            Icon.rectTransform.sizeDelta = new(_iconWidth, _iconWidth);
            Icon.rectTransform.localPosition = new(0f, -height * 0.5f, 0f);
        }
    }

    /// <summary>设置控件尺寸并返回当前控件。Sets the dimensions and returns this control.</summary>
    public UiCheckButton WithSize(float width, float height) {
        RectTrans.sizeDelta = new(width, height);
        if (height < _iconWidth) _iconWidth = height;
        UpdateSize();
        return this;
    }

    /// <summary>调整图标宽度，最大为按钮高度。Sets the icon width up to the button height.</summary>
    public UiCheckButton WithIconWidth(float width) {
        if (_iconWidth == width) return this;
        var height = RectTrans.sizeDelta.y;
        if (width > height) {
            width = height;
            if (_iconWidth == width) return this;
        }
        _iconWidth = width;
        if (Icon != null) UpdateSize();
        return this;
    }

    /// <summary>设置按钮图标，传空值隐藏图标。Sets the button icon or hides it when null.</summary>
    public UiCheckButton WithIcon(Sprite sprite = null) {
        if (Icon == null) {
            var iconGo = new GameObject("icon");
            var rect = iconGo.AddComponent<RectTransform>();
            (Icon = iconGo.AddComponent<Image>()).sprite = sprite;
            iconGo.transform.SetParent(RectTrans);
            rect.sizeDelta = new(_iconWidth, _iconWidth);
            rect.localScale = new(1f, 1f, 1f);
            rect.anchorMax = new(0f, 1f);
            rect.anchorMin = new(0f, 1f);
            rect.pivot = new(0f, 0.5f);
            var height = RectTrans.sizeDelta.y;
            rect.localPosition = new(0f, -height * 0.5f, 0f);
            iconGo.SetActive(sprite != null);
            UpdateSize();
        } else {
            SetIcon(sprite);
        }
        return this;
    }

    /// <summary>设置悬停提示和显示延时。Sets the hover tooltip and its delay.</summary>
    public UiCheckButton WithTip(string tip, float delay = 1f) {
        UiButton.tips.type = UIButton.ItemTipType.Other;
        UiButton.tips.topLevel = true;
        UiButton.tips.delay = delay;
        UiButton.tips.corner = 2;
        UiControlLocalization.SetTip(UiButton, tip);
        return this;
    }

    /// <summary>更新图标，传空值隐藏图标。Updates the icon or hides it when null.</summary>
    internal void SetIcon(Sprite sprite = null) {
        if (Icon == null) {
            if (sprite != null) WithIcon(sprite);
            return;
        }
        Icon.sprite = sprite;
        Icon.gameObject.SetActive(sprite != null);
    }

    /// <summary>设置勾选状态并返回当前控件。Sets the checked state and returns this control.</summary>
    public UiCheckButton WithCheck(bool check) {
        Checked = check;
        return this;
    }

    /// <summary>绑定配置项并返回当前控件。Binds a configuration entry and returns this control.</summary>
    public UiCheckButton BindConfig(ConfigEntry<bool> config) {
        SetConfigEntry(config);
        return this;
    }

    /// <summary>
    /// 链式绑定到 DSPCore 响应式布尔配置项。
    /// Fluently two-way binds this toggle button to a DSPCore reactive boolean option entry.
    /// </summary>
    public UiCheckButton BindOption(OptionEntry<bool> option, Action<bool> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    private void OnClick(int obj) {
        Checked = !Checked;
        OnChecked?.Invoke(Checked);
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => RectTrans.sizeDelta.x;
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => LabelText != null ? Math.Max(RectTrans.sizeDelta.y, LabelText.rectTransform.sizeDelta.y) : RectTrans.sizeDelta.y;

    private void UpdateCheckColor() {
        if (UiButton == null) return;
        var transitions = UiButton.transitions;
        if (transitions == null || transitions.Length == 0) {
            UiButton.RefreshTransitionsImmediately();
            return;
        }
        if (_checked) {
            transitions[0].mouseoverColor = openMouseOverColor;
            transitions[0].pressedColor = openPressColor;
            transitions[0].normalColor = openNormalColor;
        } else {
            transitions[0].mouseoverColor = closeMouseOverColor;
            transitions[0].pressedColor = closePressColor;
            transitions[0].normalColor = new(0.6557f, 0.9145f, 1f, 0.0627f);
        }
        UiButton.RefreshTransitionsImmediately();
    }
}
