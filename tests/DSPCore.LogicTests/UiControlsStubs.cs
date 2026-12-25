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
    public sealed class ScrollRect : Behaviour
    {
        public void StopMovement() { }
    }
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
        public bool wholeNumbers;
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
        public UIOptionWindow optionWindow { get; } = new UIOptionWindow();

        public static bool ScreenPointIntoRect(Vector3 screenPoint, RectTransform rect, out Vector2 localPoint)
        {
            localPoint = new Vector2(screenPoint.x, screenPoint.y);
            return true;
        }
    }

    public sealed partial class UIOptionWindow
    {
        public Slider audioVolumeComp { get; } = new Slider();
        public UIComboBox resolutionComp { get; } = new UIComboBox();
    }

    public sealed partial class UIGame
    {
        public UIBuildMenu buildMenu { get; } = new UIBuildMenu();
        public UITankWindow tankWindow { get; } = new UITankWindow();
        public UIBeltWindow beltWindow { get; } = new UIBeltWindow();
        public UIStationWindow stationWindow { get; } = new UIStationWindow();
        public UIStarDetail starDetail { get; } = new UIStarDetail();
        public UIDysonEditor dysonEditor { get; } = new UIDysonEditor();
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

    public sealed partial class UIStationWindow
    {
        public UIButton maxMiningSpeedGroup { get; } = new UIButton();

        public UIStationWindow()
        {
            GameObject root = maxMiningSpeedGroup.gameObject;
            new GameObject("label", typeof(RectTransform)).transform.SetParent(root.transform);
            var sliderObject = new GameObject("slider", typeof(RectTransform), typeof(Slider));
            sliderObject.transform.SetParent(root.transform);
            var valueObject = new GameObject("value", typeof(RectTransform), typeof(Text));
            valueObject.transform.SetParent(root.transform);
        }
    }

    public sealed class UIStarDetail
    {
        public UIComboBox displayCombo { get; } = new UIComboBox();
    }

    public sealed class UIDysonEditor
    {
        public UIControlPanel controlPanel { get; } = new UIControlPanel();
    }

    public sealed class UIControlPanel
    {
        public UIHierarchy hierarchy { get; } = new UIHierarchy();
    }

    public sealed class UIHierarchy
    {
        public UILayerPanel layerPanel { get; } = new UILayerPanel();
    }

    public sealed class UILayerPanel
    {
        public UIButton[] layerButtons { get; } = { new UIButton() };
        public Sprite? buttonDefaultSprite;

        public UILayerPanel()
        {
            GameObject root = layerButtons[0].gameObject;
            layerButtons[0].button = root.AddComponent<Button>();
        }
    }

    public sealed class UIComboBoxEvent
    {
        private readonly List<Action> listeners = new();

        public void AddListener(Action call)
        {
            if (call != null) listeners.Add(call);
        }

        public void RemoveAllListeners() => listeners.Clear();

        public void Invoke()
        {
            var snapshot = listeners.ToArray();
            for (int i = 0; i < snapshot.Length; i++) snapshot[i]();
        }
    }

    public sealed class UIComboBox : MonoBehaviour
    {
        public RectTransform m_DropDownList = null!;
        public bool isDroppedDown;
        public List<string> Items { get; set; } = new();
        public List<int> ItemsData { get; set; } = new();
        public int StartItemIndex;
        public int DropDownCount;
        public int itemIndex;
        public bool InitItemIndexSelf;
        public UIComboBoxEvent onSubmit { get; } = new UIComboBoxEvent();
        public UIComboBoxEvent onItemIndexChange { get; } = new UIComboBoxEvent();
        public GameObject m_ListItemRes { get; } = new GameObject("item-res");
        public GameObject m_DropDownContent { get; } = new GameObject("dropdown");

        internal Action? OnUpdateItems;
        public void UpdateItems()
        {
            OnUpdateItems?.Invoke();
        }
    }

    public sealed class UIScrollZone : MonoBehaviour { }
    internal static class UIRealtimeTip
    {
        internal static string Message = string.Empty;
        internal static void Popup(string message, bool flag, int icon) => Message = message;
    }

    public class UiImageButton : MonoBehaviour
    {
        private bool _selected;
        public static void InitBaseObject() { }
        internal UiImageButtonGroup? Group { get; set; }

        public bool Selected
        {
            get => _selected;
            set
            {
                _selected = value;
                if (Group != null && value) Group.OnButtonSelected(this);
            }
        }

        public UiImageButton WithSize(float width, float height) => this;
    }


    internal static class UiPagingWidgets
    {
        internal readonly struct ButtonRefs
        {
            internal ButtonRefs(RectTransform root, UiFlatButton button, Text label)
            {
                Root = root;
                Button = button;
                Label = label;
            }

            internal RectTransform Root { get; }
            internal UiFlatButton Button { get; }
            internal Text Label { get; }
        }

        internal static ButtonRefs CreateButton(RectTransform parent, string objectName, float left, float top,
            float width, float height, Action onClick)
        {
            var rootObject = new GameObject(objectName, typeof(RectTransform));
            RectTransform root = rootObject.GetComponent<RectTransform>()!;
            root.sizeDelta = new Vector2(width, height);
            var label = new Text();
            var button = new UiFlatButton { RectTrans = root, UiButton = new UIButton(), LabelText = label };
            if (onClick != null) button.UiButton.onClick += _ => onClick();
            return new ButtonRefs(root, button, label);
        }

        internal static Image CreateIcon(RectTransform parent, string objectName, float left, float top, float size)
        {
            var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            RectTransform rect = obj.GetComponent<RectTransform>()!;
            rect.sizeDelta = new Vector2(size, size);
            Image image = obj.GetComponent<Image>()!;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        internal static void SetText(Text? text, string? value)
        {
            if (text == null) return;
            string next = value ?? string.Empty;
            if (text.text != next) text.text = next;
        }

        internal static void SetActive(GameObject? target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }

        internal static void SetInteractable(UiFlatButton? button, bool interactable)
        {
            if (button == null || button.UiButton == null) return;
            Button? target = button.UiButton.button;
            if (target != null && target.interactable != interactable) target.interactable = interactable;
        }
    }

    public enum UiTextMaterialMode
    {
        Default,
        VanillaGlow5x
    }

    public enum UiTextTone
    {
        Title,
        Body,
        Muted
    }

    public enum CardVisualState
    {
        Normal,
        Selected
    }

    public enum UiScrollbarMode
    {
        AutoHide,
        Hidden
    }

    internal static partial class UiPageLayout
    {
        public const int CardTitleFontSize = 15;
        public const int BodyFontSize = 13;
        public const int HintFontSize = 13;
        public const float CardPaddingLeft = 16f;
        public const float CardPaddingRight = 16f;
        public const float CardPaddingTop = 12f;
        public const float CardPaddingBottom = 14f;
        public const float CardInnerPadding = 10f;
        public const float CardHeaderHeight = 28f;
        public const float StrongAccentWidth = 3f;
        public static readonly Color CardHeaderSeparatorColor = new(1f, 1f, 1f, 0.15f);

        public readonly struct HeaderRefs
        {
            public readonly RectTransform Root;
            public readonly Text Title;
            public readonly Text Summary;

            public HeaderRefs(RectTransform root, Text title, Text summary)
            {
                Root = root;
                Title = title;
                Summary = summary;
            }
        }
        public static Color ProgressTrackColor { get; } = new(0.12f, 0.16f, 0.2f, 1f);
        public static Color ProgressFillColor { get; } = new(0.2f, 0.7f, 0.9f, 1f);

        public static void SetCardState(RectTransform card, CardVisualState state)
        {
        }

        public static float LastCardLeft;
        public static float LastCardTop;
        public static float LastCardWidth;
        public static float LastCardHeight;
        public static int ScrollToTopCalls;
        public static float LastDividerWidth;
        public static readonly List<(string ObjectName, float Width, float Height)> TextRequests = new();

        public static void ResetObservations()
        {
            LastCardLeft = 0f;
            LastCardTop = 0f;
            LastCardWidth = 0f;
            LastCardHeight = 0f;
            LastDividerWidth = 0f;
            TextRequests.Clear();
            ScrollToTopCalls = 0;
        }

        public static RectTransform CreateContentCard(RectTransform parent, float left, float top, float width, float height,
            string objectName = "content-card", bool strong = false)
        {
            LastCardLeft = left;
            LastCardTop = top;
            LastCardWidth = width;
            LastCardHeight = height;
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform CreateScrollableContentCard(RectTransform parent, float left, float top, float width, float height,
            float contentHeight, string objectName = "scroll-card", bool strong = false,
            UiScrollbarMode scrollbarMode = UiScrollbarMode.AutoHide)
        {
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform CreateFooterCard(RectTransform parent, float left, float top, float width, float height,
            string objectName = "footer-card")
        {
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static HeaderRefs CreatePageHeader(RectTransform parent, float left, float top, float width, float height,
            string title, string summary = "", string objectName = "page-header")
        {
            return new HeaderRefs(new RectTransform(), new Text(), new Text());
        }

        public static RectTransform AddHorizontalDivider(RectTransform parent, float left, float top, float width,
            Color? color = null, float thickness = 1f, string objectName = "h-divider")
        {
            LastDividerWidth = width;
            var rect = new RectTransform();
            rect.sizeDelta = new Vector2(Math.Max(1f, width), Math.Max(1f, thickness));
            return rect;
        }
        public static RectTransform CreateScrollableArea(RectTransform parent, float left, float top, float width, float height,
            float contentHeight, string objectName = "scroll-area")
        {
            var root = new GameObject(objectName, typeof(RectTransform), typeof(ScrollRect));
            root.transform.SetParent(parent, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(width, height);
            var viewport = new GameObject("viewport");
            viewport.transform.SetParent(root.transform, false);
            var rect = new RectTransform();
            rect.SetParent(viewport.transform, false);
            rect.sizeDelta = new Vector2(width, Math.Max(height, contentHeight));
            return rect;
        }

        public static Text AddCenteredText(RectTransform parent, float left, float top, float width, float height,
            string label, int fontSize, Color color, TextAnchor anchor, string objectName = "text", bool wrap = false)
        {
            TextRequests.Add((objectName, width, height));
            var text = new Text
            {
                text = label ?? string.Empty,
                fontSize = fontSize,
                color = color,
                alignment = anchor,
                supportRichText = true,
                resizeTextForBestFit = false
            };
            text.rectTransform.sizeDelta = new Vector2(width, height);
            return text;
        }

        public static Text AddCenteredText(RectTransform parent, float left, float top, float width, float height,
            string label, int fontSize, UiTextTone tone, TextAnchor anchor, string objectName = "text",
            bool wrap = false, UiTextMaterialMode materialMode = UiTextMaterialMode.Default)
        {
            TextRequests.Add((objectName, width, height));
            var text = new Text
            {
                text = label ?? string.Empty,
                fontSize = fontSize,
                alignment = anchor,
                supportRichText = true,
                resizeTextForBestFit = false
            };
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.transform.SetParent(parent, false);
            return text;
        }

        public static void ScrollToTop(RectTransform content)
        {
            ScrollToTopCalls++;
        }
    }

}
