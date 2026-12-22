#nullable disable
using UnityEngine;

namespace DSPCore;

/// <summary>使用星球详情模板的角落下拉框。A corner dropdown based on the star details template.</summary>
internal sealed class UiCornerComboBox : UiComboBox {
    private static GameObject _baseObject;

    internal new static void InitBaseObject() {
        if (_baseObject) return;
        var go = Instantiate(UIRoot.instance.uiGame.starDetail.displayCombo.gameObject);
        go.name = "dspcore-corner-combo-box";
        go.SetActive(false);

        var cbctrl = go.transform.GetComponent<UIComboBox>();
        cbctrl.onSubmit.RemoveAllListeners();
        cbctrl.onItemIndexChange.RemoveAllListeners();
        cbctrl.Items.Clear();
        cbctrl.UpdateItems();
        _baseObject = go;
    }

    /// <summary>在指定位置创建下拉框。Creates a dropdown at the given position.</summary>
    internal new static UiCornerComboBox CreateComboBox(RectTransform parent, float x, float y) {
        InitBaseObject();
        var gameObject = Instantiate(_baseObject, parent, false);
        gameObject.name = "dspcore-corner-combo-box";
        gameObject.SetActive(true);
        var cb = gameObject.AddComponent<UiCornerComboBox>();
        cb.Initialize(parent, x, y);
        return cb;
    }
}
