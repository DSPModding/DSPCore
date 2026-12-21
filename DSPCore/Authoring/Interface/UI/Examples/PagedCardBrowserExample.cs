using System.Collections.Generic;
using UnityEngine;

namespace DSPCore.Examples;

/// <summary>
/// 展示如何用 Ui.CardBrowser 搭一个左侧分页列表加右侧详情的页面。
/// Demonstrates how to build a paged list plus detail page with Ui.CardBrowser.
/// </summary>
public sealed class PagedCardBrowserExample
{
    private readonly List<Entry> entries = [new Entry { Key = "iron", Title = "铁矿", Summary = "1001", Detail = "原料", Revision = 1 }];

    private sealed class Entry
    {
        public string Key = string.Empty;
        public string Title = string.Empty;
        public string Summary = string.Empty;
        public string Detail = string.Empty;
        public int Revision;
    }

    /// <summary>
    /// 在窗口根节点里创建卡片浏览控件。
    /// Creates the card browser inside a window root.
    /// </summary>
    /// <param name="root">窗口内容根节点。Window content root.</param>
    public void Build(RectTransform root)
    {
        UiCardBrowser<Entry> browser = Ui.CardBrowser<Entry>(
            root,
            left: 0f,
            top: 0f,
            width: UiPageLayout.DesignWidth,
            height: 640f,
            keySelector: entry => entry.Key,
            bindList: (index, entry, slot) => {
                slot.Title.text = entry.Title;
                slot.Subtitle.text = entry.Summary;
                slot.Status.text = index.ToString();
                slot.ClearIcon();
                slot.HideProgress();
            },
            bindDetail: (entry, detail) => {
                detail.SetTitle(entry.Title);
                detail.SetBody(entry.Detail);
            },
            configure: options => {
                options.PageSize = 8;
                options.EmptyText = "暂无记录";
            });

        browser.VersionSelector = entry => entry.Revision;
        browser.Source = () => entries;
        browser.RefreshInterval = 0.5f;
        browser.SelectionChanged += key => Debug.Log($"selected {key}");
        browser.Refresh(entries);
    }

    /// <summary>
    /// 需要单独的分页条时直接创建 Ui.Pager。
    /// Creates a standalone Ui.Pager when a compact pager strip is enough.
    /// </summary>
    /// <param name="root">父节点。Parent node.</param>
    /// <returns>分页条控件。Pager control.</returns>
    public UiPager BuildPager(RectTransform root)
    {
        UiPager pager = Ui.Pager(root, 0f, 0f, 270f, pageSize: 8, objectName: "example-pager");
        pager.AttachWheel(root);
        pager.PageChanged += changed => Debug.Log($"page {changed.PageIndex + 1}");
        pager.SetCount(entries.Count);
        return pager;
    }
}
