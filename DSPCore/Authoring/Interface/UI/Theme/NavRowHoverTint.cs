#nullable disable
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSPCore;

internal sealed class NavRowHoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image Target;
    public Color NormalColor;
    public Color HoverColor;

    public void OnPointerEnter(PointerEventData eventData) {
        if (Target != null) Target.color = HoverColor;
    }

    public void OnPointerExit(PointerEventData eventData) {
        if (Target != null) Target.color = NormalColor;
    }

    private void OnDisable() {
        if (Target != null) Target.color = NormalColor;
    }
}
