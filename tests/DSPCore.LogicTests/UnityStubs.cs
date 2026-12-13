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

public sealed class Texture2D : Object
{
    public Texture2D(int width, int height, TextureFormat format, bool mipChain)
    {
        this.width = width;
        this.height = height;
        this.format = format;
        HasMipChain = mipChain;
    }

    public TextureFormat format { get; }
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
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public byte R { get; }

    public byte G { get; }

    public byte B { get; }

    public byte A { get; }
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

    public static T? Load<T>(string path)
        where T : class
    {
        return null;
    }
}

public class Object
{
    public static Object? LastDestroyed { get; private set; }

    public static void Destroy(Object target)
    {
        LastDestroyed = target;
    }
}

public sealed class AssetBundle
{
    public string Path { get; private set; } = string.Empty;

    public static AssetBundle? LoadFromFile(string path)
    {
        if (!System.IO.File.Exists(path))
        {
            return null;
        }

        return new AssetBundle { Path = path };
    }

    public string[] GetAllAssetNames() => new[] { "assets/icons/sprite.png", "assets/icons/texture.png", "assets/other/hidden.png" };

    public T? LoadAsset<T>(string name)
        where T : class
    {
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
}
