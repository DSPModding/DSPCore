#nullable disable
using UnityEngine;
using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;
using static DSPCore.UiPageLayout;

namespace DSPCore;

/// <summary>显示原型图标和数量的可选按钮。A selectable button showing a proto icon and count.</summary>
public class UiImageButton : MonoBehaviour {
    private const float ProtoTipDelay = 0.4f;
    private const int ProtoTipAnchor = 7;
    private static readonly Vector2 ProtoTipOffset = new(15f, -50f);
    private static GameObject _baseObject;
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>处理点击和提示的原版按钮。Gets the vanilla button handling clicks and tooltips.</summary>
    public UIButton UiButton { get; internal set; }
    /// <summary>获取按钮底图。Gets the button background.</summary>
    public Image BackgroundImage { get; internal set; }
    /// <summary>获取显示原型图标的图像。Gets the image displaying the proto icon.</summary>
    public Image SpriteImage { get; internal set; }
    /// <summary>获取右下角的数量文本。Gets the count label in the lower right corner.</summary>
    public Text CountText { get; internal set; }
    //背景图在不同状态下的颜色
    private static Color normalColor = Color.clear;
    private static Color mouseOverColor;
    private static Color pressColor;
    private static Color selectedColor = new(1f, 0.9f, 0.2f, 0.2f);
    //是否选中与按钮组
    internal UiImageButtonGroup Group;
    private bool _selected = false;
    private bool _deselectOnHover = false;
    /// <summary>用户左键点击时触发。Raised on a left click.</summary>
    public event Action OnClick;
    /// <summary>用户右键点击时触发。Raised on a right click.</summary>
    public event Action OnRightClick;
    /// <summary>鼠标悬停导致取消选中时触发。Raised when hovering clears selection.</summary>
    public event Action OnDeselect;
    /// <summary>读取或更改选中状态，并通知所属按钮组。Gets or changes selection and notifies the button group.</summary>
    public bool Selected {
        get => _selected;
        set {
            _selected = value;
            BackgroundImage.color = _selected ? selectedColor : normalColor;
            // 通知按钮组
            if (Group != null && _selected) {
                Group.OnButtonSelected(this);
            }
        }
    }
    //配方与图片
    private Proto _proto = null;
    /// <summary>设置或获取用于显示图标与提示的原型。Gets or sets the proto used for the icon and tooltip.</summary>
    public Proto Proto {
        get => _proto;
        set {
            if (value is ItemProto item) {
                _proto = value;
                Sprite sprite = item.iconSprite;
                SpriteImage.sprite = sprite;
            } else if (value is RecipeProto recipe) {
                _proto = value;
                Sprite sprite = recipe.iconSprite;
                SpriteImage.sprite = sprite;
            } else if (value is TechProto tech) {
                _proto = value;
                Sprite sprite = tech.iconSprite;
                SpriteImage.sprite = sprite;
            } else {
                _proto = null;
                SpriteImage.sprite = null;
            }
            ApplyProtoTip();
        }
    }
    /// <summary>获取当前原型编号，未绑定时为零。Gets the current proto ID or zero when unbound.</summary>
    public int ProtoID => _proto?.ID ?? 0;

    internal static void InitBaseObject() {
        if (_baseObject) return;

        // 使用tankWindow中的颜色作为鼠标悬停效果的颜色
        var tankWindow = UIRoot.instance.uiGame.tankWindow;
        mouseOverColor = tankWindow.closeMouseOverColor;
        pressColor = tankWindow.closePressColor;
        // normalColor = tankWindow.closeNormalColor;

        // 创建一个新的GameObject
        _baseObject = new("dspcore-image-button-base");
        _baseObject.AddComponent<RectTransform>();

        // 添加UIButton用于添加点击事件
        var uiButton = _baseObject.AddComponent<UIButton>();
        _baseObject.AddComponent<Button>();
        uiButton.Init();// 初始化以绑定uiButton和button

        // 创建背景图片子对象
        var backgroundObj = new GameObject("backgroundImage");
        backgroundObj.transform.SetParent(_baseObject.transform, false);
        var backgroundRect = backgroundObj.AddComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.sizeDelta = Vector2.zero;
        backgroundRect.anchoredPosition = Vector2.zero;
        var backgroundImage = backgroundObj.AddComponent<Image>();
        backgroundImage.color = normalColor;
        backgroundImage.raycastTarget = false;// 确保背景不拦截射线检测

        // 创建精灵图片子对象
        var spriteObj = new GameObject("spriteImage");
        spriteObj.transform.SetParent(_baseObject.transform, false);
        var spriteRect = spriteObj.AddComponent<RectTransform>();
        spriteRect.anchorMin = Vector2.zero;
        spriteRect.anchorMax = Vector2.one;
        spriteRect.sizeDelta = Vector2.zero;
        spriteRect.anchoredPosition = Vector2.zero;
        var spriteImage = spriteObj.AddComponent<Image>();
        spriteImage.color = Color.white;

        // 直接复用 AddText 的文本来源，保持亮度、材质和描边表现一致
        var countText = Instantiate(UIRoot.instance.uiGame.assemblerWindow.stateText, _baseObject.transform, false);
        var countObj = countText.gameObject;
        countObj.name = "countText";
        var countRect = countText.rectTransform;
        countRect.anchorMin = new Vector2(1f, 0f);
        countRect.anchorMax = new Vector2(1f, 0f);
        countRect.pivot = new Vector2(1f, 0f);
        countRect.anchoredPosition = new Vector2(4f, -8f);
        countRect.sizeDelta = new Vector2(36f, 16f);
        countText.raycastTarget = false;
        countText.alignment = TextAnchor.LowerRight;
        countText.horizontalOverflow = HorizontalWrapMode.Overflow;
        countText.verticalOverflow = VerticalWrapMode.Overflow;
        countText.resizeTextForBestFit = false;
        countText.fontSize = 12;
        countText.color = Blue;
        countText.text = string.Empty;
        countObj.SetActive(false);

        // 设置过渡效果
        uiButton.transitions = new UIButton.Transition[1];
        uiButton.transitions[0] = new UIButton.Transition();
        uiButton.transitions[0].target = spriteImage;
        uiButton.transitions[0].normalColor = normalColor;
        uiButton.transitions[0].mouseoverColor = mouseOverColor;
        uiButton.transitions[0].pressedColor = pressColor;
        // 设置过渡效果的大小变化（避免大小变化导致的问题）
        uiButton.transitions[0].highlightSizeMultiplier = 1.0f;
        uiButton.transitions[0].mouseoverSize = 1.0f;
        uiButton.transitions[0].pressedSize = 1.0f;

        _baseObject.SetActive(false);
    }

    /// <summary>创建显示原型图标及提示的按钮。Creates a button with a proto icon and tooltip.</summary>
    public static UiImageButton CreateImageButton(float x, float y, RectTransform parent,
        Proto proto, float width = 40f, float height = 40f,
        string tipTitle = "", string tipContent = "") {
        InitBaseObject();
        var go = Instantiate(_baseObject, parent, false);
        go.name = "dspcore-image-button";
        go.SetActive(true);

        var ibtn = go.AddComponent<UiImageButton>();
        var rect = NormalizeRectWithMidLeft(ibtn, x, y, parent, height);

        ibtn.RectTrans = rect;
        ibtn.UiButton = go.GetComponent<UIButton>();
        ibtn.UiButton.onClick += _ => ibtn.OnClick?.Invoke();
        ibtn.UiButton.onRightClick += _ => ibtn.OnRightClick?.Invoke();
        ibtn.BackgroundImage = go.transform.Find("backgroundImage").GetComponent<Image>();
        ibtn.SpriteImage = go.transform.Find("spriteImage").GetComponent<Image>();
        ibtn.CountText = go.transform.Find("countText").GetComponent<Text>();

        // 添加EventTrigger监听鼠标进入事件
        var eventTrigger = go.AddComponent<EventTrigger>();
        var pointerEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        pointerEnter.callback.AddListener(_ => {
            if (ibtn._deselectOnHover && ibtn.Selected) {
                ibtn.Selected = false;
                ibtn.OnDeselect?.Invoke();
            }
        });
        eventTrigger.triggers.Add(pointerEnter);

        rect.sizeDelta = new(width, height);
        ibtn.Proto = proto;

        //添加按钮悬浮提示
        bool isItemOrRecipeProto = proto is ItemProto or RecipeProto;
        if (!isItemOrRecipeProto && (!string.IsNullOrEmpty(tipTitle) || !string.IsNullOrEmpty(tipContent))) {
            ibtn.UiButton.tips.type = UIButton.ItemTipType.Other;
            ibtn.UiButton.tips.itemId = 0;
            ibtn.UiButton.tips.topLevel = true;
            ibtn.UiButton.tips.delay = 1f;
            ibtn.UiButton.tips.corner = 2;
            ibtn.UiButton.tips.tipTitle = tipTitle;
            ibtn.UiButton.tips.tipText = tipContent;
            ibtn.UiButton.UpdateTip();
        }

        return ibtn;
    }

    /// <summary>添加左右键点击监听。Subscribes to left and right clicks.</summary>
    public UiImageButton WithClickEvent(Action onLeftClick, Action onRightClick) {
        OnClick += onLeftClick;
        OnRightClick += onRightClick;
        return this;
    }

    /// <summary>设置控件尺寸并返回当前控件。Sets the dimensions and returns this control.</summary>
    public UiImageButton WithSize(float width, float height) {
        RectTrans.sizeDelta = new(width, height);
        return this;
    }

    /// <summary>设置悬停提示和显示延时。Sets the hover tooltip and its delay.</summary>
    public UiImageButton WithTip(string tip, float delay = 1f) {
        if (UiButton == null) return this;
        UiButton.tips.type = UIButton.ItemTipType.Other;
        UiButton.tips.topLevel = true;
        UiButton.tips.tipTitle = tip;
        UiButton.tips.tipText = null;
        UiButton.tips.delay = delay;
        UiButton.tips.corner = 2;
        UiButton.UpdateTip();
        return this;
    }

    private void SetCountText(string countStr) {
        if (CountText == null) {
            return;
        }
        bool visible = !string.IsNullOrEmpty(countStr);
        CountText.text = visible ? countStr : string.Empty;
        CountText.gameObject.SetActive(visible);
    }

    /// <summary>更新右下角的数量文本。Updates the count label in the lower right corner.</summary>
    public void SetCount(long count) {
        SetCountText(FormatCompact(count));
    }

    /// <summary>更新右下角的数量文本。Updates the count label in the lower right corner.</summary>
    public void SetCount(float count) {
        SetCountText(count.ToString("0.##"));
    }

    /// <summary>更新右下角的数量文本。Updates the count label in the lower right corner.</summary>
    public void SetCount(double count) {
        SetCountText(count.ToString("0.##"));
    }

    /// <summary>清空并隐藏数量标签。Clears and hides the count label.</summary>
    public void ClearCountText() {
        SetCountText(null);
    }

    /// <summary>设置数量并返回当前按钮。Sets the count and returns this button.</summary>
    public UiImageButton WithCount(long count) {
        SetCount(count);
        return this;
    }

    private void ApplyProtoTip() {
        if (UiButton == null) {
            return;
        }

        if (_proto is ItemProto itemProto) {
            UiButton.tips.type = UIButton.ItemTipType.Item;
            UiButton.tips.itemId = itemProto.ID;
            UiButton.tips.itemCount = 0;
            UiButton.tips.itemInc = 0;
            UiButton.tips.topLevel = true;
            UiButton.tips.delay = ProtoTipDelay;
            UiButton.tips.corner = ProtoTipAnchor;
            UiButton.tips.offset = ProtoTipOffset;
            UiButton.tips.tipTitle = null;
            UiButton.tips.tipText = null;
            UiButton.UpdateTip();
            return;
        }

        if (_proto is RecipeProto recipeProto) {
            UiButton.tips.type = UIButton.ItemTipType.Recipe;
            UiButton.tips.itemId = -recipeProto.ID;
            UiButton.tips.itemCount = 0;
            UiButton.tips.itemInc = 0;
            UiButton.tips.topLevel = true;
            UiButton.tips.delay = ProtoTipDelay;
            UiButton.tips.corner = ProtoTipAnchor;
            UiButton.tips.offset = ProtoTipOffset;
            UiButton.tips.tipTitle = null;
            UiButton.tips.tipText = null;
            UiButton.UpdateTip();
            return;
        }

        UiButton.tips.type = UIButton.ItemTipType.None;
        UiButton.tips.itemId = 0;
        UiButton.tips.offset = Vector2.zero;
        UiButton.tips.tipTitle = null;
        UiButton.tips.tipText = null;
        UiButton.UpdateTip();
    }

    /// <summary>设置选中状态并返回当前按钮。Sets selection and returns this button.</summary>
    public UiImageButton WithSelected(bool selected) {
        Selected = selected;
        return this;
    }

    /// <summary>更换按钮组，传空值离开原组。Switches groups or detaches from the current group when null.</summary>
    public UiImageButton WithGroup(UiImageButtonGroup group) {
        if (Group == group) return this;
        Group?.RemoveButton(this);
        group?.AddButton(this);
        return this;
    }

    private void OnDestroy() => Group?.RemoveButton(this);

    /// <summary>设置鼠标移入时是否取消选中。Configures whether hovering clears selection.</summary>
    public UiImageButton WithDeselectOnHover(bool enable = true) {
        _deselectOnHover = enable;
        return this;
    }

    /// <summary>获取控件宽度。Gets the control width.</summary>
    public float Width => RectTrans.sizeDelta.x;
    /// <summary>获取控件高度。Gets the control height.</summary>
    public float Height => RectTrans.sizeDelta.y;
}
