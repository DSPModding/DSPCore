using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSPCore;

internal static class HudRuntime
{
    private const float Diameter = 44f;
    private const float RowHeight = 38f;
    private const float MenuWidth = 218f;
    private static readonly List<Entry> Entries = new();
    private static RectTransform? ball;
    private static RectTransform? menu;
    private static Vector2 position = new(18f, -180f);
    private static Vector2 bounds;
    private static int revision;
    private static int visibleCount;
    private static bool busy;

    internal static bool HasEntries => Entries.Count != 0;
    internal static OptionEntry<bool>? ShowHud { get; private set; }

    private sealed class Entry(ModContext mod, string localId, string titleKey, Action onClick, HudEntryOptions options) : IDisposable
    {
        internal readonly ModContext Owner = mod;
        internal readonly string Id = localId;
        internal readonly string Title = titleKey;
        internal readonly int Order = options.Order;
        internal readonly IconDescriptor? Icon = options.IconPath is { } path
            ? new IconDescriptor("hud:" + mod.Guid + ":" + localId, mod.Guid,
                path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? mod.Resources.ResolvePath(path) : path)
                { VirtualPath = path }
            : null;
        internal Action? Click = onClick;
        internal bool Visible;
        private Func<bool>? visibleWhen = options.VisibleWhen;
        private bool failed;

        internal bool IsVisible()
        {
            try
            {
                bool result = visibleWhen?.Invoke() ?? true;
                failed = false;
                return result;
            }
            catch (Exception ex)
            {
                if (!failed) UiWindowManager.ReportFailure(Owner, Id, "HUD visibility", ex);
                failed = true;
                return false;
            }
        }

        public void Dispose()
        {
            if (Click == null) return;
            Click = null;
            visibleWhen = null;
            revision++;
            Entries.Remove(this);
            if (HasEntries) RemoveMenu();
            else Reset();
        }
    }

    internal static IDisposable Register(ModContext owner, string id, string title, Action onClick, HudEntryOptions options)
    {
        ShowHud ??= BindVisibility();
        foreach (var existing in Entries)
            if (existing.Owner.Guid == owner.Guid && existing.Id == id)
                throw new InvalidOperationException($"HUD entry '{id}' is already registered by {owner.Guid}.");
        var entry = new Entry(owner, id, title, onClick, options);
        Entries.Add(entry);
        Entries.Sort(static (a, b) =>
        {
            int order = a.Order.CompareTo(b.Order);
            if (order != 0) return order;
            int ownerOrder = string.CompareOrdinal(a.Owner.Guid, b.Owner.Guid);
            return ownerOrder != 0 ? ownerOrder : string.CompareOrdinal(a.Id, b.Id);
        });
        revision++;
        RemoveMenu();
        return entry;
    }

    private static OptionEntry<bool> BindVisibility()
    {
        const string title = "DSPCore.Hud.ShowModMenu";
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "zh-CN", "显示模组悬浮球", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "en-US", "Show mod HUD button", DSPCorePlugin.PluginGuid));
        var option = Options.CorePage().Section("Interface").BindBool("ShowModMenu", true, title);
        Options.UpdateOptionMetadata(option.OwnerModGuid, option.Section, option.Key,
            static descriptor => descriptor with { ApplyImmediately = true });
        return option.DisplayName(title).ShowInSettings();
    }

    private static bool RefreshVisibility()
    {
        int start = revision;
        int count = 0;
        bool changed = false;
        for (int i = 0; i < Entries.Count; i++)
        {
            var entry = Entries[i];
            bool visible = entry.IsVisible();
            // A predicate can replace its own registration or tear down the UI.
            if (start != revision) return false;
            changed |= visible != entry.Visible;
            entry.Visible = visible;
            if (visible) count++;
        }
        visibleCount = count;
        if (count == 0 || ShowHud?.Value != true)
        {
            if (ball is not null) Reset();
            return false;
        }
        if (changed) RemoveMenu();
        return start == revision;
    }

    internal static void Tick(RectTransform? host)
    {
        if (host == null || !HasEntries || ShowHud?.Value != true)
        {
            if (ball is not null) Reset();
            return;
        }
        if (busy) return;
        busy = true;
        try
        {
            var openBall = menu != null && menu.gameObject.activeSelf ? ball : null;
            if (!RefreshVisibility()) return;
            UpdateBall(host);
            if (openBall != null && openBall == ball && menu == null) OpenMenu();
        }
        finally { busy = false; }
    }

    private static void UpdateBall(RectTransform host)
    {
        var rect = host.rect;
        // A window group may be a zero-sized anchor inside a full-screen canvas.
        while ((rect.width < MenuWidth || rect.height < Diameter) && host.parent is RectTransform parent)
        {
            host = parent;
            rect = host.rect;
        }
        if (rect.width < Diameter || rect.height < Diameter)
        {
            Reset();
            return;
        }
        if (ball == null || ball.parent != host)
        {
            Reset();
            ball = Surface(host, "DSPCore-HUD", 0, 0, Diameter, Diameter, new Color(0.06f, 0.37f, 0.48f, 0.97f));
            ball.GetComponent<Image>()!.sprite = UiRoundedSpriteFactory.GetFillSprite();
            var source = ball;
            ball.gameObject.AddComponent<HudBall>().Click = () => Toggle(source);
            UiPageLayout.AddCenteredText(ball, 0, 0, Diameter, Diameter,
                "MOD", 14, UiTextTone.Title, TextAnchor.MiddleCenter, "caption").raycastTarget = false;
        }
        else if (bounds.x == rect.width && bounds.y == rect.height) return;
        bounds = new Vector2(rect.width, rect.height);
        Place(position);
    }

    internal static void Move(RectTransform source, Vector2 next)
    {
        if (source == ball) Place(next);
    }

    private static void Place(Vector2 next)
    {
        position = new Vector2(Mathf.Clamp(next.x, 0, bounds.x - Diameter), Mathf.Clamp(next.y, Diameter - bounds.y, 0));
        ball!.anchoredPosition = position;
        if (menu == null) return;
        float height = Math.Min(bounds.y, Math.Min(8, visibleCount) * RowHeight);
        float left = position.x + Diameter + 6f;
        if (left + MenuWidth > bounds.x) left = position.x - MenuWidth - 6f;
        float top = Mathf.Clamp(-position.y, 0, bounds.y - height);
        menu.sizeDelta = new Vector2(MenuWidth, height);
        menu.anchoredPosition = new Vector2(Math.Max(0, left) - position.x, -top - position.y);
    }

    private static void Toggle(RectTransform source)
    {
        if (busy || ball == null || source != ball || ShowHud?.Value != true || Collapse()) return;
        busy = true;
        try
        {
            if (RefreshVisibility()) OpenMenu();
        }
        finally { busy = false; }
    }

    private static void OpenMenu()
    {
        if (ball == null) return;
        if (menu == null)
        {
            var scroll = Ui.ScrollView(ball, 0, 0, MenuWidth, Math.Min(8, visibleCount) * RowHeight,
                visibleCount * RowHeight, "mod-actions");
            menu = scroll.Root;
            Place(position);
            int row = 0;
            for (int i = 0; i < Entries.Count && menu == scroll.Root; i++)
            {
                var entry = Entries[i];
                if (!entry.Visible) continue;
                try { AddRow(scroll, row++, entry); }
                catch (Exception ex) { UiWindowManager.ReportFailure(entry.Owner, entry.Id, "HUD display", ex); }
            }
        }
        else menu.gameObject.SetActive(true);
        if (ball != null) ball.SetAsLastSibling();
    }

    private static void AddRow(UiScrollView scroll, int index, Entry entry)
    {
        var row = Surface(scroll.Content, entry.Id, 0, index * RowHeight, MenuWidth - 10, RowHeight - 1,
            new Color(0.055f, 0.15f, 0.2f, 0.97f));
        float inset = entry.Icon == null ? 10 : 42;
        var label = UiPageLayout.AddCenteredText(row, inset, 0, MenuWidth - inset - 16, RowHeight - 1,
            "", 15, UiTextTone.Body, TextAnchor.MiddleLeft, "title");
        label.raycastTarget = false;
        UiControlLocalization.SetLabel(label, entry.Title);
        row.gameObject.AddComponent<HudClick>().Click = () => Dispatch(scroll.Root, entry);
        if (entry.Icon == null) return;
        var sprite = IconRuntime.ResolveSprite(entry.Icon);
        if (sprite == null || scroll.Root != menu) return;
        var image = UiPagingWidgets.CreateIcon(row, "icon", 6, 4, 30);
        image.sprite = sprite;
        image.enabled = true;
    }

    private static RectTransform Surface(RectTransform parent, string name, float left, float top, float width, float height, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = UiRectTransformUtils.NormalizeRectWithTopLeft(go.transform, left, top, parent);
        rect.sizeDelta = new Vector2(width, height);
        var image = go.GetComponent<Image>()!;
        image.color = color;
        image.raycastTarget = true;
        return rect;
    }

    private static void Dispatch(RectTransform source, Entry entry)
    {
        if (busy || source == null || source != menu || ShowHud?.Value != true) return;
        busy = true;
        try
        {
            int start = revision;
            if (Collapse() && source == menu && RefreshVisibility() && start == revision && entry.Visible)
                entry.Click?.Invoke();
        }
        catch (Exception ex) { UiWindowManager.ReportFailure(entry.Owner, entry.Id, "HUD click", ex); }
        finally { busy = false; }
    }

    internal static bool Collapse()
    {
        if (menu == null || !menu.gameObject.activeSelf) return false;
        menu.gameObject.SetActive(false);
        return true;
    }

    private static void RemoveMenu()
    {
        var old = menu;
        menu = null;
        Release(old);
    }

    internal static void Reset()
    {
        revision++;
        var old = ball;
        ball = menu = null;
        Release(old);
    }

    private static void Release(RectTransform? root)
    {
        if (root == null) return;
        root.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(root.gameObject);
    }
}

// Pointer-only targets leave keyboard selection and submit handling with vanilla and the mod's own hotkeys.
internal class HudClick : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    internal Action? Click;
    protected bool Pressed;
    protected bool Dragged;
    private Image? highlighted;
    private Color normal;

    public void OnPointerEnter(PointerEventData data)
    {
        if (highlighted != null) return;
        highlighted = GetComponent<Image>()!;
        normal = highlighted.color;
        highlighted.color = new Color(0.08f, 0.49f, 0.62f, 1f);
    }

    public void OnPointerExit(PointerEventData data) => ClearHighlight();

    private void ClearHighlight()
    {
        if (highlighted != null) highlighted.color = normal;
        highlighted = null;
    }

    public virtual void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left) return;
        Pressed = isActiveAndEnabled && !UiInputField.HasInputFocus();
        Dragged = false;
        if (Pressed) data.Use();
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (!Pressed || data.button != PointerEventData.InputButton.Left) return;
        Pressed = false;
        data.Use();
        if (!Dragged && isActiveAndEnabled && !UiInputField.HasInputFocus()) Click?.Invoke();
    }

    protected void OnDisable()
    {
        Pressed = false;
        ClearHighlight();
    }
}

internal sealed class HudBall : HudClick, IDragHandler
{
    private Vector2 start;
    private Vector2 origin;

    public override void OnPointerDown(PointerEventData data)
    {
        base.OnPointerDown(data);
        if (!Pressed || data.button != PointerEventData.InputButton.Left) return;
        origin = ((RectTransform)transform).anchoredPosition;
        Pressed = UIRoot.ScreenPointIntoRect(Input.mousePosition, (RectTransform)transform.parent!, out start);
    }

    public void OnDrag(PointerEventData data)
    {
        if (!Pressed || data.button != PointerEventData.InputButton.Left) return;
        Dragged = true;
        data.Use();
        if (UIRoot.ScreenPointIntoRect(Input.mousePosition, (RectTransform)transform.parent!, out var point))
            HudRuntime.Move((RectTransform)transform, new Vector2(origin.x + point.x - start.x, origin.y + point.y - start.y));
    }
}
