using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void ButtonCloneAndErrorWindowTests()
        {
            CloneButtonCleansTemplateState();
            FatalWindowButtonsLocalizeAndRefreshOnReopen();
        }

        private static void CloneButtonCleansTemplateState()
        {
            Localizer.ResetForTests();
            var previousTime = Time.time;
            var parent = new GameObject("parent");
            var templateData = CreateButtonTemplate("Reset");
            var template = templateData.root;
            template.transform.SetParent(parent.transform);
            try
            {
                var oldPersistent = 0;
                var oldClick = 0;
                var oldDoubleClick = 0;
                var oldRightClick = 0;
                var oldClickEnable = 0;
                var oldMouseDown = 0;
                var oldReceiver = 0;
                var newClick = 0;

                templateData.button.onClick.AddListener(() => oldPersistent++);
                templateData.ui.onClick += _ => oldClick++;
                templateData.ui.onDoubleClick += _ => oldDoubleClick++;
                templateData.ui.onRightClick += _ => oldRightClick++;
                templateData.ui.onClickEnable += (_, _) => oldClickEnable++;
                templateData.ui.onMouseDown += (_, _) => oldMouseDown++;
                var receiver = new UIEventReceiver();
                receiver.onClick += _ => oldReceiver++;
                templateData.ui.eventReceiver = receiver;
                templateData.ui.data = 42;
                templateData.ui.tips.itemId = 123;
                templateData.ui.tips.tipTitle = "Reset";
                templateData.ui.tips.tipText = "Reset tip";

                int siblingClicks = 0;
                var sibling = templateData.ui.Clone(parent.transform, "sibling", "Details", () => siblingClicks++, "Inspect");
                var clone = templateData.ui.Clone(parent.transform, "clone", "Copy", () => newClick++, "Copy text");
                var cloneObject = clone.gameObject;
                var cloneButton = cloneObject.GetComponent<Button>();
                var cloneLabel = cloneObject.GetComponentInChildren<Text>();

                True(cloneObject != template, "clone is a separate object");
                Equal("clone", cloneObject.name, "clone uses requested id");
                Equal(0, clone.data, "old data cleared");
                True(clone.eventReceiver == null, "old event receiver cleared");
                True(clone.button == cloneButton, "clone button points at its own Unity Button");
                Equal(0, clone.tips.itemId, "old item tip id cleared");
                Equal("Copy", clone.tips.tipTitle, "tooltip title set");
                Equal("Copy text", clone.tips.tipText, "tooltip text set");
                True(cloneLabel != null, "clone label exists");
                Equal("Reset", cloneLabel!.text, "clone keeps template label until caller sets it");
                Equal(0, cloneObject.GetComponentsInChildren<Localizer>(true).Length, "old localizers stripped from clone");
                Equal(1, Localizer.ActiveSubscriptions, "clone localizer unsubscribed from language changes");

                clone.SetText("Copy");
                Equal("Copy", cloneLabel.text, "missing localization falls back to the supplied text");
                templateData.label.text = "stale";
                Localizer.NotifyLanguageChanged();
                Equal("Reset", templateData.label.text, "template localizer stays subscribed");
                Equal("Copy", cloneLabel.text, "template localizer cannot overwrite clone label");

                var leftClick = new PointerEventData { button = PointerEventData.InputButton.Left };
                Time.time = 1f;
                clone.OnPointerClick(leftClick);
                cloneButton!.onClick.Invoke();
                Equal(1, newClick, "new click runs once through the Unity Button channel");
                Equal(0, oldPersistent, "old persistent listener not copied");
                Equal(0, oldClick, "old UIButton click listener not copied");
                Equal(0, oldClickEnable, "old onClickEnable not copied");
                Equal(0, oldReceiver, "old receiver not called");

                Time.time = 2f;
                clone.OnPointerClick(leftClick);
                Time.time = 2.1f;
                clone.OnPointerClick(leftClick);
                clone.OnPointerClick(new PointerEventData { button = PointerEventData.InputButton.Right });
                clone.OnPointerDown(leftClick);
                Equal(0, oldDoubleClick, "old double click listener not copied");
                Equal(0, oldRightClick, "old right click listener not copied");
                Equal(0, oldMouseDown, "old mouse down listener not copied");
                Equal(0, oldReceiver, "old receiver still not called");

                Equal(0, siblingClicks, "copy never invokes another clone's action");
                sibling.gameObject.GetComponent<Button>()!.onClick.Invoke();
                Equal(1, siblingClicks, "second clone keeps its own listener");
                Equal(1, newClick, "sibling cannot dispatch copy");
                Equal("Details", sibling.tips.tipTitle, "separate tooltip ownership");
                Equal("Reset", sibling.gameObject.GetComponentInChildren<Text>()!.text, "setting copy text leaves sibling untouched");
                Equal(42, templateData.ui.data, "template data preserved");
                True(ReferenceEquals(receiver, templateData.ui.eventReceiver), "template receiver preserved");
                Equal(1, template.GetComponentsInChildren<Localizer>(true).Length, "template localizer preserved");
                templateData.button.onClick.Invoke();
                Equal(1, oldPersistent, "template persistent listener preserved");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(templateData.localizer);
                Time.time = previousTime;
            }
        }

        private static void FatalWindowButtonsLocalizeAndRefreshOnReopen()
        {
            Localizer.ResetForTests();
            var previousClipboard = GUIUtility.systemCopyBuffer;
            var previousTime = Time.time;
            var previousZh = Localization.isZHCN;
            Localization.isZHCN = true;
            GUIUtility.systemCopyBuffer = string.Empty;
            DspCore.Errors.Clear();

            var templateData = CreateButtonTemplate("Reset");
            var templateRoot = templateData.root;
            try
            {
                var window = new GameObject("fatal-window");
                var buttonParent = new GameObject("button-parent");
                buttonParent.transform.SetParent(window.transform);
                templateRoot.transform.SetParent(buttonParent.transform);
                var errorText = new GameObject("error-text").AddComponent<Text>();
                errorText.text = "boom";
                var tip = new UIFatalErrorTip
                {
                    resetButton = templateData.ui,
                    errorLogText = errorText
                };

                var oldPersistent = 0;
                var oldClick = 0;
                var oldDoubleClick = 0;
                var oldClickEnable = 0;
                var oldReceiver = 0;
                templateData.button.onClick.AddListener(() => oldPersistent++);
                templateData.ui.onClick += _ => oldClick++;
                templateData.ui.onDoubleClick += _ => oldDoubleClick++;
                templateData.ui.onClickEnable += (_, _) => oldClickEnable++;
                var receiver = new UIEventReceiver();
                receiver.onClick += _ => oldReceiver++;
                templateData.ui.eventReceiver = receiver;
                templateData.ui.data = 88;
                templateData.ui.tips.itemId = 7;
                templateData.ui.tips.tipTitle = "Reset";
                templateData.ui.tips.tipText = "Reset tip";

                ErrorRuntime.EnsureWindowButtons(tip);
                var copyTransform = buttonParent.transform.Find("DSPCoreCopyButton");
                var closeTransform = buttonParent.transform.Find("DSPCoreCloseButton");
                True(copyTransform != null, "copy button created");
                True(closeTransform != null, "close button created");
                Equal(3, buttonParent.transform.childCount, "reset button plus two fatal buttons exist");

                var copyObject = copyTransform!.gameObject;
                var closeObject = closeTransform!.gameObject;
                var copyUi = copyObject.GetComponent<UIButton>()!;
                var closeUi = closeObject.GetComponent<UIButton>()!;
                var copyButton = copyObject.GetComponent<Button>()!;
                var closeButton = closeObject.GetComponent<Button>()!;
                var copyLabel = copyObject.GetComponentInChildren<Text>()!;
                var closeLabel = closeObject.GetComponentInChildren<Text>()!;

                Equal("复制", copyLabel.text, "copy label localized to Chinese");
                Equal("关闭", closeLabel.text, "close label localized to Chinese");
                Equal(0, copyUi.data, "copy data cleared");
                Equal(0, closeUi.data, "close data cleared");
                True(copyUi.eventReceiver == null, "copy receiver cleared");
                True(closeUi.eventReceiver == null, "close receiver cleared");
                Equal(0, copyUi.tips.itemId, "copy item tip id cleared");
                Equal(string.Empty, copyUi.tips.tipTitle ?? string.Empty, "copy tooltip title cleared");
                Equal(string.Empty, copyUi.tips.tipText ?? string.Empty, "copy tooltip text cleared");
                Equal(0, copyObject.GetComponentsInChildren<Localizer>(true).Length, "copy localizer stripped");
                Equal(0, closeObject.GetComponentsInChildren<Localizer>(true).Length, "close localizer stripped");
                Equal(1, Localizer.ActiveSubscriptions, "only template localizer stays subscribed");
                void CopyAndClose(int incident, string latest)
                {
                    var click = new PointerEventData { button = PointerEventData.InputButton.Left };
                    Time.time = 8f + 2 * incident;
                    copyButton.onClick.Invoke();
                    closeButton.onClick.Invoke();
                    Equal(incident - 1, tip.CloseCount, "Unity button channel cannot dismiss an incident");
                    Equal(incident - 1, DspCore.Errors.DiagnosticBuildCount, "Unity button channel cannot copy twice");
                    copyUi.OnPointerClick(click);
                    Equal($"DIAG:{latest}#{incident}", GUIUtility.systemCopyBuffer, "copy reads the current error at click time");
                    Equal(incident, DspCore.Errors.DiagnosticBuildCount, "one diagnostic per user request");
                    Equal(incident - 1, tip.CloseCount, "copy leaves the incident open");
                    Time.time += 1f;
                    closeUi.OnPointerClick(click);
                    Equal(incident, tip.CloseCount, "dismiss exactly once");
                    Equal(incident, DspCore.Errors.DiagnosticBuildCount, "dismiss does not copy diagnostics");
                }
                CopyAndClose(1, "boom");
                Equal(0, oldPersistent, "old persistent listener not copied to fatal button");
                Equal(0, oldClick, "old UIButton click listener not copied to fatal button");
                Equal(0, oldClickEnable, "old onClickEnable not copied to fatal button");
                Equal(0, oldReceiver, "old receiver not called by fatal button");


                Localization.isZHCN = false;
                var copyRect = (RectTransform)copyObject.transform;
                var copyPositionBefore = copyRect.anchoredPosition;
                ErrorRuntime.EnsureWindowButtons(tip);
                Equal(3, buttonParent.transform.childCount, "reopen does not duplicate buttons");
                True(ReferenceEquals(copyTransform, buttonParent.transform.Find("DSPCoreCopyButton")), "existing copy button reused");
                Equal("Copy", copyLabel.text, "copy label refreshed to English");
                Equal("Close", closeLabel.text, "close label refreshed to English");
                Equal(copyPositionBefore, copyRect.anchoredPosition, "reopen keeps both coordinates");
                Equal(0, copyObject.GetComponentsInChildren<Localizer>(true).Length, "reopen keeps copy localizers stripped");
                Equal(0, closeObject.GetComponentsInChildren<Localizer>(true).Length, "reopen keeps close localizers stripped");
                Equal(1, Localizer.ActiveSubscriptions, "reopen does not resubscribe localizers");

                errorText.text = "second incident";
                ErrorRuntime.EnsureWindowButtons(tip);
                errorText.text = "late details";
                Equal(1, DspCore.Errors.DiagnosticBuildCount, "refresh does not prepare or copy stale diagnostics");
                CopyAndClose(2, "late details");
                Equal(0, oldPersistent + oldClick + oldClickEnable + oldReceiver, "reopened buttons still isolate the reset action");

                templateData.label.text = "stale";
                Localizer.NotifyLanguageChanged();
                Equal("Reset", templateData.label.text, "template localizer still works after reopen");
                Equal("Copy", copyLabel.text, "template localizer cannot overwrite copy label");
                Equal("Close", closeLabel.text, "template localizer cannot overwrite close label");
                Equal(88, templateData.ui.data, "template data preserved");
                True(ReferenceEquals(receiver, templateData.ui.eventReceiver), "template receiver preserved");
                Equal(1, templateRoot.GetComponentsInChildren<Localizer>(true).Length, "template localizer preserved");
                templateData.button.onClick.Invoke();
                Equal(1, oldPersistent, "template persistent listener preserved");
                Equal(0, oldDoubleClick, "old double click not copied to fatal button");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(templateData.localizer);
                Localization.isZHCN = previousZh;
                Time.time = previousTime;
                GUIUtility.systemCopyBuffer = previousClipboard;
            }
        }

        private static (GameObject root, Button button, UIButton ui, Text label, Localizer localizer) CreateButtonTemplate(string text)
        {
            var root = new GameObject("reset-button");
            var button = root.AddComponent<Button>();
            var ui = root.AddComponent<UIButton>();
            ui.button = button;
            var labelObject = new GameObject("button-text");
            labelObject.transform.SetParent(root.transform);
            var label = labelObject.AddComponent<Text>();
            label.text = text;
            var localizer = labelObject.AddComponent<Localizer>();
            localizer.stringKey = "reset";
            localizer.translation = text;
            return (root, button, ui, label, localizer);
        }
    }

    internal static class UiCloneTestHelper
    {
        internal static GameObject Clone(GameObject source, Transform parent)
        {
            var clone = new GameObject(source.name);
            clone.SetActive(source.activeSelf);
            if (source.transform is RectTransform sourceRect && clone.transform is RectTransform cloneRect)
            {
                cloneRect.anchoredPosition = sourceRect.anchoredPosition;
            }

            var materials = source.renderer.sharedMaterials;
            clone.renderer.sharedMaterials = materials.Length == 0 ? [] : (Material[])materials.Clone();

            var sourceComponents = source.ExtraComponents;
            for (var i = 0; i < sourceComponents.Count; i++)
            {
                var clonedComponent = CloneComponent(sourceComponents[i]);
                if (clonedComponent == null) continue;
                clone.AttachComponent(clonedComponent);
                UnityEngine.Object.InvokeLifecycle(clonedComponent, "OnEnable");
            }

            for (var i = 0; i < clone.ExtraComponents.Count; i++)
            {
                if (clone.ExtraComponents[i] is UIButton uiButton)
                {
                    uiButton.button = clone.GetComponent<Button>();
                }
            }

            var children = source.transform.Children;
            for (var i = 0; i < children.Count; i++)
            {
                Clone(children[i].gameObject, clone.transform);
            }

            if (parent != null) clone.transform.SetParent(parent);
            return clone;
        }

        private static object? CloneComponent(object source)
        {
            switch (source)
            {
                case Button button:
                {
                    var clone = new Button { interactable = button.interactable, enabled = button.enabled };
                    foreach (var listener in button.onClick.Listeners) clone.onClick.AddListener(listener);
                    return clone;
                }
                case Slider slider:
                {
                    var clone = new Slider
                    {
                        enabled = slider.enabled,
                        interactable = slider.interactable
                    };
                    clone.maxValue = slider.maxValue;
                    clone.minValue = slider.minValue;
                    clone.SetValueWithoutNotify(slider.value);
                    return clone;
                }
                case UIButton uiButton:
                {
                    var clone = new UIButton
                    {
                        enabled = uiButton.enabled,
                        button = uiButton.button,
                        eventReceiver = uiButton.eventReceiver,
                        data = uiButton.data,
                        tips = uiButton.tips,
                        highlighted = uiButton.highlighted
                    };
                    uiButton.CopyListenersTo(clone);
                    return clone;
                }
                case UIComboBox comboBox:
                {
                    var clone = new UIComboBox
                    {
                        Items = new List<string>(comboBox.Items),
                        StartItemIndex = comboBox.StartItemIndex,
                        DropDownCount = comboBox.DropDownCount,
                        itemIndex = comboBox.itemIndex,
                        InitItemIndexSelf = comboBox.InitItemIndexSelf
                    };
                    return clone;
                }
                case Text text:
                    return new Text { enabled = text.enabled, text = text.text };
                case Localizer localizer:
                    return new Localizer
                    {
                        enabled = localizer.enabled,
                        stringKey = localizer.stringKey,
                        translation = localizer.translation
                    };
                case UIEventReceiver receiver:
                {
                    var clone = new UIEventReceiver { enabled = receiver.enabled, data = receiver.data };
                    receiver.CopyListenersTo(clone);
                    return clone;
                }
                default:
                    return null;
            }
        }
    }
}

namespace UnityEngine
{
    public static class GUIUtility
    {
        public static string systemCopyBuffer = string.Empty;
    }

    public class Component : UnityEngine.Object
    {
        internal GameObject? owner;

        public virtual GameObject gameObject
        {
            get => owner ??= new GameObject(this);
            internal set => owner = value;
        }

        public virtual Transform transform => gameObject.transform;
        public T? GetComponent<T>() where T : class => gameObject != null ? gameObject.GetComponent<T>() : null;

        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class
        {
            return gameObject?.GetComponentsInChildren<T>(includeInactive) ?? System.Array.Empty<T>();
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && (gameObject == null || gameObject.activeSelf);
    }

    public class MonoBehaviour : Behaviour
    {
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();
}

namespace UnityEngine.EventSystems
{
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData eventData); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData eventData); }
    public interface IScrollHandler { void OnScroll(PointerEventData eventData); }
    public struct RaycastResult { public GameObject? gameObject; }
    public sealed class EventSystem
    {
        public static EventSystem? current;
        public GameObject? currentSelectedGameObject;
        public bool alreadySelecting { get; set; }
        public void SetSelectedGameObject(GameObject? selected) => currentSelectedGameObject = selected;
    }

    public class PointerEventData
    {
        public enum InputButton
        {
            Left,
            Right,
            Middle
        }

        public InputButton button;
        public Vector2 scrollDelta;
        public RaycastResult pointerCurrentRaycast;
        public bool used;
        public void Use() => used = true;
    }
}

namespace UnityEngine.UI
{
    public class Button : Behaviour
    {
        public class ButtonClickedEvent
        {
            private readonly List<UnityAction> listeners = new();

            public IReadOnlyList<UnityAction> Listeners => listeners;

            public void AddListener(UnityAction call)
            {
                listeners.Add(call);
            }

            public void RemoveAllListeners()
            {
                listeners.Clear();
            }

            public void Invoke()
            {
                var snapshot = listeners.ToArray();
                for (var i = 0; i < snapshot.Length; i++) snapshot[i]();
            }
        }

        public bool interactable = true;
        public ButtonClickedEvent onClick { get; set; } = new();
    }

    public class Text : Behaviour
    {
        public string name { get => gameObject.name; set => gameObject.name = value; }
        public bool raycastTarget;
        public string text = string.Empty;
        public int fontSize = 14;
        public FontStyle fontStyle;
        public Font? font;
        public TextAnchor alignment;
        public bool supportRichText = true;
        public bool resizeTextForBestFit;
        public Color color = Color.white;
        public RectTransform rectTransform { get; } = new RectTransform();

        public float preferredWidth => string.IsNullOrEmpty(text) ? 0f : text.Length * fontSize * 0.5f;

        public float preferredHeight
        {
            get
            {
                if (string.IsNullOrEmpty(text)) return 0f;
                int lines = 0;
                foreach (string line in text.Split('\n'))
                {
                    lines += Math.Max(1, (line.Length + 19) / 20);
                }
                return lines * fontSize * 1.2f;
            }
        }
    }
}

namespace DSPCore
{
    public class UIEventReceiver : MonoBehaviour
    {
        public int data;
        public event Action<int>? onClick;
        public event Action<int>? onRightClick;
        public event Action<int, PointerEventData.InputButton>? onMouseDown;
        public event Action<int, PointerEventData>? onMouseUp;

        internal void CopyListenersTo(UIEventReceiver target)
        {
            target.onClick = onClick;
            target.onRightClick = onRightClick;
            target.onMouseDown = onMouseDown;
            target.onMouseUp = onMouseUp;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) onClick?.Invoke(data);
            else if (eventData.button == PointerEventData.InputButton.Right) onRightClick?.Invoke(data);
        }

        public void OnPointerDown(PointerEventData eventData) => onMouseDown?.Invoke(data, eventData.button);

        public void OnPointerUp(PointerEventData eventData) => onMouseUp?.Invoke(data, eventData);
    }

    public class UIButton : MonoBehaviour
    {
        public enum ItemTipType
        {
            None,
            Other,
            Item,
            Recipe
        }

        public struct Transition
        {
            public Color mouseoverColor;
            public Color pressedColor;
            public Color normalColor;
        }

        public struct TipSettings
        {
            public int itemId;
            public int itemCount;
            public int itemInc;
            public ItemTipType type;
            public bool topLevel;
            public string? tipTitle;
            public string? tipText;
            public float delay;
            public int corner;
            public Vector2 offset;
        }

        public Button? button = new();
        public bool isPointerEnter;
        public UIEventReceiver? eventReceiver;
        public int data;
        public TipSettings tips;
        public Transition[] transitions = { new Transition() };
        public void RefreshTransitionsImmediately()
        {
        }
        public void UpdateTip()
        {
        }
        public bool highlighted;

        public event Action<int, PointerEventData.InputButton>? onMouseDown;
        public event Action<int>? onClick;
        public event Action<int>? onDoubleClick;
        public event Action<int>? onRightClick;
        public event Action<int, bool>? onClickEnable;

        private float lastClickTime = -1f;

        internal void CopyListenersTo(UIButton target)
        {
            target.onMouseDown = onMouseDown;
            target.onClick = onClick;
            target.onDoubleClick = onDoubleClick;
            target.onRightClick = onRightClick;
            target.onClickEnable = onClickEnable;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            var flag = button == null || (button.isActiveAndEnabled && button.interactable);
            if (flag && eventReceiver != null) eventReceiver.OnPointerClick(eventData);
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                if (Math.Abs(Time.time - lastClickTime) < 0.25f)
                {
                    if (flag) onDoubleClick?.Invoke(data);
                    lastClickTime = -1f;
                }
                else
                {
                    lastClickTime = Time.time;
                }

                if (flag) onClick?.Invoke(data);
                onClickEnable?.Invoke(data, flag);
            }
            else if (eventData.button == PointerEventData.InputButton.Right && flag)
            {
                onRightClick?.Invoke(data);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            var flag = button == null || (button.isActiveAndEnabled && button.interactable);
            if (!flag) return;
            eventReceiver?.OnPointerDown(eventData);
            if (eventData.button == PointerEventData.InputButton.Left) onMouseDown?.Invoke(data, eventData.button);
        }
    }

    public class Localizer : MonoBehaviour
    {
        public string stringKey = string.Empty;
        public string translation = string.Empty;
        public int RefreshCount;

        private bool subscribed;
        private static event Action? LanguageChanged;

        public static int ActiveSubscriptions { get; private set; }

        internal static void ResetForTests()
        {
            LanguageChanged = null;
            ActiveSubscriptions = 0;
        }

        internal static void NotifyLanguageChanged() => LanguageChanged?.Invoke();

        public void OnEnable()
        {
            if (subscribed) return;
            subscribed = true;
            ActiveSubscriptions++;
            LanguageChanged += Refresh;
        }

        public void OnDisable()
        {
            if (!subscribed) return;
            subscribed = false;
            ActiveSubscriptions--;
            LanguageChanged -= Refresh;
        }

        public void Refresh()
        {
            RefreshCount++;
            var text = gameObject?.GetComponent<Text>();
            if (text != null && !string.IsNullOrEmpty(stringKey))
            {
                text.text = string.IsNullOrEmpty(translation) ? stringKey : translation;
            }
        }
    }

    public class UIFatalErrorTip
    {
        public UIButton resetButton = null!;
        public Text errorLogText = null!;
        public int CloseCount;

        public void _Close()
        {
            CloseCount++;
        }

        public void _OnOpen()
        {
        }

        public void ShowError(string errorString, string stackTrace)
        {
        }

        public void ShowAssertionFailed(string errorString, string stackTrace)
        {
        }
    }
}
