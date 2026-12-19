using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine
{
    public enum TextAnchor
    {
        UpperLeft,
        UpperCenter,
        UpperRight,
        MiddleLeft,
        MiddleCenter,
        MiddleRight,
        LowerLeft,
        LowerCenter,
        LowerRight
    }

    public enum FontStyle
    {
        Normal,
        Bold,
        Italic,
        BoldAndItalic
    }
}

namespace UnityEngine.UI
{
    public class Image : Behaviour
    {
        public Color color = Color.white;
        public Sprite? sprite;
        public bool raycastTarget = true;
        public bool preserveAspect;
        public RectTransform rectTransform { get; } = new RectTransform();
    }

    public class Selectable : Behaviour
    {
        public bool interactable = true;
    }

    public sealed class SliderEvent
    {
        private readonly List<Action<float>> listeners = new();

        public void RemoveAllListeners() => listeners.Clear();

        public void AddListener(Action<float> call)
        {
            if (call != null) listeners.Add(call);
        }

        public void Invoke(float value)
        {
            for (int i = 0; i < listeners.Count; i++)
            {
                listeners[i](value);
            }
        }
    }

    public class Slider : Selectable
    {
        private float min = 0f;
        private float max = 1f;
        private float current;

        public float minValue
        {
            get => min;
            set
            {
                min = value;
                ClampValueAndNotify();
            }
        }

        public float maxValue
        {
            get => max;
            set
            {
                max = value;
                ClampValueAndNotify();
            }
        }

        public float value
        {
            get => current;
            set
            {
                if (current.Equals(value)) return;
                current = value;
                onValueChanged.Invoke(current);
            }
        }

        public void SetValueWithoutNotify(float input)
        {
            current = input;
        }

        public SliderEvent onValueChanged { get; } = new SliderEvent();
        public RectTransform handleRect { get; set; } = new RectTransform();
        public RectTransform fillRect { get; set; } = new RectTransform();

        private void ClampValueAndNotify()
        {
            float clamped = current;
            if (clamped < min) clamped = min;
            if (clamped > max) clamped = max;
            if (clamped.Equals(current)) return;
            current = clamped;
            onValueChanged.Invoke(current);
        }
    }
}

namespace DSPCore
{
    public sealed partial class UIRoot
    {
        public static bool ScreenPointIntoRect(Vector3 screenPoint, RectTransform rect, out Vector2 localPoint)
        {
            localPoint = new Vector2(screenPoint.x, screenPoint.y);
            return true;
        }

        public UIOptionWindow optionWindow { get; } = new UIOptionWindow();
    }

    public sealed partial class UIOptionWindow
    {
        public Slider audioVolumeComp { get; } = new Slider();
    }

    public sealed partial class UIGame
    {
        public UIBuildMenu buildMenu { get; } = new UIBuildMenu();
        public UITankWindow tankWindow { get; } = new UITankWindow();
        public UIBeltWindow beltWindow { get; } = new UIBeltWindow();
    }

    public sealed partial class UIBuildMenu
    {
        public UIButton uxFacilityCheck { get; } = new UIButton();
    }

    public sealed class UITankWindow
    {
        public Color openMouseOverColor = new(0.11f, 0.21f, 0.31f, 1f);
        public Color openPressColor = new(0.12f, 0.22f, 0.32f, 1f);
        public Color openNormalColor = new(0.13f, 0.23f, 0.33f, 1f);
        public Color closeMouseOverColor = new(0.14f, 0.24f, 0.34f, 1f);
        public Color closePressColor = new(0.15f, 0.25f, 0.35f, 1f);
        public Color closeNormalColor = new(0.16f, 0.26f, 0.36f, 1f);
    }

    public sealed class UIBeltWindow
    {
        public UIButton reverseButton { get; } = new UIButton();
    }

    internal static class UiPagingWidgets
    {
        internal static void SetText(Text? text, string? value)
        {
            if (text == null) return;
            string next = value ?? string.Empty;
            if (text.text != next) text.text = next;
        }
    }

    public enum UiTextTone
    {
        Title,
        Body,
        Muted
    }

    public static class UiPageLayout
    {
        public const int CardTitleFontSize = 15;
        public const int BodyFontSize = 13;

        public static float LastCardLeft;
        public static float LastCardTop;
        public static float LastCardWidth;
        public static float LastCardHeight;
        public static int ScrollToTopCalls;

        public static void ResetObservations()
        {
            LastCardLeft = 0f;
            LastCardTop = 0f;
            LastCardWidth = 0f;
            LastCardHeight = 0f;
            ScrollToTopCalls = 0;
        }

        public static RectTransform CreateContentCard(RectTransform parent, string objectName, float left, float top,
            float width, float height)
        {
            LastCardLeft = left;
            LastCardTop = top;
            LastCardWidth = width;
            LastCardHeight = height;
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform CreateScrollableArea(RectTransform parent, string objectName, float left, float top,
            float width, float height, float contentHeight)
        {
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(width, contentHeight);
            return rect;
        }

        public static Text AddCenteredText(RectTransform parent, string label, int fontSize, UiTextTone tone,
            TextAnchor anchor, float left, float top, float width, float height, string objectName, bool wrap = false)
        {
            var text = new Text
            {
                text = label ?? string.Empty,
                fontSize = fontSize,
                alignment = anchor,
                supportRichText = true,
                resizeTextForBestFit = false
            };
            text.rectTransform.sizeDelta = new Vector2(width, height);
            return text;
        }

        public static void ScrollToTop(RectTransform content)
        {
            ScrollToTopCalls++;
        }
    }

    public sealed class UiPagedSlot
    {
        public int Index { get; internal set; } = -1;
    }

    public sealed class UiPagedList<T>
    {
        internal const string DefaultEmptyText = "暂无内容";

        private readonly Action<int, T, UiPagedSlot> bind;
        private readonly UiPagedSlot[] slots;
        private bool renderedEmpty = true;

        private UiPagedList(int pageSize, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bind, string emptyText)
        {
            State = new UiPagedListState<T>(pageSize, keySelector);
            this.bind = bind;
            EmptyText = emptyText;
            slots = new UiPagedSlot[pageSize];
            for (int i = 0; i < pageSize; i++)
            {
                slots[i] = new UiPagedSlot();
            }
        }

        public UiPagedListState<T> State { get; }
        public string EmptyText { get; set; }

        public Func<T, int>? VersionSelector
        {
            get => State.VersionSelector;
            set
            {
                State.VersionSelector = value;
                State.InvalidateSlots();
            }
        }

        public Func<IReadOnlyList<T>>? Source { get; set; }
        public float RefreshInterval { get; set; }
        public Action<string?>? SelectionChanged { get; set; }
        public bool WheelPaging { get; set; }

        internal Action? OnEmpty { get; set; }
        internal Action<int, T>? AfterRender { get; set; }

        internal static UiPagedList<T> Create(RectTransform parent, string objectName, float left, float top, float width,
            float height, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bind, int pageSize, string? emptyText)
        {
            string resolved = string.IsNullOrEmpty(emptyText) ? DefaultEmptyText : emptyText!;
            return new UiPagedList<T>(pageSize, keySelector, bind, resolved);
        }

        public UiPagingChange Refresh(IReadOnlyList<T> items)
        {
            UiPagingChange change = State.Sync(items);
            Render();
            return change;
        }

        public bool Select(string key)
        {
            if (!State.SelectKey(key)) return false;
            Render();
            SelectionChanged?.Invoke(State.SelectedKey);
            return true;
        }

        public bool SelectIndex(int index)
        {
            if (!State.SelectIndex(index)) return false;
            Render();
            SelectionChanged?.Invoke(State.SelectedKey);
            return true;
        }

        public bool SelectSlot(int slot)
        {
            if (!State.SelectSlot(slot)) return false;
            Render();
            SelectionChanged?.Invoke(State.SelectedKey);
            return true;
        }

        public void Invalidate()
        {
            State.InvalidateSlots();
        }

        private void Render()
        {
            IReadOnlyList<T> items = State.Items;
            bool empty = items.Count == 0;
            if (renderedEmpty != empty)
            {
                renderedEmpty = empty;
                if (empty) OnEmpty?.Invoke();
            }

            int pageSize = State.SlotCount;
            for (int i = 0; i < pageSize; i++)
            {
                int index = State.Pager.IndexOfSlot(i);
                if (index < 0)
                {
                    slots[i].Index = -1;
                    continue;
                }
                T item = items[index];
                slots[i].Index = index;
                if (State.NeedsBind(i, index, item))
                {
                    bind(index, item, slots[i]);
                    State.MarkBound(i, index, item);
                }
            }

            int selectedIndex = State.SelectedIndex;
            if (selectedIndex >= 0 && selectedIndex < items.Count)
            {
                AfterRender?.Invoke(selectedIndex, items[selectedIndex]);
            }
        }
    }
}
