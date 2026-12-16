#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// DSPCore UI 文字的语义色板枚举，用于防止普通文本直接传入纯白触发 5x Bloom 过曝。
/// Semantic text tones for DSPCore UI to avoid HDR bloom blow-out on standard text.
/// </summary>
public enum UiTextTone
{
    /// <summary>常规正文与按钮标签。Standard body text and button labels.</summary>
    Body,

    /// <summary>页标题与卡片标题。Page titles and card titles.</summary>
    Title,

    /// <summary>空态、次要说明或弱化标签。Empty states, hints, and muted labels.</summary>
    Muted,

    /// <summary>蓝色高亮与数值计数。Blue highlights and counters.</summary>
    Accent,

    /// <summary>正向状态提示。Positive status text.</summary>
    Positive,

    /// <summary>警告、缺料或异常状态。Warning or error status text.</summary>
    Warning,

    /// <summary>金色强调状态。Gold accent status text.</summary>
    Gold
}

/// <summary>
/// DSPCore UI 文字材质模式，用于在无倍增默认材质与原版 5x HDR 发光材质之间切换。
/// Text material modes selecting between non-multiplied Unity UI material and vanilla 5x HDR glow material.
/// </summary>
public enum UiTextMaterialMode
{
    /// <summary>Unity 默认无倍增 UI 材质（material = null），杜绝 5x Bloom 过曝且完整支持 RectMask2D 裁剪。Default non-multiplied UI material with clean RectMask2D clipping.</summary>
    Default,

    /// <summary>原版 widget-text-alpha-5x（5 倍 HDR 亮度）材质，自动匹配降亮校准色板。Vanilla 5x HDR glow material paired with calibrated colors.</summary>
    VanillaGlow5x
}

/// <summary>
/// 统一应用 UI 文字材质、语义色板与 HDR 亮度校准的工具。
/// Helper for consistently applying UI text materials, semantic colors, and HDR brightness calibration.
/// </summary>
public static class UiTextStyle
{
    private static readonly Color DefaultBody = new(0xE0 / 255f, 0xE0 / 255f, 0xE0 / 255f, 0xEB / 255f);
    private static readonly Color DefaultTitle = new(0xFD / 255f, 0x96 / 255f, 0x5E / 255f, 0xF2 / 255f);
    private static readonly Color DefaultMuted = new(1f, 1f, 1f, 0.55f);
    private static readonly Color DefaultAccent = new(0x61 / 255f, 0xD8 / 255f, 1f, 0xEB / 255f);
    private static readonly Color DefaultPositive = new(0x60 / 255f, 0xC0 / 255f, 0f, 0xEB / 255f);
    private static readonly Color DefaultWarning = new(1f, 0x5D / 255f, 0x4C / 255f, 0xEB / 255f);
    private static readonly Color DefaultGold = new(0xE0 / 255f, 0xB0 / 255f, 0f, 0xEB / 255f);

    private static readonly Color GlowBody = new(0.59f, 0.59f, 0.59f, 1f);
    private static readonly Color GlowTitle = new(0.99f, 0.59f, 0.37f, 0.73f);
    private static readonly Color GlowMuted = new(0.59f, 0.59f, 0.59f, 0.71f);
    private static readonly Color GlowAccent = new(0.38f, 0.85f, 1f, 0.71f);
    private static readonly Color GlowPositive = new(0.35f, 0.72f, 0.25f, 0.75f);
    private static readonly Color GlowWarning = new(0.95f, 0.36f, 0.30f, 0.75f);
    private static readonly Color GlowGold = new(0.86f, 0.68f, 0.16f, 0.75f);

    /// <summary>
    /// 按语义色与材质模式解析校准后的颜色。
    /// Resolves the calibrated color for a semantic tone and material mode.
    /// </summary>
    public static Color ResolveColor(UiTextTone tone, UiTextMaterialMode materialMode = UiTextMaterialMode.Default)
    {
        if (materialMode == UiTextMaterialMode.VanillaGlow5x)
        {
            return tone switch
            {
                UiTextTone.Title => GlowTitle,
                UiTextTone.Muted => GlowMuted,
                UiTextTone.Accent => GlowAccent,
                UiTextTone.Positive => GlowPositive,
                UiTextTone.Warning => GlowWarning,
                UiTextTone.Gold => GlowGold,
                _ => GlowBody
            };
        }

        return tone switch
        {
            UiTextTone.Title => DefaultTitle,
            UiTextTone.Muted => DefaultMuted,
            UiTextTone.Accent => DefaultAccent,
            UiTextTone.Positive => DefaultPositive,
            UiTextTone.Warning => DefaultWarning,
            UiTextTone.Gold => DefaultGold,
            _ => DefaultBody
        };
    }

    /// <summary>
    /// 对单个 Text 同时设置材质、校准色与裁剪开关。
    /// Applies material, calibrated color, and maskable flag to a single Text component.
    /// </summary>
    public static void Apply(Text text, UiTextTone tone = UiTextTone.Body,
        UiTextMaterialMode materialMode = UiTextMaterialMode.Default)
    {
        if (text == null)
        {
            return;
        }

        text.material = materialMode == UiTextMaterialMode.VanillaGlow5x
            ? UIRoot.instance?.uiGame?.assemblerWindow?.stateText?.material
            : null;
        text.color = ResolveColor(tone, materialMode);
        text.maskable = true;
    }

    /// <summary>
    /// 对整个子树内由网格布局生成的标题与正文文本统一应用材质和亮度校准，同时保留自定义控件状态色。
    /// Applies calibrated material and color across grid-generated title and body labels in a subtree while preserving control-specific colors.
    /// </summary>
    public static void ApplyTree(RectTransform root, UiTextMaterialMode materialMode = UiTextMaterialMode.Default)
    {
        if (root == null)
        {
            return;
        }

        foreach (Text text in root.GetComponentsInChildren<Text>(true))
        {
            if (text.color == UiStyle.Orange)
            {
                Apply(text, UiTextTone.Title, materialMode);
            }
            else if (text.color == UiStyle.MutedWhite)
            {
                Apply(text, UiTextTone.Muted, materialMode);
            }
            else if (text.color == UiStyle.Blue)
            {
                Apply(text, UiTextTone.Accent, materialMode);
            }
            else if (text.color == UiStyle.White || text.name == "label" || text.name == "button-text")
            {
                Apply(text, UiTextTone.Body, materialMode);
            }
        }
    }
}
