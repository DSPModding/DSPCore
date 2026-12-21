#nullable disable
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore
{
    public sealed partial class UIRoot : UnityEngine.Object { }

    public class ManualBehaviour : MonoBehaviour
    {
        public bool active { get; protected set; }
        public object data;
        public bool destroyed { get; protected set; }
        public string name
        {
            get => gameObject.name;
            set => gameObject.name = value;
        }

        public void _Create() => _OnCreate();
        protected virtual void _OnCreate() { }

        public void _Init(object value)
        {
            data = value;
            _OnInit();
        }

        protected virtual void _OnInit() { }

        public void _Open()
        {
            active = true;
            _OnOpen();
        }

        protected virtual void _OnOpen() { }

        public void _Close()
        {
            if (!active) return;
            active = false;
            _OnClose();
        }

        protected virtual void _OnClose() { }

        public void _Update() => _OnUpdate();
        protected virtual void _OnUpdate() { }

        public void _Free() => _OnFree();
        protected virtual void _OnFree() { }

        public void _Destroy()
        {
            destroyed = true;
            _OnDestroy();
        }

        protected virtual void _OnDestroy() { }
    }

    public class UiWindow : ManualBehaviour
    {
        public event Action OnFree;

        internal static void InitBaseObject() { }

        internal ModContext Owner { get; private set; }

        internal static T InstantiateWindow<T>(string name, string title, ModContext owner) where T : UiWindow
        {
            var win = (T)Activator.CreateInstance(typeof(T), true);
            win.gameObject.name = name;
            win.Owner = owner;
            win._Create();
            if (UiWindowManager.Initialized) win._Init(win.data);
            return win;
        }

        protected override void _OnFree()
        {
            OnFree?.Invoke();
            base._OnFree();
        }

        public virtual void TryClose() => _Close();
        public virtual bool IsWindowFunctional() => true;
        public void Open()
        {
            _Open();
            transform.SetAsLastSibling();
        }
        public void Close() => _Close();
        public void SetTitle(string title) { }

        internal static Text CreateLabel(float x, float y, RectTransform parent, string label, int fontSize = 15,
            string objName = "label")
        {
            var text = new Text { text = label ?? string.Empty, fontSize = fontSize };
            text.rectTransform.sizeDelta = new Vector2(text.preferredWidth + 8f, text.preferredHeight + 8f);
            return text;
        }

        public Text AddText(RectTransform parent, float x, float y, string label, int fontSize = 15,
            string objName = "label")
        {
            return CreateLabel(x, y, parent, label, fontSize, objName);
        }

        public UIButton AddButton(RectTransform parent, float x, float y, string text = "", Action onClick = null,
            float width = 150f, int fontSize = 16, string objName = "button")
        {
            if (onClick != null) RecordedActions[objName] = onClick;
            var button = new GameObject(objName, typeof(UIButton));
            button.transform.SetParent(parent, false);
            var label = new GameObject("button-text", typeof(Text));
            label.transform.SetParent(button.transform, false);
            label.GetComponent<Text>().text = text;
            return button.GetComponent<UIButton>();
        }

        public UIButton AddTipsButton(RectTransform parent, float x, float y, string tipTitle, string tipContent,
            string objName = "tips-button")
        {
            return new UIButton();
        }

        public UiComboBox AddComboBox(RectTransform parent, float x, float y, int fontSize = 15)
        {
            return UiComboBox.CreateComboBox(parent, x, y);
        }

        public UiImageButton AddImageButton(RectTransform parent, float x, float y, Proto proto = null,
            string objName = "image-button")
        {
            return new UiImageButton();
        }

        public UiCheckBox AddCheckBox(RectTransform parent, float x, float y, ConfigEntry<bool> config,
            string label = "", int fontSize = 15)
        {
            return MakeCheckBox();
        }

        public UiCheckBox AddCheckBox(RectTransform parent, float x, float y, OptionEntry<bool> option,
            string label = "", Action<bool> onChanged = null, int fontSize = 15)
        {
            return MakeCheckBox();
        }

        public UiSlider AddSlider<T>(RectTransform parent, float x, float y, ConfigEntry<T> config,
            ValueMapper<T> valueMapper, string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(RectTransform parent, float x, float y, ConfigEntry<T> config, T[] valueList,
            string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option,
            ValueMapper<T> valueMapper, Action<T> onChanged = null, string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option, T[] valueList,
            Action<T> onChanged = null, string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        private static UiCheckBox MakeCheckBox()
        {
            var checkbox = new UiCheckBox
            {
                RectTrans = new RectTransform(),
                LabelText = new Text()
            };
            return checkbox;
        }

        private static UiSlider MakeSlider(float width)
        {
            var slider = new UiSlider
            {
                RectTrans = new RectTransform(),
                LabelText = new Text()
            };
            slider.RectTrans.sizeDelta = new Vector2(width, 20f);
            return slider;
        }

        public class ValueMapper<T>
        {
        }

        public InputField AddInputField(RectTransform parent, float x, float y, string text = "",
            Action<string> onChanged = null, Action<string> onEditEnd = null, int fontSize = 16, string objName = "input")
        {
            var input = new GameObject(objName, typeof(InputField)).GetComponent<InputField>();
            input.transform.SetParent(parent, false);
            input.SetTextWithoutNotify(text);
            if (onChanged != null) input.onValueChanged.AddListener(onChanged);
            if (onEditEnd != null) input.onEndEdit.AddListener(onEditEnd);
            return input;
        }

        public readonly Dictionary<string, Action> RecordedActions = new();
    }
}

namespace UnityEngine.UI
{
    public class InputField : Behaviour
    {
        public string text = string.Empty;
        public Text textComponent;
        public Text placeholder;
        public Image targetGraphic;
        public bool isFocused;
        public bool wasCanceled;
        public readonly SubmitEvent onValueChanged = new();
        public readonly SubmitEvent onEndEdit = new();
        public void SetTextWithoutNotify(string value) => text = value;
        public sealed class SubmitEvent
        {
            private event Action<string> listeners;
            public void AddListener(Action<string> callback) => listeners += callback;
            public void Invoke(string value) => listeners?.Invoke(value);
        }

    }
}
