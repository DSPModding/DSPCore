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

        public Text AddText(float x, float y, RectTransform parent, string label, int fontSize = 15,
            string objName = "label")
        {
            return CreateLabel(x, y, parent, label, fontSize, objName);
        }

        public UIButton AddButton(float x, float y, float width, RectTransform parent, string text, int fontSize,
            string objName, Action onClick = null)
        {
            if (onClick != null) RecordedActions[objName] = onClick;
            var button = new GameObject(objName, typeof(UIButton));
            button.transform.SetParent(parent, false);
            var label = new GameObject("button-text", typeof(Text));
            label.transform.SetParent(button.transform, false);
            label.GetComponent<Text>().text = text;
            return button.GetComponent<UIButton>();
        }


        public UIButton AddTipsButton(float x, float y, RectTransform parent, string tipTitle, string tipContent,
            string objName = "tips-button")
        {
            return new UIButton();
        }

        public UiComboBox AddComboBox(float x, float y, RectTransform parent, int fontSize = 15)
        {
            return UiComboBox.CreateComboBox(x, y, parent);
        }

        public UiImageButton AddImageButton(float x, float y, RectTransform parent, Proto proto = null,
            string objName = "image-button")
        {
            return new UiImageButton();
        }

        public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, ConfigEntry<bool> config,
            string label = "", int fontSize = 15)
        {
            return MakeCheckBox();
        }

        public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, OptionEntry<bool> option,
            string label = "", int fontSize = 15, Action<bool> onChanged = null)
        {
            return MakeCheckBox();
        }

        public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config,
            ValueMapper<T> valueMapper, string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(float x, float y, RectTransform parent, ConfigEntry<T> config, T[] valueList,
            string format = "G", float width = 0f)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option,
            ValueMapper<T> mapper, string format = "G", float width = 0f, Action<T> onChanged = null)
        {
            return MakeSlider(width);
        }

        public UiSlider AddSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option, T[] valueList,
            string format = "G", float width = 0f, Action<T> onChanged = null)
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

        public InputField AddInputField(float x, float y, RectTransform parent, string text = "",
            int fontSize = 13, string objName = "input")
        {
            return null;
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
