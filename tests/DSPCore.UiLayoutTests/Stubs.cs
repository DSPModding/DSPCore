using System;
using System.Collections.Generic;
using System.Linq;

namespace BepInEx
{
    public class BaseUnityPlugin : UnityEngine.MonoBehaviour
    {
    }

    public sealed class PluginMetadata
    {
        public string GUID { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public sealed class PluginInfo
    {
        public PluginMetadata Metadata { get; set; } = new();
        public BaseUnityPlugin? Instance { get; set; }
        public string Location { get; set; } = string.Empty;
    }

    public static class Paths
    {
        public static string ConfigPath { get; set; } = System.IO.Path.GetTempPath();
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static Dictionary<string, BepInEx.PluginInfo> PluginInfos { get; } = new();
    }
}

namespace UnityEngine
{
    public class Object
    {
        private string objectName = string.Empty;

        public virtual string name
        {
            get => objectName;
            set => objectName = value ?? string.Empty;
        }

        public bool Destroyed { get; internal set; }

        public static implicit operator bool([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] Object? obj) => obj != null && !obj.Destroyed;

        public static void Destroy(Object target) => DestroyImmediate(target);

        public static void DestroyImmediate(Object target)
        {
            if (target == null || target.Destroyed) return;
            if (target is GameObject go)
            {
                go.MarkDestroyed();
                go.transform.SetParent(null, false);
                return;
            }
            if (target is Transform transform)
            {
                transform.MarkDestroyed();
                transform.SetParent(null, false);
                return;
            }
            target.Destroyed = true;
        }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; } = null!;

        public virtual Transform transform => gameObject.transform;

        public override string name
        {
            get => gameObject != null ? gameObject.name : base.name;
            set
            {
                if (gameObject != null) gameObject.name = value;
                else base.name = value;
            }
        }

        public T? GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T? GetComponentInChildren<T>(bool includeInactive = false) where T : class => gameObject.GetComponentInChildren<T>(includeInactive);

        public T[] GetComponentsInParent<T>(bool includeInactive = false) where T : class
        {
            var found = new List<T>();
            Transform? current = transform;
            while (current != null)
            {
                if (includeInactive || current.gameObject.activeSelf)
                {
                    if (current.gameObject.GetComponent<T>() is T match) found.Add(match);
                }
                current = current.parent;
            }
            return found.ToArray();
        }

        internal virtual void MarkDestroyed() => Destroyed = true;
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && (gameObject == null || gameObject.activeSelf);
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public sealed class Font : Object
    {
    }

    public class Transform : Component
    {
        private readonly List<Transform> children = new();

        public Transform? parent { get; private set; }
        public int childCount => children.Count;

        public override Transform transform => this;

        public Transform GetChild(int index) => children[index];
        public Transform? Find(string path) => null;

        public void SetParent(Transform? parent, bool worldPositionStays)
        {
            if (ReferenceEquals(this.parent, parent)) return;
            this.parent?.children.Remove(this);
            this.parent = parent;
            if (parent != null && !parent.children.Contains(this)) parent.children.Add(this);
        }

        public void SetParent(Transform? parent) => SetParent(parent, true);

        internal IReadOnlyList<Transform> Children => children;

        internal override void MarkDestroyed()
        {
            Destroyed = true;
            for (int i = 0; i < children.Count; i++) children[i].MarkDestroyed();
        }
    }

    public class RectTransform : Transform
    {
        public enum Axis
        {
            Horizontal,
            Vertical
        }

        public Vector2 anchorMin;
        public Vector2 anchorMax;
        public Vector2 pivot;
        public Vector2 sizeDelta;
        public Vector2 offsetMin;
        public Vector2 offsetMax;
        public Vector3 localPosition;

        public Rect rect => new Rect(0f, 0f, sizeDelta.x, sizeDelta.y);

        public void SetSizeWithCurrentAnchors(Axis axis, float size)
        {
            sizeDelta = axis == Axis.Horizontal ? new Vector2(size, sizeDelta.y) : new Vector2(sizeDelta.x, size);
        }
    }

    public sealed class GameObject : Object
    {
        private readonly List<Component> components = new();
        private readonly List<object> extra = new();

        public Transform transform { get; }

        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf;

        public GameObject(string name = "", params Type[]? components)
        {
            this.name = name ?? string.Empty;
            transform = new RectTransform { gameObject = this };
            if (components == null) return;
            foreach (var type in components)
            {
                if (type == null || type == typeof(Transform) || type == typeof(RectTransform)) continue;
                if (Activator.CreateInstance(type) is Component component)
                {
                    component.gameObject = this;
                    this.components.Add(component);
                }
            }
        }

        public void SetActive(bool active) => activeSelf = active;

        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T { gameObject = this };
            components.Add(component);
            return component;
        }

        public T? GetComponent<T>() where T : class
        {
            if (transform is T transformMatch) return transformMatch;
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] is T match) return match;
            }
            for (int i = 0; i < extra.Count; i++)
            {
                if (extra[i] is T match) return match;
            }
            return null;
        }

        public T? GetComponentInChildren<T>(bool includeInactive = false) where T : class
        {
            var found = new List<T>();
            CollectComponents(found, includeInactive);
            return found.Count > 0 ? found[0] : null;
        }

        internal void AddExtra(object value) => extra.Add(value);

        private void CollectComponents<T>(List<T> found, bool includeInactive) where T : class
        {
            if (!includeInactive && !activeSelf) return;
            if (transform is T transformMatch) found.Add(transformMatch);
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] is T match) found.Add(match);
            }
            for (int i = 0; i < extra.Count; i++)
            {
                if (extra[i] is T match) found.Add(match);
            }
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.gameObject != null) child.gameObject.CollectComponents(found, includeInactive);
            }
        }

        internal void MarkDestroyed()
        {
            Destroyed = true;
            transform.MarkDestroyed();
            for (int i = 0; i < components.Count; i++) components[i].MarkDestroyed();
            for (int i = 0; i < extra.Count; i++)
            {
                if (extra[i] is Object obj) obj.Destroyed = true;
            }
        }
    }

    public sealed class Sprite : Object
    {
        public Texture2D texture { get; }
        public Rect textureRect { get; }

        private Sprite(Texture2D texture)
        {
            this.texture = texture;
            textureRect = new Rect(0f, 0f, texture.width, texture.height);
        }

        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit) => new(texture);
    }

    public sealed class Texture2D : Object
    {
        public int width { get; set; }
        public int height { get; set; }

        public Texture2D(int width, int height, TextureFormat format, bool mipChain)
        {
            this.width = width;
            this.height = height;
        }

        public void ReadPixels(Rect source, int destX, int destY, bool recalculateMipMaps)
        {
        }
    }

    public sealed class RenderTexture : Object
    {
        public static RenderTexture? active { get; set; }

        public static RenderTexture GetTemporary(int width, int height, int depth, RenderTextureFormat format, RenderTextureReadWrite readWrite) => new();

        public static void ReleaseTemporary(RenderTexture texture)
        {
        }
    }

    public static class Graphics
    {
        public static void Blit(Texture2D source, RenderTexture destination, Vector2 scale, Vector2 offset)
        {
        }
    }

    public static class ImageConversion
    {
        public static byte[] EncodeToPNG(Texture2D texture) => Array.Empty<byte>();
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string html, out Color color)
        {
            color = Color.white;
            return !string.IsNullOrWhiteSpace(html) && html.StartsWith("#", StringComparison.Ordinal);
        }

        public static string ToHtmlStringRGBA(Color color) => "FFFFFFFF";
    }

    public readonly struct Rect
    {
        public Rect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float x => X;
        public float y => Y;
        public float width => Width;
        public float height => Height;
        public float xMin => X;
        public float yMin => Y;
        public float xMax => X + Width;
        public float yMax => Y + Height;
    }

    public readonly struct Vector2
    {
        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public float x { get; }
        public float y { get; }
        public static Vector2 zero => new(0f, 0f);
        public static Vector2 one => new(1f, 1f);
        public static Vector2 operator +(Vector2 left, Vector2 right) => new(left.x + right.x, left.y + right.y);
        public static Vector2 operator -(Vector2 left, Vector2 right) => new(left.x - right.x, left.y - right.y);
    }

    public readonly struct Vector3
    {
        public Vector3(float x, float y, float z = 0f)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public float x { get; }
        public float y { get; }
        public float z { get; }
    }

    public readonly record struct Color(float R, float G, float B, float A = 1f)
    {
        public float r => R;
        public float g => G;
        public float b => B;
        public float a => A;
        public static Color white => new(1f, 1f, 1f, 1f);
    }

    public enum TextureFormat
    {
        RGBA32,
        ARGB32
    }

    public enum RenderTextureFormat
    {
        ARGB32
    }

    public enum RenderTextureReadWrite
    {
        sRGB
    }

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
}

namespace UnityEngine.UI
{
    public class Graphic : Behaviour
    {
        public Color color = Color.white;
        public bool raycastTarget = true;
    }

    public class Image : Graphic
    {
        public Sprite? sprite;
    }

    public class Text : Graphic
    {
        public string text = string.Empty;
        public int fontSize = 14;
        public TextAnchor alignment;
        public bool supportRichText = true;
        public Font? font;
    }

    public class Selectable : Behaviour
    {
    }

    public class Button : Selectable
    {
        public Graphic? targetGraphic;
    }

    public class InputField : Selectable
    {
        public Graphic? targetGraphic;
        public Text? textComponent;
        public Text? placeholder;
        public string text = string.Empty;
    }

    public class Toggle : Selectable
    {
    }

    public class Slider : Selectable
    {
        public bool wholeNumbers;
    }

    public class Dropdown : Selectable
    {
    }

    public sealed class RectOffset
    {
        public int left, right, top, bottom;

        public RectOffset(int left, int right, int top, int bottom)
        {
            this.left = left;
            this.right = right;
            this.top = top;
            this.bottom = bottom;
        }

        public RectOffset() : this(0, 0, 0, 0)
        {
        }
    }

    public class LayoutGroup : Behaviour
    {
        public RectOffset padding = new();
    }

    public class GridLayoutGroup : LayoutGroup
    {
        public Vector2 spacing;
        public Vector2 cellSize;
    }

    public class HorizontalOrVerticalLayoutGroup : LayoutGroup
    {
        public float spacing;
    }

    public class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup
    {
    }

    public class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup
    {
    }

    public class ContentSizeFitter : Behaviour
    {
    }
}

namespace DSPCore
{
    public class UiWindow : UnityEngine.MonoBehaviour
    {
        public UnityEngine.RectTransform Content => (UnityEngine.RectTransform)transform;
        public string Title { get; private set; } = string.Empty;
        internal ModContext? Owner { get; set; }
        internal string LayoutTitle => Title;
        internal bool HasLayoutSize { get; set; }

        public void SetTitle(string title)
        {
            Title = title ?? string.Empty;
        }
    }

    public sealed class UiDualNavWindow : UiWindow
    {
        public UnityEngine.RectTransform? VisiblePanelRoot { get; set; }
    }

    internal static class UiWindowManager
    {
        internal static readonly List<UiWindow> Windows = new();

        internal static IEnumerable<UiWindow> LiveWindows()
        {
            return Windows;
        }
    }

    internal static class UIRealtimeTip
    {
        public static string LastText { get; private set; } = string.Empty;
        public static bool LastIsWarning { get; private set; }

        public static void Popup(string text, bool isWarning, int delay)
        {
            LastText = text ?? string.Empty;
            LastIsWarning = isWarning;
        }
    }

    internal static class OptionText
    {
        public const string PanelLoaded = "DSPCore.Options.PanelLoaded";
        public const string PanelFailed = "DSPCore.Options.PanelFailed";
    }

    internal static class StringTranslateExtensions
    {
        public static string Translate(this string key) => key ?? string.Empty;
    }

    internal static class ModResources
    {
        public static string? ThrowOnKey;

        public static string Translate(string key, string? language = null, string? fallback = null)
        {
            if (ThrowOnKey != null && key == ThrowOnKey) throw new InvalidOperationException("forced translation failure");
            return fallback ?? key;
        }
    }

    internal sealed class OptionEntry<T>
    {
        public T Value { get; set; } = default!;
    }

    internal sealed class OptionSection
    {
        public static OptionEntry<bool>? Last;

        public OptionEntry<bool> BindBool(string key, bool defaultValue, string description)
        {
            Last = new OptionEntry<bool> { Value = defaultValue };
            return Last;
        }
    }

    public sealed class ModContext
    {
        public ModContext(string guid)
        {
            Guid = guid;
        }

        public string Guid { get; }
    }

    internal sealed class UiLayoutLocalizationEntry
    {
        public string Key { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    internal sealed class UiLayoutResources
    {
        public IEnumerable<UiLayoutLocalizationEntry> GetLocalizations() => Array.Empty<UiLayoutLocalizationEntry>();
        public IEnumerable<UiLayoutLocalizationEntry> GetLocalizationOverrides() => Array.Empty<UiLayoutLocalizationEntry>();
    }

    internal sealed class UiLayoutTestLogger
    {
        public readonly List<string> Warnings = new();
        public readonly List<string> Errors = new();

        public void LogWarning(string message) => Warnings.Add(message);
        public void LogError(string message) => Errors.Add(message);
    }

    public static class DspCore
    {
        internal static UiLayoutResources Resources { get; } = new();
        internal static UiLayoutTestLogger Logger { get; } = new();
    }

    internal sealed class UIRoot
    {
        public static UIRoot instance { get; } = new();
        public UiGameStub uiGame { get; } = new();
    }

    internal sealed class UiGameStub
    {
        public AssemblerWindowStub assemblerWindow { get; } = new();
    }

    internal sealed class AssemblerWindowStub
    {
        public UnityEngine.UI.Text stateText { get; } = new() { font = new UnityEngine.Font() };
    }
}
