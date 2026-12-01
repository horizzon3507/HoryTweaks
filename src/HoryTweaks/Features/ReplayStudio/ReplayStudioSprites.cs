using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Shared procedural sprites for the replay studio. They are cached because the playback path runs
/// every frame; the vision sprite cache is intentionally small and keyed by a quantized ratio.
/// </summary>
internal static class ReplayStudioSprites
{
    private const int VisionTextureSize = 256;
    private const float VisionFeather = 0.035f;
    private const int CircleTextureSize = 64;

    private static Sprite? square;
    private static Sprite? circle;
    private static readonly Dictionary<int, Sprite> visionSprites = [];

    /// <summary>
    /// A one-pixel white sprite used for bars, ticks, dots and panel pieces.
    /// </summary>
    internal static Sprite Square()
    {
        if (square != null)
            return square;

        var texture = new Texture2D(1, 1, TextureFormat.ARGB32, false)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        square = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        square.hideFlags |= HideFlags.HideAndDontSave;
        return square;
    }

    /// <summary>
    /// A soft-edged white circle used for the followed player's trail. Producing it procedurally
    /// avoids adding another texture asset to the plugin for a shape the studio only needs at a
    /// few pixels on screen.
    /// </summary>
    internal static Sprite Circle()
    {
        if (circle != null)
            return circle;

        var texture = new Texture2D(CircleTextureSize, CircleTextureSize, TextureFormat.ARGB32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[CircleTextureSize * CircleTextureSize];
        float center = (CircleTextureSize - 1) * 0.5f;
        float radius = CircleTextureSize * 0.46f;
        for (int y = 0; y < CircleTextureSize; y++)
        {
            for (int x = 0; x < CircleTextureSize; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((radius - distance) / 2f);
                pixels[y * CircleTextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        circle = Sprite.Create(
            texture,
            new Rect(0, 0, CircleTextureSize, CircleTextureSize),
            new Vector2(0.5f, 0.5f),
            CircleTextureSize);
        circle.hideFlags |= HideFlags.HideAndDontSave;
        return circle;
    }

    /// <summary>
    /// A square sprite whose center is transparent out to <paramref name="transparentRadiusRatio"/>
    /// of its half-size and whose outside is opaque white. Tinting the renderer black therefore
    /// produces a circular vision hole without needing a custom shader, which matters in IL2CPP.
    /// </summary>
    internal static Sprite Vision(float transparentRadiusRatio)
    {
        // Quantizing avoids rebuilding a texture when floating-point camera math changes by tiny
        // amounts while still tracking real zoom/radius changes closely.
        int key = Mathf.Clamp(Mathf.RoundToInt(transparentRadiusRatio * 1000f), 1, 995);
        if (visionSprites.TryGetValue(key, out var cached) && cached != null)
            return cached;

        float inner = key / 1000f;
        var texture = new Texture2D(VisionTextureSize, VisionTextureSize, TextureFormat.ARGB32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[VisionTextureSize * VisionTextureSize];
        float center = (VisionTextureSize - 1) * 0.5f;
        float halfSize = VisionTextureSize * 0.5f;
        for (int y = 0; y < VisionTextureSize; y++)
        {
            for (int x = 0; x < VisionTextureSize; x++)
            {
                float dx = (x - center) / halfSize;
                float dy = (y - center) / halfSize;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((distance - inner) / VisionFeather);
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * VisionTextureSize + x] = new Color32(255, 255, 255, a);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        var sprite = Sprite.Create(
            texture,
            new Rect(0, 0, VisionTextureSize, VisionTextureSize),
            new Vector2(0.5f, 0.5f),
            VisionTextureSize);
        sprite.hideFlags |= HideFlags.HideAndDontSave;
        visionSprites[key] = sprite;
        return sprite;
    }
}
