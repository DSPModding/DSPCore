using UnityEngine;
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum KeyCode
    {
        None = 0,
        Tab = 9,
        J = 106,
        K = 107,
        L = 108,
        P = 112,
        F1 = 282,
        F8 = 289,
        F10 = 291,
        RightShift = 303,
        LeftShift = 304,
        RightControl = 305,
        LeftControl = 306,
        RightAlt = 307,
        LeftAlt = 308
    }

    public static class Input
    {
        private static readonly HashSet<KeyCode> Held = new();
        private static readonly HashSet<KeyCode> Down = new();
        private static readonly HashSet<KeyCode> Up = new();
        public static Vector2 mouseScrollDelta;
        public static Vector3 mousePosition;

        public static void Reset()
        {
            Held.Clear();
            Down.Clear();
            Up.Clear();
            mouseScrollDelta = new Vector2(0f, 0f);
            mousePosition = new Vector3(0f, 0f, 0f);
        }

        public static void ClearFrame()
        {
            Down.Clear();
            Up.Clear();
        }

        public static void Hold(KeyCode key) => Held.Add(key);

        public static void Press(KeyCode key)
        {
            Down.Add(key);
            Held.Add(key);
        }

        public static void Release(KeyCode key)
        {
            Held.Remove(key);
            Up.Add(key);
        }

        public static bool GetKey(KeyCode key) => Held.Contains(key);

        public static bool GetKeyDown(KeyCode key) => Down.Contains(key);

        public static bool GetKeyUp(KeyCode key) => Up.Contains(key);

        public static float GetAxis(string axisName) => 0f;
    }
}

namespace DSPCore
{
    public enum ECombineKeyAction
    {
        OnceClick,
        DoubleClick,
        LongPress,
        Drag
    }

    public struct CombineKey
    {
        public int keyCode;
        public byte modifier;
        public bool modifierExact;
        public ECombineKeyAction action;
        public bool noneKey;

        public CombineKey(int keyCode, byte modifier, ECombineKeyAction action, bool noneKey)
        {
            this.keyCode = keyCode;
            this.modifier = (byte)(modifier & 7);
            this.action = action;
            this.noneKey = noneKey;
            modifierExact = modifier < 8;
        }

        public bool IsNull() => keyCode == 0 && modifier == 0 && !noneKey;

        public bool IsNone() => keyCode == 0 && modifier == 0 && noneKey;

        public bool GetKey()
        {
            if (keyCode < 1000)
            {
                if (keyCode == 0) return modifier > 0 && ModifierMatch();
                return ModifierMatch() && Input.GetKey((KeyCode)keyCode);
            }

            return ModifierMatch() && MouseWheelDown();
        }

        public bool GetKeyDown()
        {
            if (keyCode < 1000)
            {
                if (keyCode == 0) return modifier > 0 && ModifierDownMatch();
                return ModifierMatch() && Input.GetKeyDown((KeyCode)keyCode);
            }

            return ModifierMatch() && MouseWheelDown();
        }

        public bool GetKeyUp()
        {
            if (keyCode >= 1000) return false;
            var parts = 0;
            var released = 0;
            var held = 0;
            if ((modifier & 1) > 0)
            {
                parts++;
                if (Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift)) released++;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) held++;
            }
            if ((modifier & 2) > 0)
            {
                parts++;
                if (Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl)) released++;
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) held++;
            }
            if ((modifier & 4) > 0)
            {
                parts++;
                if (Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt)) released++;
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) held++;
            }
            if (keyCode > 0)
            {
                parts++;
                if (Input.GetKeyUp((KeyCode)keyCode)) released++;
                if (Input.GetKey((KeyCode)keyCode)) held++;
            }
            return released >= 1 && held + released == parts;
        }

        public string ToTokenString(int flag) => ((KeyCode)keyCode).ToString();

        private bool MouseWheelDown()
        {
            var axis = Input.GetAxis("Mouse Wheel");
            return keyCode == 1001 && axis > 0f;
        }

        private bool ModifierMatch()
        {
            var current = CurrentModifiers();
            return modifierExact ? current == modifier : (current & modifier) == modifier;
        }

        private bool ModifierDownMatch()
        {
            var down = CurrentModifiersDown();
            return modifierExact ? down == modifier : (down & modifier) == modifier;
        }

        private static int CurrentModifiers()
        {
            var current = 0;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) current |= 1;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) current |= 2;
            if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) current |= 4;
            return current;
        }

        private static int CurrentModifiersDown()
        {
            var down = 0;
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) down |= 1;
            if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)) down |= 2;
            if (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt)) down |= 4;
            return down;
        }
    }

    public struct BuiltinKey
    {
        public string name;
        public int id;
        public CombineKey key;
        public bool canOverride;
        public int conflictGroup;

        public BuiltinKey(
            string name,
            int id,
            int keyCode,
            byte modifier,
            ECombineKeyAction action,
            bool noneKey,
            bool canOverride,
            int conflictGroup)
        {
            this.name = name;
            this.id = id;
            key = new CombineKey(keyCode, modifier, action, noneKey);
            this.canOverride = canOverride;
            this.conflictGroup = conflictGroup;
        }
    }

    public sealed class KeyConfig
    {
        public BuiltinKey[] builtinKeys = Array.Empty<BuiltinKey>();
    }

    public sealed class GameOption
    {
        public CombineKey[] overrideKeys = Array.Empty<CombineKey>();
        public bool[] overrideKeysChanged = Array.Empty<bool>();

        public void InitKeys()
        {
        }

        public void FreeKeys()
        {
        }

        public void SetDefaultKeys()
        {
        }

        public void ImportXML(string xmlPath)
        {
        }

        public void ExportXML(System.Xml.XmlWriter writer)
        {
        }

        public void Apply()
        {
        }
    }

    public static class VFInput
    {
        public static CombineKey[] override_keys = Array.Empty<CombineKey>();
        public static bool inScreen;
        public static bool readyToBuild;
        public static bool inputing;
    }

    public sealed class UIFunctionPanel
    {
        public UnityEngine.RectTransform bgTrans = new();
        public UnityEngine.RectTransform sandboxRect = new();
    }

    public static class UIGridSplit
    {
        public static bool opened;
    }

    public sealed partial class UIBuildMenu
    {
        public static ItemProto[,] protos = new ItemProto[16, 13];
        public static bool staticLoaded = true;

        public int currentCategory;
        public bool isAnyCategoryUnlocked;
        public int ClickCount;
        public UnityEngine.GameObject childGroup = new("childGroup");
        public UIButton[] childButtons = Array.Empty<UIButton>();
        public UnityEngine.UI.Image[] childIcons = Array.Empty<UnityEngine.UI.Image>();
        public UnityEngine.UI.Text[] childNumTexts = Array.Empty<UnityEngine.UI.Text>();
        public UnityEngine.Behaviour[] childTips = Array.Empty<UnityEngine.Behaviour>();

        public static void StaticLoad()
        {
        }

        public void _OnOpen()
        {
        }

        public void _OnClose()
        {
        }

        public void _OnUpdate()
        {
        }

        public void OnChildButtonClick(int index)
        {
            ClickCount++;
        }

        public bool CategoryUnlocked(int category) => true;

        public T? GetComponentInParent<T>()
            where T : class => null;
    }

    public sealed class UIKeyEntry
    {
    }

    public sealed partial class UIOptionWindow : UnityEngine.Object
    {
        private UIKeyEntry[] keyEntries = Array.Empty<UIKeyEntry>();
        public UnityEngine.GameObject? entryPrefab;
        public UnityEngine.RectTransform? keyScrollContentRect;
        public string? nameInput;
        public UnityEngine.Transform? panel;

        public static implicit operator bool(UIOptionWindow? window) => window != null;

        public void _OnOpen()
        {
        }

        public UIKeyEntry CreateKeyEntry(int index, BuiltinKey key) => new();
    }

    public sealed partial class UIGame
    {
        public Replicator replicator = new();
    }

    public sealed class Replicator
    {
        public bool isInstantItem;
    }

    public sealed partial class UIRoot
    {
        public static UIRoot instance = new();
        public UIGame uiGame = new();
    }

    public sealed record PickerRequest(
        PickerKind Kind,
        string OwnerModGuid,
        Func<object, bool>? Filter = null,
        bool ShowLocked = false,
        bool ShowAll = false,
        Action<object?>? OnReturn = null);

    internal static class Pickers
    {
        public static PickerRequest? LastRequest;

        public static void Open(PickerRequest request) => LastRequest = request;

        public static void ResetForTests() => LastRequest = null;
    }
}
