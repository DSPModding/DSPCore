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
public class Transform : Object { }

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
    public static GameObject? Find(string path) => null;
    public Object? Component;
    public T? GetComponent<T>() where T : class => Component as T;
    public Transform transform = new();
    public Renderer renderer = new();
    public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class => [(renderer as T)!];
    public void SetActive(bool active) { }
    public GameObject(string name = "")
    {
        this.name = name;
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
}

public readonly record struct Color(float R, float G, float B, float A = 1f)
{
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
    public static Object? Load(string path, System.Type systemTypeInstance) => null;

    public static GameObject? MessageBox;
    public static T? Load<T>(string path) where T : class => path == "Prefabs/MessageBox VE" ? MessageBox as T : null;
}

public class Object
{
    public static Mesh Instantiate(Mesh source) => new() { vertices = source.vertices, normals = source.normals, tangents = source.tangents, bounds = source.bounds };
    public static GameObject Instantiate(GameObject source, Transform parent, bool keep = false) => new(source.name);
    public static void DontDestroyOnLoad(Object obj) { }
    public static Object? LastDestroyed { get; private set; }

    public static void Destroy(Object target)
    {
        LastDestroyed = target;
    }
}

public sealed class AssetBundle
{
    public static AssetBundle? LoadFromStream(System.IO.Stream stream) => throw new System.NotSupportedException();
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

    public string[] GetAllAssetNames()
    {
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
