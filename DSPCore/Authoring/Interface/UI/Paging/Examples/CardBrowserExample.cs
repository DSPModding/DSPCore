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
        UiPageLayout.AddCenteredText(browser.Header!, 0, 0, 800, 40,
            "Catalog", 16, UiTextTone.Title, TextAnchor.MiddleCenter, "title");
        UiPageLayout.AddCenteredText(browser.Footer!, 0, 0, 800, 32,
            "Select an entry", 13, UiTextTone.Body, TextAnchor.MiddleCenter, "hint");
        browser.Refresh(new[] { "Iron", "Copper" });
        return browser;
    }
}
