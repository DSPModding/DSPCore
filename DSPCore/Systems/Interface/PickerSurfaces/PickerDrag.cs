using UnityEngine;
using UnityEngine.EventSystems;

namespace DSPCore;

internal sealed class PickerDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    private RectTransform root = null!;
    private Vector2 originalPosition;
    private bool dragging;

    internal static void Attach(RectTransform root, PickerHandle handle)
    {
        var drag = root.GetComponent<PickerDrag>() ?? root.gameObject.AddComponent<PickerDrag>();
        drag.root = root;
        drag.originalPosition = root.anchoredPosition;
        drag.dragging = false;
        drag.enabled = true;
        handle.OnRelease = drag.Detach;
    }

    private void Detach()
    {
        if (this == null) return;
        enabled = false;
        if (dragging && root != null) root.anchoredPosition = originalPosition;
        dragging = false;
    }

    public void OnBeginDrag(PointerEventData data)
    {
        dragging = data.button == PointerEventData.InputButton.Left;
        if (dragging) data.eligibleForClick = false;
    }

    public void OnDrag(PointerEventData data)
    {
        if (!dragging || !(root.parent is RectTransform parent)) return;
        var camera = data.pressEventCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, data.position, camera, out var current) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, data.position - data.delta, camera, out var previous))
            root.anchoredPosition += current - previous;
    }
}
