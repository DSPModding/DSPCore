#nullable disable
using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;
using static DSPCore.UiStyle;

namespace DSPCore;

// UiCheckBox modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiCheckBox.cs
/// <summary>
/// 勾选框控件。
/// Checkbox control with optional ConfigEntry or OptionEntry two-way binding.
/// </summary>
public class UiCheckBox : MonoBehaviour {
    public RectTransform rectTrans;
    public UIButton uiButton;
    public Image boxImage;
    public Image checkImage;
    public Text labelText;
    public event Action OnChecked;
    private bool _checked;

    private static GameObject _baseObject;

    private static readonly Color BoxColor = new(1f, 1f, 1f, 100f / 255f);
    private static readonly Color CheckColor = new(1f, 1f, 1f, 1f);
    private static readonly Color TextColor = new(178f / 255f, 178f / 255f, 178f / 255f, 168f / 255f);

    public static void InitBaseObject() {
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

    protected void OnDestroy() {
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        if (_option != null && _optionChanged != null) _option.Changed -= _optionChanged;
    }

    public static UiCheckBox CreateCheckBox(float x, float y, RectTransform parent, ConfigEntry<bool> config,
        string label = "", int fontSize = 15) {
        return CreateCheckBox(x, y, parent, config.Value, label, fontSize).WithConfigEntry(config);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式布尔配置项的勾选框。
    /// Creates a checkbox two-way bound to a reactive DSPCore boolean option entry.
    /// </summary>
    public static UiCheckBox CreateCheckBox(float x, float y, RectTransform parent, OptionEntry<bool> option,
        string label = "", int fontSize = 15, Action<bool> onChanged = null) {
        return CreateCheckBox(x, y, parent, option.Value, label, fontSize).WithOptionEntry(option, onChanged);
    }

    public static UiCheckBox CreateCheckBox(float x, float y, RectTransform parent, bool check, string label = "",
        int fontSize = 15) {
        return CreateCheckBox(x, y, parent, fontSize).WithCheck(check).WithLabelText(label);
    }

    public static UiCheckBox CreateCheckBox(float x, float y, RectTransform parent, int fontSize = 15) {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-check-box";
        go.SetActive(true);
        var cb = go.AddComponent<UiCheckBox>();
        var rect = NormalizeRectWithMidLeft(cb, x, y, parent);

        cb.rectTrans = rect;
        cb.uiButton = go.GetComponent<UIButton>();
        cb.boxImage = go.transform.GetComponent<Image>();
        cb.checkImage = go.transform.Find("checked")?.GetComponent<Image>();
        NormalizeRectWithTopLeft(cb.checkImage, 0f, 0f);

        var child = go.transform.Find("text");
        if (child != null) {
            cb.labelText = child.GetComponent<Text>();
            if (cb.labelText) {
                cb.labelText.text = "";
                cb.labelText.fontSize = fontSize;
                cb.UpdateLabelTextWidth();
            }
        }

        cb.uiButton.onClick += cb.OnClick;
        return cb;
    }

    private void UpdateLabelTextWidth() {
        if (labelText)
            labelText.rectTransform.sizeDelta =
                new(labelText.preferredWidth, labelText.rectTransform.sizeDelta.y);
    }

    public bool Checked {
        get => _checked;
        set {
            _checked = value;
            checkImage.enabled = value;
        }
    }

    public void SetLabelText(string val) {
        if (labelText != null) {
            labelText.text = val.Translate();
            UpdateLabelTextWidth();
        }
    }

    public void SetEnable(bool on) {
        if (uiButton) uiButton.enabled = on;
        if (on) {
            if (boxImage) boxImage.color = BoxColor;
            if (checkImage) checkImage.color = CheckColor;
            if (labelText) labelText.color = TextColor;
        } else {
            if (boxImage) boxImage.color = MultiplyRgb(BoxColor, 0.5f);
            if (checkImage) checkImage.color = MultiplyRgb(CheckColor, 0.5f);
            if (labelText) labelText.color = MultiplyRgb(TextColor, 0.5f);
        }
    }

    private EventHandler _configChanged;
    private Action _checkedChanged;
    private ConfigEntry<bool> _config;
    private OptionEntry<bool> _option;
    private Action<bool> _optionChanged;

    public void SetConfigEntry(ConfigEntry<bool> config) {
        UnbindAll();
        _config = config;
        Checked = config.Value;
        _checkedChanged = () => config.Value = Checked;
        OnChecked += _checkedChanged;
        _configChanged = (_, _) => Checked = config.Value;
        config.SettingChanged += _configChanged;
    }

    /// <summary>
    /// 将勾选框双向绑定到 DSPCore 响应式布尔配置项，并在控件销毁时自动退订。
    /// Two-way binds this checkbox to a DSPCore reactive boolean option entry and unsubscribes on destroy.
    /// </summary>
    public void SetOptionEntry(OptionEntry<bool> option, Action<bool> onChanged = null) {
        UnbindAll();
        if (option == null) return;
        _option = option;
        Checked = option.Value;
        _checkedChanged = () => option.Value = Checked;
        OnChecked += _checkedChanged;
        _optionChanged = value => {
            Checked = value;
            onChanged?.Invoke(value);
        };
        option.Changed += _optionChanged;
    }

    private void UnbindAll() {
        if (_checkedChanged != null) {
            OnChecked -= _checkedChanged;
            _checkedChanged = null;
        }
        if (_config != null && _configChanged != null) {
            _config.SettingChanged -= _configChanged;
            _config = null;
            _configChanged = null;
        }
        if (_option != null && _optionChanged != null) {
            _option.Changed -= _optionChanged;
            _option = null;
            _optionChanged = null;
        }
    }

    public UiCheckBox WithLabelText(string val) {
        SetLabelText(val);
        return this;
    }

    public UiCheckBox WithCheck(bool check) {
        Checked = check;
        return this;
    }

    public UiCheckBox WithSmallerBox(float boxSize = 20f) {
        var oldWidth = rectTrans.sizeDelta.x;
        rectTrans.sizeDelta = new(boxSize, boxSize);
        checkImage.rectTransform.sizeDelta = new(boxSize, boxSize);
        labelText.rectTransform.sizeDelta = new(labelText.rectTransform.sizeDelta.x, boxSize);
        labelText.rectTransform.localPosition =
            new(labelText.rectTransform.localPosition.x + boxSize - oldWidth,
                labelText.rectTransform.localPosition.y, labelText.rectTransform.localPosition.z);
        return this;
    }

    public UiCheckBox WithEnable(bool on) {
        SetEnable(on);
        return this;
    }

    public UiCheckBox WithConfigEntry(ConfigEntry<bool> config) {
        SetConfigEntry(config);
        return this;
    }

    /// <summary>
    /// 链式绑定到 DSPCore 响应式布尔配置项。
    /// Fluently two-way binds this checkbox to a DSPCore reactive boolean option entry.
    /// </summary>
    public UiCheckBox WithOptionEntry(OptionEntry<bool> option, Action<bool> onChanged = null) {
        SetOptionEntry(option, onChanged);
        return this;
    }

    public void OnClick(int obj) {
        _checked = !_checked;
        checkImage.enabled = _checked;
        OnChecked?.Invoke();
    }

    public float Width => rectTrans.sizeDelta.x + labelText.rectTransform.sizeDelta.x;
    public float Height => Math.Max(rectTrans.sizeDelta.y, labelText.rectTransform.sizeDelta.y);
}
