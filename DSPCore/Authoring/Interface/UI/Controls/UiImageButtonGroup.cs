#nullable disable
using System.Collections.Generic;

namespace DSPCore;

/// <summary>管理一组图标按钮的单选或多选状态。Manages single or multiple selection across image buttons.</summary>
internal class UiImageButtonGroup(bool singleSelection = true) {
    private readonly List<UiImageButton> _buttons = new();
    // true: 单选组，false: 多选组

    /// <summary>将按钮从原组移入本组。Moves a button into this group.</summary>
    public void AddButton(UiImageButton button) {
        PruneDestroyed();
        if (button == null || button.Group == this) return;
        button.Group?.RemoveButton(button);
        button.Group = this;
        if (!_buttons.Contains(button)) _buttons.Add(button);
        if (button.Selected) OnButtonSelected(button);
    }

    /// <summary>从本组移除按钮。Removes a button from this group.</summary>
    public void RemoveButton(UiImageButton button) {
        if (button == null) {
            PruneDestroyed();
            return;
        }
        if (!_buttons.Remove(button)) return;
        if (button != null) button.Group = null;
    }

    /// <summary>在单选模式中清除其他按钮的选择。Clears other selections in single-selection mode.</summary>
    public void OnButtonSelected(UiImageButton selectedButton) {
        PruneDestroyed();
        if (selectedButton == null || !_buttons.Contains(selectedButton)) return;
        if (!singleSelection) return;
        // 单选组：取消其他按钮的选中状态
        for (int i = _buttons.Count - 1; i >= 0; i--) {
            UiImageButton button = _buttons[i];
            if (button != null && button != selectedButton && button.Selected) {
                button.Selected = false;
            }
        }
    }

    /// <summary>在多选组中切换选中状态，在单选组中选中按钮。Toggles a member in multiple-selection mode or selects it in single-selection mode.</summary>
    public void ToggleButton(UiImageButton button) {
        PruneDestroyed();
        if (button == null || !_buttons.Contains(button)) return;
        if (singleSelection) {
            if (!button.Selected) {
                // 单选组中，已选中的按钮不允许取消选中（保证至少有一个选中）
                button.Selected = true;
            }
        } else {
            // 多选组：直接切换状态
            button.Selected = !button.Selected;
        }
    }

    /// <summary>返回当前选中按钮的快照。Returns a snapshot of selected buttons.</summary>
    public List<UiImageButton> GetSelectedButtons() {
        PruneDestroyed();
        return _buttons.FindAll(b => b != null && b.Selected);
    }

    /// <summary>返回首个选中按钮，没有时返回空值。Returns the first selected button or null.</summary>
    public UiImageButton GetSelectedButton() {
        PruneDestroyed();
        return _buttons.Find(b => b != null && b.Selected);
    }

    /// <summary>取消所有按钮的选中状态。Clears all selections.</summary>
    public void ClearSelection() {
        PruneDestroyed();
        for (int i = 0; i < _buttons.Count; i++) {
            UiImageButton button = _buttons[i];
            if (button != null) button.Selected = false;
        }
    }

    /// <summary>选中本组中的指定按钮。Selects the specified member of this group.</summary>
    public void SelectButton(UiImageButton button) {
        PruneDestroyed();
        if (button == null || !_buttons.Contains(button)) return;
        button.Selected = true;
    }

    private void PruneDestroyed() {
        for (int i = _buttons.Count - 1; i >= 0; i--) {
            if (_buttons[i] == null) _buttons.RemoveAt(i);
        }
    }
}
