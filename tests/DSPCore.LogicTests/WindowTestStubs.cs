#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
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

        public static void InitBaseObject() { }

        public static T Create<T>(string name, string title = "") where T : UiWindow
        {
            var win = (T)Activator.CreateInstance(typeof(T), true);
            win.gameObject.name = name;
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

        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();

        public UIButton AddButton(float x, float y, float width, RectTransform parent, string text, int fontSize,
            string objName, UnityAction onClick = null)
        {
            if (onClick != null) RecordedActions[objName] = onClick;
            return new UIButton();
        }

        public InputField AddInputField(float x, float y, RectTransform parent, string text = "",
            int fontSize = 13, string objName = "input")
        {
            return null;
        }

        public readonly Dictionary<string, UnityAction> RecordedActions = new();
    }

    public class UiComboBox
    {
        public static void InitBaseObject() { }
    }

    public class UiCornerComboBox
    {
        public static void InitBaseObject() { }
    }

    public class UiFlatButton
    {
        public static void InitBaseObject() { }
    }

    public class UiImageButton
    {
        public static void InitBaseObject() { }
    }
}

namespace UnityEngine.UI
{
    public class InputField : Behaviour
    {
        public string text = string.Empty;

        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    }
}
