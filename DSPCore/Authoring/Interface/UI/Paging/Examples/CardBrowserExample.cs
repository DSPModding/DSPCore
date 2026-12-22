using DSPCore;
using UnityEngine;

internal static class CardBrowserExample
{
    public static UiCardBrowser<string> Create(RectTransform parent)
    {
        var browser = Ui.CardBrowser<string>(parent, 0, 0, 800, 500,
            key => key, (_, item, slot) => slot.Title.text = item,
            (item, detail) => detail.SetTitle(item), options =>
            {
                options.HeaderHeight = 40;
                options.FooterHeight = 32;
            });
        browser.List.PageFormat = "{0} of {1}";
        var title = Ui.Text(browser.Header!, 0, 20, "Catalog", 16, "title");
        title.rectTransform.sizeDelta = new Vector2(800, 40);
        title.alignment = TextAnchor.MiddleCenter;
        var hint = Ui.Text(browser.Footer!, 0, 16, "Select an entry", 15, "hint");
        hint.rectTransform.sizeDelta = new Vector2(800, 32);
        hint.alignment = TextAnchor.MiddleCenter;
        browser.Refresh(new[] { "Iron", "Copper" });
        return browser;
    }
}
