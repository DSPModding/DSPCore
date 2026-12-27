using System.Collections.Generic;

namespace UnityEngine;

public sealed class Sprite : Object
{
    public Texture2D Texture { get; }

    public Texture2D texture => Texture;

    private Sprite(Texture2D texture)
    {
        Texture = texture;
    }

    public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit)
    {
        return new Sprite(texture);
    }
}

public sealed class Shader : Object
{
    public static int PropertyToID(string name) => name.GetHashCode();
}
public sealed class Renderer : Object { public Material[] sharedMaterials = []; }
public sealed class Canvas : Component { }

public class Transform : Component
{
    private readonly List<Transform> children = new();
    public override Transform transform => this;
    public Vector3 localPosition;
    public Transform? parent { get; private set; }
    public int childCount => children.Count;
    public int siblingIndex;
    internal IReadOnlyList<Transform> Children => children;


    public Transform GetChild(int index) => children[index];
    public int GetSiblingIndex() => siblingIndex;
    public void SetSiblingIndex(int index) => siblingIndex = index;
    private static int nextSiblingIndex;
    public void SetAsLastSibling() => siblingIndex = ++nextSiblingIndex;

    public T? GetComponentInChildren<T>() where T : class => gameObject?.GetComponentInChildren<T>(false);
    public T? GetComponentInChildren<T>(bool includeInactive) where T : class => gameObject?.GetComponentInChildren<T>(includeInactive);

    public Transform? Find(string name)
    {
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            if (child.gameObject != null && child.gameObject.name == name) return child;
        }

        return null;
    }

    public void SetParent(Transform? parent, bool worldPositionStays)
    {
        if (object.ReferenceEquals(this.parent, parent)) return;
        this.parent?.children.Remove(this);
        this.parent = parent;
        if (parent != null && !parent.children.Contains(this)) parent.children.Add(this);
    }

    public void SetParent(Transform? parent) => SetParent(parent, true);
}

public class RectTransform : Transform
{
    private Rect? rectOverride;

    public Rect rect
    {
        get => rectOverride ?? new Rect(0f, 0f, sizeDelta.x, sizeDelta.y);
        set => rectOverride = value;
    }
    public Vector2 anchoredPosition;
    public Vector2 sizeDelta;
    public Vector2 anchorMin;
    public Vector2 anchorMax;
    public Vector2 pivot;
    public Vector2 offsetMin;
    public Vector2 offsetMax;
    public Vector3 anchoredPosition3D;
    public Vector3 localScale = new(1f, 1f, 1f);
}

public sealed class Material : Object
{
    public bool Animated = true;
    public Material(Material source) : this(source.name) => Animated = source.Animated;
    public void DisableKeyword(string key) { if (key == "_ENABLE_ANIM") Animated = false; }
    public Material(string name = "")
    {
        this.name = name;
    }

    public string name { get; set; }
    public Dictionary<int, Texture2D?> Textures { get; } = new();
    public bool HasProperty(int id) => true;
    public void SetTexture(int id, Texture2D? texture) => Textures[id] = texture;
    public Dictionary<int, Color32> Colors { get; } = new();
    public void SetColor(int id, Color32 color) => Colors[id] = color;
}

public sealed class GameObject : Object
{
    internal static System.Func<string, GameObject?>? FindHandler;
    public static GameObject? Find(string path) => FindHandler?.Invoke(path);
    private Object? component;
    private readonly List<object> extraComponents = new();

    public Object? Component
    {
        get => component;
        set
        {
            component = value;
            if (value is UnityEngine.Component componentValue) componentValue.gameObject = this;
        }
    }

    internal IReadOnlyList<object> ExtraComponents => extraComponents;
    public Transform transform;
    public Renderer renderer = new();
    public bool activeSelf { get; private set; } = true;
    public bool activeInHierarchy => activeSelf;

    public T? GetComponent<T>() where T : class
    {
        if (transform is T transformMatch) return transformMatch;
        if (component is T primary) return primary;
        for (var i = 0; i < extraComponents.Count; i++)
        {
            if (extraComponents[i] is T match) return match;
        }

        return null;
    }

    public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class
    {
        var results = new List<T>();
        CollectComponents(results, includeInactive);
        return results.ToArray();
    }

    public T[] GetComponentsInChildren<T>() where T : class => GetComponentsInChildren<T>(false);

    public T? GetComponentInChildren<T>() where T : class => GetComponentInChildren<T>(false);

    public T? GetComponentInChildren<T>(bool includeInactive) where T : class
    {
        var results = GetComponentsInChildren<T>(includeInactive);
        return results.Length > 0 ? results[0] : null;
    }

    public T AddComponent<T>() where T : class
    {
        var instance = (T)(System.Activator.CreateInstance(typeof(T), true) ?? throw new System.InvalidOperationException($"Cannot create {typeof(T).Name}."));
        if (instance is UnityEngine.Component componentValue) componentValue.gameObject = this;
        extraComponents.Add(instance);
        Object.InvokeLifecycle(instance, "OnEnable");
        return instance;
    }

    internal void AttachComponent(object value)
    {
        if (value is UnityEngine.Component componentValue) componentValue.gameObject = this;
        extraComponents.Add(value);
    }

    internal void RemoveComponent(Object value)
    {
        if (object.ReferenceEquals(component, value)) component = null;
        extraComponents.Remove(value);
    }

    private void CollectComponents<T>(List<T> results, bool includeInactive) where T : class
    {
        if (!includeInactive && !activeSelf) return;
        if (transform is T transformMatch) results.Add(transformMatch);
        if (renderer is T rendererMatch) results.Add(rendererMatch);
        if (component is T primary) results.Add(primary);
        for (var i = 0; i < extraComponents.Count; i++)
        {
            if (extraComponents[i] is T match) results.Add(match);
        }

        for (var i = 0; i < transform.Children.Count; i++)
        {
            var child = transform.Children[i];
            if (child.gameObject != null) child.gameObject.CollectComponents(results, includeInactive);
        }
    }

    public void SetActive(bool active) { activeSelf = active; }
    public GameObject(string name = "", params System.Type[] components)
    {
        this.name = name;
        transform = new RectTransform { gameObject = this };
        if (components == null) return;
        foreach (var type in components)
        {
            if (type == null || type == typeof(Transform) || type == typeof(RectTransform)) continue;
            if (System.Activator.CreateInstance(type) is UnityEngine.Component added)
            {
                added.gameObject = this;
                extraComponents.Add(added);
            }
        }
    }

    internal GameObject(UnityEngine.Component owner) : this(owner.GetType().Name)
    {
        if (owner is Transform ownerTransform)
        {
            transform = ownerTransform;
        }
        else
        {
            extraComponents.Add(owner);
        }
        owner.owner = this;
    }

    public string name { get; set; }
    public Dictionary<int, Texture2D?> Textures { get; } = new();
    public bool HasProperty(int id) => true;
    public void SetTexture(int id, Texture2D? texture) => Textures[id] = texture;
}

public sealed class Texture2D : Object
{
    public Texture2D(int width, int height, TextureFormat format, bool mipChain)
    {
        this.width = width;
        this.height = height;
        this.format = format;
        HasMipChain = mipChain;
    }

    public Texture2D(int width, int height, TextureFormat format, bool mipChain, bool linear)
        : this(width, height, format, mipChain)
    {
    }

    public TextureFormat format { get; }
    public string name { get; set; } = string.Empty;
    public bool HasMipChain { get; }
    public FilterMode filterMode { get; set; }
    public TextureWrapMode wrapMode { get; set; }
    public bool UpdatedMipmaps { get; private set; }
    public bool KeptReadable { get; private set; }
    public int width { get; set; }

    public int height { get; set; }

    public UnityEngine.Color32[] GetPixels32()
    {
        var count = width * height;
        var pixels = new UnityEngine.Color32[count > 0 ? count : 1];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new UnityEngine.Color32(255, 128, 64, 255);
        }

        return pixels;
    }

    public void SetPixels32(UnityEngine.Color32[] pixels)
    {
        Pixels = pixels;
    }

    public void Apply(bool updateMipmaps, bool makeNoLongerReadable)
    {
        Applied = true;
        UpdatedMipmaps = updateMipmaps;
        KeptReadable = !makeNoLongerReadable;
    }

    public UnityEngine.Color32[]? Pixels { get; private set; }

    public bool Applied { get; private set; }
}

public enum FilterMode { Point, Bilinear }
public enum TextureWrapMode { Repeat, Clamp }

public enum TextureFormat
{
    RGBA32,
    ARGB32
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
    public bool Contains(Vector2 point) => point.x >= X && point.x < X + Width && point.y >= Y && point.y < Y + Height;
}

public readonly struct Vector2
{
    public Vector2(float x, float y)
    {
        X = x;
        Y = y;
    }

    public float X { get; }
    public float Y { get; }
    public float x => X;
    public float y => Y;
    public static Vector2 zero => new(0f, 0f);
    public static Vector2 one => new(1f, 1f);
    public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);
}

public readonly record struct Color(float R, float G, float B, float A = 1f)
{
    public float r => R;
    public float g => G;
    public float b => B;
    public float a => A;
    public static Color white => new(1f, 1f, 1f, 1f);
    public static Color black => new(0f, 0f, 0f, 1f);
    public static Color clear => new(0f, 0f, 0f, 0f);
    public float this[int index] => index switch
    {
        0 => R, 1 => G, 2 => B, 3 => A, _ => throw new System.IndexOutOfRangeException()
    };
}

public readonly struct Color32
{
    public Color32(byte r, byte g, byte b, byte a)
    {
        this.r = r;
        this.g = g;
        this.b = b;
        this.a = a;
    }

    public readonly byte r;
    public readonly byte g;
    public readonly byte b;
    public readonly byte a;

    public byte R => r;
    public byte G => g;
    public byte B => b;
    public byte A => a;

    public static implicit operator Color32(Color color)
    {
        return new Color32(
            (byte)System.Math.Min(255, System.Math.Max(0, (int)System.Math.Round(color.R * 255f))),
            (byte)System.Math.Min(255, System.Math.Max(0, (int)System.Math.Round(color.G * 255f))),
            (byte)System.Math.Min(255, System.Math.Max(0, (int)System.Math.Round(color.B * 255f))),
            (byte)System.Math.Min(255, System.Math.Max(0, (int)System.Math.Round(color.A * 255f))));
    }
}

public static class ImageConversion
{
    public static bool LoadImage(Texture2D texture, byte[] data)
    {
        if (data.Length == 0)
        {
            return false;
        }

        texture.width = 16;
        texture.height = 16;
        return true;
    }
}

public static class Resources
{
    public static readonly Dictionary<string, Object> TestAssets = new(System.StringComparer.OrdinalIgnoreCase);
    public static Object? Load(string path, System.Type systemTypeInstance)
    {
        return TestAssets.TryGetValue(path, out var asset) && systemTypeInstance.IsInstanceOfType(asset) ? asset : null;
    }

    public static GameObject? MessageBox;
    public static T? Load<T>(string path) where T : class
    {
        if (path == "Prefabs/MessageBox VE") return MessageBox as T;
        return TestAssets.TryGetValue(path, out var asset) ? asset as T : null;
    }
}

public class Object
{
    public static implicit operator bool(Object? obj) => obj != null;
    public static Mesh Instantiate(Mesh source) => new() { vertices = source.vertices, normals = source.normals, tangents = source.tangents, bounds = source.bounds };
    public static GameObject Instantiate(GameObject source) => DSPCore.LogicTests.UiCloneTestHelper.Clone(source, null!);
    public static GameObject Instantiate(GameObject source, Transform parent, bool keep = false) => DSPCore.LogicTests.UiCloneTestHelper.Clone(source, parent);
    public static void DontDestroyOnLoad(Object obj) { }
    public static Object? LastDestroyed { get; private set; }
    public static readonly System.Collections.Generic.List<Object> Destroyed = new();

    public static void Destroy(Object target)
    {
        Destroyed.Add(target);
        LastDestroyed = target;
    }

    public static void DestroyImmediate(Object target)
    {
        if (target == null) return;
        LastDestroyed = target;
        InvokeLifecycle(target, "OnDisable");
        if (target is UnityEngine.Component component && component.gameObject != null)
        {
            component.gameObject.RemoveComponent(target);
        }
    }

    internal static void InvokeLifecycle(object component, string method)
    {
        var target = component.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (target != null && target.GetParameters().Length == 0) target.Invoke(component, null);
    }
}

public sealed class TextAsset : Object
{
    public byte[] bytes = [];
}

public sealed class AssetBundle
{
    internal static System.Func<System.IO.Stream, AssetBundle?>? StreamLoader;
    public static AssetBundle? LoadFromStream(System.IO.Stream stream) => StreamLoader?.Invoke(stream);
    public string name => Path;
    public static readonly Dictionary<string, Dictionary<string, Object>> TestAssets = new(System.StringComparer.Ordinal);

    public string Path { get; private set; } = string.Empty;

    public static void RegisterTestAssets(string path, Dictionary<string, Object> assets)
    {
        TestAssets[System.IO.Path.GetFullPath(path)] = assets;
    }

    public static AssetBundle? LoadFromFile(string path)
    {
        if (!System.IO.File.Exists(path))
        {
            return null;
        }

        return new AssetBundle { Path = path };
    }

    internal int AssetNameReads { get; private set; }
    public string[] GetAllAssetNames()
    {
        AssetNameReads++;
        if (TestAssets.TryGetValue(System.IO.Path.GetFullPath(Path), out var assets))
        {
            var names = new string[assets.Count];
            assets.Keys.CopyTo(names, 0);
            return names;
        }

        return new[] { "assets/icons/sprite.png", "assets/icons/texture.png", "assets/other/hidden.png" };
    }

    public T? LoadAsset<T>(string name)
        where T : class
    {
        if (TestAssets.TryGetValue(System.IO.Path.GetFullPath(Path), out var assets))
        {
            return assets.TryGetValue(name, out var asset) ? asset as T : null;
        }

        if (typeof(T) == typeof(Sprite) && !name.EndsWith("texture.png", System.StringComparison.Ordinal))
        {
            return Sprite.Create(new Texture2D(8, 8, TextureFormat.RGBA32, false), new Rect(0f, 0f, 8f, 8f), new Vector2(0.5f, 0.5f), 100f) as T;
        }

        if (typeof(T) == typeof(Texture2D))
        {
            return new Texture2D(8, 8, TextureFormat.RGBA32, false) as T;
        }

        return null;
    }

    public Object? LoadAsset(string name, System.Type type)
    {
        if (TestAssets.TryGetValue(System.IO.Path.GetFullPath(Path), out var assets))
        {
            return assets.TryGetValue(name, out var asset) && type.IsInstanceOfType(asset) ? asset : null;
        }

        if (type == typeof(Sprite) && !name.EndsWith("texture.png", System.StringComparison.Ordinal))
        {
            return Sprite.Create(new Texture2D(8, 8, TextureFormat.RGBA32, false), new Rect(0f, 0f, 8f, 8f), new Vector2(0.5f, 0.5f), 100f);
        }

        if (type == typeof(Texture2D))
        {
            return new Texture2D(8, 8, TextureFormat.RGBA32, false);
        }

        return null;
    }
}

public class Font : Object
{
}
