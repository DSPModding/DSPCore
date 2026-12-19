#nullable disable
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 按钮组，用于管理按钮的选中状态
/// </summary>
public class UiImageButtonGroup(bool singleSelection = true) {
    private readonly List<UiImageButton> _buttons = new();
    // true: 单选组，false: 多选组

    public void AddButton(UiImageButton button) {
        PruneDestroyed();
        if (button == null || button.Group == this) return;
        button.Group?.RemoveButton(button);
        button.Group = this;
        if (!_buttons.Contains(button)) _buttons.Add(button);
        if (button.Selected) OnButtonSelected(button);
    }

    public void RemoveButton(UiImageButton button) {
        if (button == null) {
            PruneDestroyed();
            return;
        }
        if (!_buttons.Remove(button)) return;
        if (button != null) button.Group = null;
    }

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

    public List<UiImageButton> GetSelectedButtons() {
        PruneDestroyed();
        return _buttons.FindAll(b => b != null && b.Selected);
    }

    public UiImageButton GetSelectedButton() {
        PruneDestroyed();
        return _buttons.Find(b => b != null && b.Selected);
    }

    public void ClearSelection() {
        PruneDestroyed();
        for (int i = 0; i < _buttons.Count; i++) {
            UiImageButton button = _buttons[i];
            if (button != null) button.Selected = false;
        }
    }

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
