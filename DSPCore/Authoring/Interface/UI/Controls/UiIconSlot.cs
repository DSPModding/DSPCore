#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public static partial class Ui
{
    /// <summary>创建显示物品、配方或独立信号的方形槽位。Creates a square slot for an item, recipe or standalone signal.</summary>
    public static UiIconSlot IconSlot(RectTransform parent, float left, float top, Proto? proto = null,
        int? count = null, float size = 40f)
    {
        UiIconSlot.Validate(proto, count, 0);
        var slot = new UiIconSlot(parent, left, top, size);
        slot.Bind(proto, count);
        return slot;
    }

    /// <summary>创建物品槽，增产点数是整组总量。Creates an item slot with the total spray points of the stack.</summary>
    public static UiIconSlot ItemSlot(RectTransform parent, float left, float top, ItemProto? item = null,
        int? count = null, int inc = 0, float size = 40f)
    {
        UiIconSlot.Validate(item, count, inc);
        var slot = new UiIconSlot(parent, left, top, size);
        slot.SetStack(item, count, inc);
        return slot;
    }
}

/// <summary>点击时按住的修饰键，可组合使用。Modifier keys held at click time, in combination.</summary>
[Flags]
internal enum UiClickModifiers
{
    /// <summary>未按修饰键。No modifier is held.</summary>
    None = 0,
    /// <summary>按住任一 Shift 键。Either Shift key is held.</summary>
    Shift = 1,
    /// <summary>按住任一 Ctrl 键。Either Control key is held.</summary>
    Control = 2,
    /// <summary>按住任一 Alt 键。Either Alt key is held.</summary>
    Alt = 4
}

/// <summary>可重复绑定的原型图标、计数和原版提示。A reusable proto icon with a count and vanilla tooltip.</summary>
public sealed class UiIconSlot
{
    private readonly float size;
    private Text? incText;
    private UiLocalizationWatcher? watcher;
    private SignalProto? signal;

    internal UiIconSlot(RectTransform parent, float left, float top, float size)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        UiPagingValidation.RequireFinite(left, nameof(left));
        UiPagingValidation.RequireFinite(top, nameof(top));
        UiPagingValidation.RequirePositiveFinite(size, nameof(size));
        this.size = size;
        var refs = UiPagingWidgets.CreateButton(parent, "icon-slot", left, top, size, size, () => OnClick?.Invoke(Modifiers()));
        Root = refs.Root;
        Button = refs.Button.UiButton;
        Button.onRightClick += _ => OnRightClick?.Invoke(Modifiers());
        Icon = UiPagingWidgets.CreateIcon(Root, "icon", 0, 0, size);
        CountText = UiPageLayout.AddCenteredText(Root, 0, 0, size, size,
            string.Empty, 12, UiPageLayout.Blue, TextAnchor.LowerRight, "count");
        CountText.raycastTarget = false;
    }

    /// <summary>槽位根节点。The slot root.</summary>
    public RectTransform Root { get; }
    /// <summary>处理点击和提示的原版按钮。The vanilla button for clicks and tooltips.</summary>
    public UIButton Button { get; }
    /// <summary>当前图标。The current icon image.</summary>
    public Image Icon { get; }
    /// <summary>右下角数量文本。The lower-right count label.</summary>
    public Text CountText { get; }
    /// <summary>左键点击并传入当时的修饰键。Raised on a left click with its modifiers.</summary>
    public event Action<(bool Shift, bool Control, bool Alt)>? OnClick;
    /// <summary>右键点击并传入当时的修饰键。Raised on a right click with its modifiers.</summary>
    public event Action<(bool Shift, bool Control, bool Alt)>? OnRightClick;

    /// <summary>更换原型并重置旧角标，传空清除槽位。Replaces the proto and resets badges, or clears the slot for null.</summary>
    public void Bind(Proto? proto, int? count = null) => Apply(proto, count, 0);

    internal static void Validate(Proto? proto, int? count, int inc)
    {
        if (proto != null && (proto is not (ItemProto or RecipeProto or SignalProto) || proto.ID <= 0))
            throw new ArgumentException("Expected an item, recipe or signal with a positive ID.", nameof(proto));
        if (count < 0 || (proto == null && count.HasValue)) throw new ArgumentOutOfRangeException(nameof(count));
        if (inc < 0 || (inc > 0 && (proto is not ItemProto || count.GetValueOrDefault() <= 0)))
            throw new ArgumentOutOfRangeException(nameof(inc));
    }

    internal void Apply(Proto? proto, int? count, int inc)
    {
        Validate(proto, count, inc);
        Icon.sprite = proto switch
        {
            ItemProto item => item.iconSprite,
            RecipeProto recipe => recipe.iconSprite,
            SignalProto standalone => standalone.iconSprite,
            _ => null
        };
        Icon.enabled = Icon.sprite != null;
        CountText.text = count.HasValue ? UiPageLayout.FormatCompact(count.Value) : string.Empty;
        CountText.gameObject.SetActive(count.HasValue);
        if (inc > 0 || incText != null)
        {
            IncText.text = inc > 0 ? "+" + UiPageLayout.FormatCompact(inc) : string.Empty;
            IncText.gameObject.SetActive(inc > 0);
        }
        signal = proto as SignalProto;
        Button.tips = new();
        Button.tips.type = proto switch
        {
            ItemProto => UIButton.ItemTipType.Item,
            RecipeProto => UIButton.ItemTipType.Recipe,
            SignalProto => UIButton.ItemTipType.Other,
            _ => UIButton.ItemTipType.None
        };
        Button.tips.itemId = proto is RecipeProto r ? -r.ID : proto is ItemProto i ? i.ID : 0;
        Button.tips.itemCount = count ?? 0;
        Button.tips.itemInc = inc;
        Button.tips.topLevel = true;
        Button.tips.delay = 0.4f;
        Button.tips.corner = 7;
        Button.tips.offset = new Vector2(15f, -50f);
        if (proto != null && watcher == null) watcher = UiLocalizationWatcher.Attach(Root, RefreshTip);
        if (watcher != null) watcher.enabled = proto != null;
        RefreshTip();
    }

    private void RefreshTip()
    {
        if (signal != null)
        {
            string key = signal.Name ?? string.Empty;
            string title = UiControlLocalization.Translate(key);
            Button.tips.tipTitle = title == key && !string.IsNullOrEmpty(signal.name) ? signal.name : title;
        }
        Button.UpdateTip();
    }

    private static (bool Shift, bool Control, bool Alt) Modifiers()
    {
        var keys = UiClickModifiers.None;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) keys |= UiClickModifiers.Shift;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) keys |= UiClickModifiers.Control;
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) keys |= UiClickModifiers.Alt;
        return ((keys & UiClickModifiers.Shift) != 0, (keys & UiClickModifiers.Control) != 0,
            (keys & UiClickModifiers.Alt) != 0);
    }

    /// <summary>左上角增产点数，首次需要时创建。Creates the spray point badge on first use.</summary>
    public Text IncText
    {
        get
        {
            if (incText != null) return incText;
            incText = UiPageLayout.AddCenteredText(Root, 0, 0, size, size,
                string.Empty, 12, UiPageLayout.Orange, TextAnchor.UpperLeft, "spray-points");
            incText.raycastTarget = false;
            incText.gameObject.SetActive(false);
            return incText;
        }
    }

    /// <summary>更新物品、数量和增产总点数。Updates the item, count and total spray points.</summary>
    public void SetStack(ItemProto? item, int? count = null, int inc = 0) => Apply(item, count, inc);
}
