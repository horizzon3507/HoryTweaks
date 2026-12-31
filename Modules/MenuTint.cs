using System;

namespace HoryTweaks;

internal static class MenuTint
{
    internal static byte Light(byte r, byte g, byte b) => (byte)Math.Min(255f, r * 0.299f + g * 0.587f + b * 0.114f);

    // Shades a pixel of the menu art with the player's color: black stays black, white stays white and the
    // middle gray becomes the color itself.
    internal static (byte R, byte G, byte B) Shade(byte light, byte red, byte green, byte blue)
    {
        float t = light / 255f;
        byte Mix(byte color) => (byte)(t < 0.5f ? color * t * 2f : color + (255 - color) * (t * 2f - 1f));
        return (Mix(red), Mix(green), Mix(blue));
    }
}
