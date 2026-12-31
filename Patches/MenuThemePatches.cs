using AmongUs.Data;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System;
using UnityEngine;

namespace HoryTweaks;

// The game's own main menu is a giant tablet. Show it in the color the player wears.
[HarmonyPatch]
internal static class MenuTheme
{
    private static readonly string[] Art =
    [
        "BackgroundTexture", "MainMenuManager/MainUI/AspectScaler/LeftPanel", "MainMenuManager/MainUI/AspectScaler/RightPanel",
        "AccountManager/AccountTab/GameHeader/BarSprite"
    ];
    // The game unloads art it no longer shows, so keep its brightness instead of the sprite.
    private sealed record Source(int Width, int Height, byte[] Light, byte[] Alpha, Vector2 Pivot, float PixelsPerUnit, Vector4 Border);
    private static readonly Dictionary<string, Source> Sources = new();
    private static readonly Dictionary<string, (int Color, Sprite Sprite)> Cache = new();

    internal static void Apply()
    {
        foreach (string path in Art)
        {
            var found = path.StartsWith("AccountManager", StringComparison.Ordinal)
                ? AccountManager.InstanceExists ? AccountManager.Instance.transform.Find(path["AccountManager/".Length..]) : null
                : GameObject.Find(path)?.transform;
            if (!found || !found.TryGetComponent<SpriteRenderer>(out var renderer) || !renderer.sprite) continue;
            try { renderer.sprite = Tinted(renderer.sprite, HiddenColors.Worn >= 0 ? HiddenColors.Worn : DataManager.Player.Customization.Color); }
            catch (Exception error) { Logger.Exception(error, "MenuTheme"); }
        }
    }

    private static Sprite Tinted(Sprite shown, int color)
    {
        string name = shown.name;
        bool cached = Cache.TryGetValue(name, out var last) && last.Sprite;
        if (cached && last.Color == color) return last.Sprite;
        if (!Sources.TryGetValue(name, out var source)) Sources[name] = source = Read(shown);

        var body = Utils.BodyColor(color);
        var pixels = new Il2CppStructArray<Color32>(source.Light.Length);
        for (int i = 0; i < source.Light.Length; i++)
        {
            var (r, g, b) = MenuTint.Shade(source.Light[i], body.r, body.g, body.b);
            pixels[i] = new Color32(r, g, b, source.Alpha[i]);
        }
        var texture = new Texture2D(source.Width, source.Height, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, source.Width, source.Height), source.Pivot,
            source.PixelsPerUnit, 0, SpriteMeshType.FullRect, source.Border);
        sprite.name = name;
        texture.hideFlags |= HideFlags.HideAndDontSave;
        sprite.hideFlags |= HideFlags.HideAndDontSave;

        if (cached)
        {
            Object.Destroy(last.Sprite.texture);
            Object.Destroy(last.Sprite);
        }
        Cache[name] = (color, sprite);
        return sprite;
    }

    private static Source Read(Sprite sprite)
    {
        var atlas = sprite.texture;
        var area = sprite.textureRect;
        int width = (int)area.width, height = (int)area.height;

        // The game's textures cannot be read directly, so copy the sprite's area through the GPU.
        var target = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var copy = new Texture2D(width, height, TextureFormat.ARGB32, false);
        try
        {
            Graphics.Blit(atlas, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(area.x, area.y, width, height), 0, 0);
            var pixels = copy.GetPixels32();
            var light = new byte[pixels.Length];
            var alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                light[i] = MenuTint.Light(pixel.r, pixel.g, pixel.b);
                alpha[i] = pixel.a;
            }
            var pivot = sprite.pivot - sprite.textureRectOffset;
            return new(width, height, light, alpha, new(pivot.x / width, pivot.y / height), sprite.pixelsPerUnit, sprite.border);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(copy);
        }
    }

    // Equipping a color in the inventory recolors the menu right away.
    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.ClickEquip)), HarmonyPostfix]
    private static void Equipped()
    {
        if (!AmongUsClient.Instance || !AmongUsClient.Instance.AmConnected) Apply();
    }
}
