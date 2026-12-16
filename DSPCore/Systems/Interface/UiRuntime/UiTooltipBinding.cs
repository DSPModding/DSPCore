using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DSPCore;

internal sealed class UiTooltipBinding : MonoBehaviour, IPointerEnterHandler
{
    internal UIButton Button = null!;
    internal Action<UIButton>? Refresh;
    internal bool RichTitle;

    void IPointerEnterHandler.OnPointerEnter(PointerEventData eventData)
    {
        if (Button == null || Refresh == null) return;
        try { Refresh(Button); }
        catch (Exception ex) { DspCore.Errors.ReportException(DSPCorePlugin.PluginGuid, ex); }
    }
}
