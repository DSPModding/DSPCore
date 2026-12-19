#nullable disable
using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
///
/// </summary>
public class UiCheckButton : MonoBehaviour {
    public RectTransform rectTrans;
    public UIButton uiButton;
    public Image icon;
    public Text labelText;
    public event Action OnChecked;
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

    public static void InitBaseObject() {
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

    protected void OnDestroy() {
        UnbindAll();
    }

    public static UiCheckButton CreateCheckButton(float x, float y, RectTransform parent, ConfigEntry<bool> config,
        string label = "", int fontSize = 15) {
        if (config == null) return CreateCheckButton(x, y, parent, false, label, fontSize).WithConfigEntry(null);
        return CreateCheckButton(x, y, parent, config.Value, label, fontSize).WithConfigEntry(config);
    }

    public static UiCheckButton CreateCheckButton(float x, float y, RectTransform parent, bool check, string label = "",
        int fontSize = 15) {
        return CreateCheckButton(x, y, parent, fontSize).WithCheck(check).WithLabelText(label);
    }

    public static UiCheckButton CreateCheckButton(float x, float y, RectTransform parent, int fontSize = 15) {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-check-button";
        go.SetActive(true);
        var cb = go.AddComponent<UiCheckButton>();
        var rect = NormalizeRectWithMidLeft(cb, x, y, parent);

        cb.rectTrans = rect;
        cb.uiButton = go.GetComponent<UIButton>();

        var child = go.transform.Find("text");
        if (child != null) {
            cb.labelText = child.GetComponent<Text>();
            if (cb.labelText) {
                cb.labelText.text = "";
                cb.labelText.fontSize = fontSize;
            }
        }

        cb._iconWidth = Mathf.Min(cb._iconWidth > 0f ? cb._iconWidth : 32f, rect.sizeDelta.y);
        cb.UpdateCheckColor();
        cb.uiButton.onClick += cb.OnClick;
        cb.UpdateSize();
        return cb;
    }

    public bool Checked {
        get => _checked;
        set {
            bool changed = _checked != value;
            _checked = value;
            UpdateCheckColor();
            if (changed && _syncDepth == 0) SyncBoundValue();
        }
    }

    public void SetLabelText(string val) {
        if (labelText != null) {
            labelText.text = val.Translate();
        }
    }

    private EventHandler _configChanged;
    private ConfigEntry<bool> _config;

    public void SetConfigEntry(ConfigEntry<bool> config) {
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

    private void UnbindAll() {
        if (_config != null && _configChanged != null) _config.SettingChanged -= _configChanged;
        _config = null;
        _configChanged = null;
    }

    private void SyncBoundValue() {
        if (_config == null) return;
        var config = _config;
        RunSync(() => config.Value = _checked);
    }

    private void RunSync(Action action) {
        _syncDepth++;
        try {
            action();
        } finally {
            _syncDepth--;
        }
    }

    public UiCheckButton WithLabelText(string val) {
        SetLabelText(val);
        return this;
    }

    private void UpdateSize() {
        var width = rectTrans.sizeDelta.x;
        var height = rectTrans.sizeDelta.y;
        if (labelText != null) {
            labelText.rectTransform.localPosition = new(icon != null ? _iconWidth : 0f, 0f, 0f);
            labelText.rectTransform.sizeDelta = new(icon != null ? width - _iconWidth : width, height);
        }
        if (icon != null) {
            icon.rectTransform.sizeDelta = new(_iconWidth, _iconWidth);
            icon.rectTransform.localPosition = new(0f, -height * 0.5f, 0f);
        }
    }

    public UiCheckButton WithSize(float width, float height) {
        rectTrans.sizeDelta = new(width, height);
        if (height < _iconWidth) _iconWidth = height;
        UpdateSize();
        return this;
    }

    public UiCheckButton WithIconWidth(float width) {
        if (_iconWidth == width) return this;
        var height = rectTrans.sizeDelta.y;
        if (width > height) {
            width = height;
            if (_iconWidth == width) return this;
        }
        _iconWidth = width;
        if (icon != null) UpdateSize();
        return this;
    }

    public UiCheckButton WithIcon(Sprite sprite = null) {
        if (icon == null) {
            var iconGo = new GameObject("icon");
            var rect = iconGo.AddComponent<RectTransform>();
            (icon = iconGo.AddComponent<Image>()).sprite = sprite;
            iconGo.transform.SetParent(rectTrans);
            rect.sizeDelta = new(_iconWidth, _iconWidth);
            rect.localScale = new(1f, 1f, 1f);
            rect.anchorMax = new(0f, 1f);
            rect.anchorMin = new(0f, 1f);
            rect.pivot = new(0f, 0.5f);
            var height = rectTrans.sizeDelta.y;
            rect.localPosition = new(0f, -height * 0.5f, 0f);
            iconGo.SetActive(sprite != null);
            UpdateSize();
        } else {
            SetIcon(sprite);
        }
        return this;
    }

    public UiCheckButton WithTip(string tip, float delay = 1f) {
        uiButton.tips.type = UIButton.ItemTipType.Other;
        uiButton.tips.topLevel = true;
        uiButton.tips.tipTitle = tip;
        uiButton.tips.tipText = null;
        uiButton.tips.delay = delay;
        uiButton.tips.corner = 2;
        uiButton.UpdateTip();
        return this;
    }

    public void SetIcon(Sprite sprite = null) {
        if (icon == null) {
            if (sprite != null) WithIcon(sprite);
            return;
        }
        icon.sprite = sprite;
        icon.gameObject.SetActive(sprite != null);
    }

    public UiCheckButton WithCheck(bool check) {
        Checked = check;
        return this;
    }

    public UiCheckButton WithConfigEntry(ConfigEntry<bool> config) {
        SetConfigEntry(config);
        return this;
    }

    public void OnClick(int obj) {
        Checked = !Checked;
        OnChecked?.Invoke();
    }

    public float Width => rectTrans.sizeDelta.x;
    public float Height => labelText != null ? Math.Max(rectTrans.sizeDelta.y, labelText.rectTransform.sizeDelta.y) : rectTrans.sizeDelta.y;

    private void UpdateCheckColor() {
        if (uiButton == null) return;
        var transitions = uiButton.transitions;
        if (transitions == null || transitions.Length == 0) {
            uiButton.RefreshTransitionsImmediately();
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
        uiButton.RefreshTransitionsImmediately();
    }
}
