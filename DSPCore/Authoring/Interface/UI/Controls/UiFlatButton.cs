#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 轻量文本按钮控件。
/// Lightweight flat text button control.
/// </summary>
public class UiFlatButton : MonoBehaviour {
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>处理点击和提示的原版按钮。Gets the vanilla button handling clicks and tooltips.</summary>
    public UIButton UiButton { get; internal set; }
    /// <summary>显示当前标签的文本组件。Gets the text component displaying the label.</summary>
    public Text LabelText { get; internal set; }

    /// <summary>用户左键点击时触发。Raised on a left click.</summary>
    public event Action OnClick;

    private static GameObject _baseObject;

    internal static void InitBaseObject() {
        if (_baseObject) return;
        var panel = UIRoot.instance.uiGame.dysonEditor.controlPanel.hierarchy.layerPanel;
        var go = Instantiate(panel.layerButtons[0].gameObject);
        go.SetActive(false);
        var btn = go.GetComponent<UIButton>();
        btn.gameObject.name = "dspcore-flat-button";
        btn.highlighted = false;
        var img = btn.GetComponent<Image>();
        if (img != null) {
            img.sprite = panel.buttonDefaultSprite;
            img.color = new(img.color.r, img.color.g, img.color.b, 13f / 255f);
        }

        img = btn.gameObject.transform.Find("frame")?.GetComponent<Image>();
        if (img != null) {
            img.color = new(img.color.r, img.color.g, img.color.b, 0f);
        }

        btn.button.onClick.RemoveAllListeners();
        _baseObject = go;
    }

    /// <summary>
    /// 创建带可选文本的轻量扁平按钮。
    /// Creates a lightweight flat button with an optional label.
    /// </summary>
    public static UiFlatButton CreateFlatButton(float x, float y, RectTransform parent, string label = "",
        int fontSize = 15, Action onClick = null) {
        return CreateFlatButton(x, y, parent, fontSize, onClick).WithLabelText(label);
    }

    /// <summary>
    /// 创建指定字号的无初始文本轻量扁平按钮。
    /// Creates a lightweight flat button with an explicit font size and no initial label.
    /// </summary>
    public static UiFlatButton CreateFlatButton(float x, float y, RectTransform parent, int fontSize,
        Action onClick = null) {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-flat-button";
        go.SetActive(true);
        var cb = go.AddComponent<UiFlatButton>();
        var rect = NormalizeRectWithMidLeft(cb, x, y, parent);

        cb.RectTrans = rect;
        cb.UiButton = go.GetComponent<UIButton>();

        cb.LabelText = go.transform.Find("Text")?.GetComponent<Text>();
        if (cb.LabelText != null) {
            cb.LabelText.fontSize = Math.Max(15, fontSize);
        }
        cb.OnClick += onClick;
        cb.UiButton.onClick += _ => cb.OnClick?.Invoke();
        return cb;
    }

    /// <summary>设置控件的标签文本。Sets the control label.</summary>
    public void SetLabelText(string val) {
        if (LabelText != null) {
            LabelText.text = val.Translate();
        }
    }

    /// <summary>设置标签并返回当前控件。Sets the label and returns this control.</summary>
    public UiFlatButton WithLabelText(string val) {
        SetLabelText(val);
        return this;
    }

    /// <summary>设置控件尺寸并返回当前控件。Sets the dimensions and returns this control.</summary>
    public UiFlatButton WithSize(float width, float height) {
        RectTrans.sizeDelta = new(width, height);
        return this;
    }

    /// <summary>设置悬停提示和显示延时。Sets the hover tooltip and its delay.</summary>
    public UiFlatButton WithTip(string tip, float delay = 1f) {
        UiButton.tips.type = UIButton.ItemTipType.Other;
        UiButton.tips.topLevel = true;
        UiButton.tips.tipTitle = tip;
        UiButton.tips.tipText = null;
        UiButton.tips.delay = delay;
        UiButton.tips.corner = 2;
        UiButton.UpdateTip();
        return this;
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => RectTrans.sizeDelta.x + (LabelText != null ? LabelText.rectTransform.sizeDelta.x : 0f);
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => LabelText != null ? Math.Max(RectTrans.sizeDelta.y, LabelText.rectTransform.sizeDelta.y) : RectTrans.sizeDelta.y;
}
