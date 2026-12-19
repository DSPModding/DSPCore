#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 带左侧可折叠分组导航栏的 DSPCore 多页窗口基类。
/// Multi-page DSPCore window base class with a collapsible left sidebar navigation menu.
/// </summary>
public class UiSidebarWindow : UiWindow
{
    private sealed class PageState
    {
        public RectTransform Content;
        public UIButton Button;
        public string Label;
    }

    private sealed class GroupState
    {
        public string Label;
        public int StartPageIndex;
        public UIButton HeaderButton;
        public bool Collapsed;
        public int LastSelectedPageIndex = -1;
    }

    private readonly List<PageState> _pages = [];
    private readonly List<GroupState> _groups = [];
    private RectTransform _sidebarParent;
    private float _navY = 66f;
    private float _groupStartY;
    private int _currentPageIndex = -1;

    /// <summary>
    /// 尝试关闭窗口。
    /// Attempts to close this window.
    /// </summary>
    public override void TryClose()
    {
        _Close();
    }

    /// <summary>
    /// 返回窗口当前是否处于可用功能态。
    /// Returns whether this window is currently functional.
    /// </summary>
    public override bool IsWindowFunctional()
    {
        return true;
    }

    private RectTransform AddPageInternal(float y, int index, RectTransform parent, string label)
    {
        var page = new GameObject();
        var pageRect = page.AddComponent<RectTransform>();
        NormalizeRectWithMargin(pageRect, TitleHeight, Margin + TabWidth + Spacing, 0f, 0f, parent);
        page.name = "sidebar-page-" + index;

        var swarmPanel = UIRoot.instance.uiGame.dysonEditor.controlPanel.hierarchy.swarmPanel;
        var src = swarmPanel.orbitButtons[0];
        var btn = Instantiate(src, parent, false);
        var btnRect = NormalizeRectWithMidLeft(btn, Margin, y, parent);
        btn.name = "sidebar-btn-" + index;
        btnRect.sizeDelta = new(TabWidth, TabHeight);
        btn.transform.Find("frame").gameObject.SetActive(false);
        if (btn.transitions.Length >= 3)
        {
            btn.transitions[0].normalColor = new(0.1f, 0.1f, 0.1f, 0.68f);
            btn.transitions[0].highlightColorOverride = new(0.9906f, 0.5897f, 0.3691f, 0.4f);
            btn.transitions[1].normalColor = new(1f, 1f, 1f, 0.6f);
            btn.transitions[1].highlightColorOverride = new(0.2f, 0.1f, 0.1f, 0.9f);
        }

        var btnText = btn.transform.Find("Text").GetComponent<Text>();
        btnText.text = label.Translate();
        btnText.fontSize = 16;
        btn.data = index;

        _pages.Add(new()
        {
            Content = pageRect,
            Button = btn,
            Label = label
        });
        btn.onClick += OnPageButtonClick;
        btn.highlighted = false;
        page.SetActive(false);

        MaxY = Math.Max(MaxY, y + TabHeight);
        return pageRect;
    }

    /// <summary>
    /// 在左侧导航栏添加一个子页面并返回其右侧内容容器。
    /// Adds a subpage to the left sidebar and returns its right-hand content container.
    /// </summary>
    public RectTransform AddPage(RectTransform parent, string label)
    {
        _sidebarParent = parent;
        var result = AddPageInternal(_navY, _pages.Count, parent, label);
        _navY += 28f;
        if (_pages.Count == 1) OnPageButtonClick(0);
        else if (_groups.Count > 0)
        {
            RefreshSidebarLayout();
        }
        return result;
    }

    /// <summary>
    /// 在左侧导航栏添加一条横向分隔线。
    /// Adds a horizontal divider to the left sidebar.
    /// </summary>
    public void AddSplitter(RectTransform parent, float spacing)
    {
        var img = Instantiate(UIRoot.instance.optionWindow.transform.Find("tab-line").Find("bar"), parent, false);
        Destroy(img.Find("tri").gameObject);
        _navY += spacing;
        var rect = NormalizeRectWithMidLeft(img, 28, _navY, parent);
        rect.sizeDelta = new(107, 2);
        _navY += 2;
    }

    /// <summary>
    /// 在左侧导航栏添加一个可折叠分组标题，后续添加的子页面自动归属该分组。
    /// Adds a collapsible group header to the left sidebar; subsequent pages belong to this group.
    /// </summary>
    public void AddGroup(RectTransform parent, string label, string objName = "sidebar-group-label")
    {
        _sidebarParent = parent;
        int groupIndex = _groups.Count;
        if (groupIndex == 0) _groupStartY = _navY;
        var header = AddButton(28f, _navY, 107f, parent, "", 14, objName,
            () => ToggleGroup(groupIndex));
        _groups.Add(new()
        {
            Label = label,
            StartPageIndex = _pages.Count,
            HeaderButton = header,
            Collapsed = true
        });
        _navY += 28f;
        RefreshSidebarLayout();
    }

    private int GetGroupEndPageIndex(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= _groups.Count) return -1;
        int nextStart = groupIndex + 1 < _groups.Count
            ? _groups[groupIndex + 1].StartPageIndex
            : _pages.Count;
        return nextStart - 1;
    }

    private void ToggleGroup(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= _groups.Count) return;
        bool willExpand = _groups[groupIndex].Collapsed;
        CollapseAllGroupsExcept(willExpand ? groupIndex : -1);
        _groups[groupIndex].Collapsed = !willExpand;
        RefreshSidebarLayout();
        if (willExpand)
        {
            SelectRememberedPageInGroup(groupIndex);
        }
    }

    private void CollapseAllGroupsExcept(int expandedGroupIndex)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            _groups[i].Collapsed = i != expandedGroupIndex;
        }
    }

    private void RefreshSidebarLayout()
    {
        if (_sidebarParent == null || _groups.Count == 0) return;
        float y = _groupStartY;
        for (int g = 0; g < _groups.Count; g++)
        {
            GroupState group = _groups[g];
            if (group.HeaderButton != null)
            {
                NormalizeRectWithMidLeft(group.HeaderButton, 28f, y, _sidebarParent);
                string arrow = group.Collapsed ? "▶" : "▼";
                group.HeaderButton.SetText($"{arrow} {group.Label.Translate()}");
            }
            y += 28f;

            int end = GetGroupEndPageIndex(g);
            for (int i = group.StartPageIndex; i <= end; i++)
            {
                UIButton btn = _pages[i].Button;
                bool visible = !group.Collapsed;
                btn.gameObject.SetActive(visible);
                if (!visible) continue;
                NormalizeRectWithMidLeft(btn, Margin, y, _sidebarParent);
                y += 28f;
            }
        }
        _navY = y;
    }

    /// <summary>
    /// 按扁平索引切换到指定子页面。
    /// Switches to the subpage at the specified flat index.
    /// </summary>
    public void SetCurrentPage(int index) => OnPageButtonClick(index);

    /// <summary>
    /// 展开指定分组并切换到组内第 internalPageIndex 个子页面。
    /// Expands the specified group and activates the subpage at internalPageIndex.
    /// </summary>
    public void JumpToGroup(string label, int internalPageIndex = 0)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            if (_groups[i].Label == label)
            {
                int start = _groups[i].StartPageIndex;
                if (internalPageIndex >= 0 && internalPageIndex <= GetGroupEndPageIndex(i) - start)
                {
                    SetCurrentPage(start + internalPageIndex);
                }
                return;
            }
        }
    }

    /// <summary>
    /// 跳转到指定分组与子页面。
    /// Navigates directly to the specified group and subpage.
    /// </summary>
    public bool JumpToPage(string groupLabel, string subpageLabel)
    {
        if (string.IsNullOrEmpty(groupLabel) || string.IsNullOrEmpty(subpageLabel))
        {
            return false;
        }

        for (int i = 0; i < _groups.Count; i++)
        {
            if (_groups[i].Label != groupLabel)
            {
                continue;
            }

            CollapseAllGroupsExcept(i);
            _groups[i].Collapsed = false;
            RefreshSidebarLayout();
            int end = GetGroupEndPageIndex(i);
            for (int pageIndex = _groups[i].StartPageIndex; pageIndex <= end; pageIndex++)
            {
                if (_pages[pageIndex].Label != subpageLabel)
                {
                    continue;
                }

                SetCurrentPage(pageIndex);
                return true;
            }

            return false;
        }

        return false;
    }

    /// <summary>
    /// 读取当前激活页面的分组名与子页面名。
    /// Gets the currently active group and subpage route names.
    /// </summary>
    public bool TryGetCurrentPageRoute(out string groupLabel, out string subpageLabel)
    {
        groupLabel = null;
        subpageLabel = null;
        if (_currentPageIndex < 0 || _currentPageIndex >= _pages.Count)
        {
            return false;
        }

        for (int i = 0; i < _groups.Count; i++)
        {
            int start = _groups[i].StartPageIndex;
            int end = GetGroupEndPageIndex(i);
            if (_currentPageIndex < start || _currentPageIndex > end)
            {
                continue;
            }

            groupLabel = _groups[i].Label;
            subpageLabel = _pages[_currentPageIndex].Label;
            return true;
        }

        return false;
    }

    private void OnPageButtonClick(int index)
    {
        if ((uint)index >= _pages.Count) return;
        _currentPageIndex = index;
        int groupIndex = GetGroupIndexByPageIndex(index);
        if (groupIndex >= 0)
        {
            CollapseAllGroupsExcept(groupIndex);
            _groups[groupIndex].Collapsed = false;
            _groups[groupIndex].LastSelectedPageIndex = index;
            RefreshSidebarLayout();
        }
        foreach (PageState page in _pages)
        {
            if (page.Button.data != index)
            {
                page.Button.highlighted = false;
                page.Content.gameObject.SetActive(false);
                continue;
            }

            page.Button.highlighted = true;
            page.Content.gameObject.SetActive(true);
        }
    }

    private int GetGroupIndexByPageIndex(int pageIndex)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            int start = _groups[i].StartPageIndex;
            int end = GetGroupEndPageIndex(i);
            if (pageIndex >= start && pageIndex <= end)
            {
                return i;
            }
        }

        return -1;
    }

    private void SelectRememberedPageInGroup(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= _groups.Count)
        {
            return;
        }

        int start = _groups[groupIndex].StartPageIndex;
        int end = GetGroupEndPageIndex(groupIndex);
        if (start < 0 || start >= _pages.Count || end < start)
        {
            return;
        }

        int targetIndex = _groups[groupIndex].LastSelectedPageIndex;
        if (targetIndex < start || targetIndex > end)
        {
            targetIndex = start;
        }

        SetCurrentPage(targetIndex);
    }
}
