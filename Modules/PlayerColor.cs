using System;
using System.Globalization;

namespace HoryTweaks;

public partial class Main
{
    public enum ColorToString
    {
        Red = 0,
        Blue = 1,
        Green = 2,
        Pink = 3,
        Orange = 4,
        Yellow = 5,
        Black = 6,
        White = 7,
        Purple = 8,
        Brown = 9,
        Cyan = 10,
        Lime = 11,
        Maroon = 12,
        Rose = 13,
        Banana = 14,
        Gray = 15,
        Tan = 16,
        Coral = 17,
        Fortegreen = 18
    }
}

internal static class PlayerColor
{
    internal static readonly string[] Names = Enum.GetNames<Main.ColorToString>()
        .Select(color => color.ToLowerInvariant()).ToArray();

    internal static bool TryParse(string input, out byte id)
    {
        if (byte.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id < Names.Length)
            return true;
        for (byte i = 0; i < Names.Length; i++)
            if (string.Equals(input, Names[i], StringComparison.OrdinalIgnoreCase))
            {
                id = i;
                return true;
            }
        id = 0;
        return false;
    }
}

internal static class PlayerTarget
{
    internal static NetworkedPlayerInfo Find(string target, bool byColor = false, bool allowOwner = false)
    {
        byte color = 0;
        if (string.IsNullOrWhiteSpace(target) || byColor && !PlayerColor.TryParse(target, out color)) return null;
        NetworkedPlayerInfo match = null;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || !allowOwner && player.AmOwner) continue;
            var data = player.Data;
            if (!data || data.Disconnected || data.ClientId < 0 || data.PlayerId >= 254) continue;
            if (byColor ? data.DefaultOutfit?.ColorId != color
                : !string.Equals(data.PlayerName, target, StringComparison.OrdinalIgnoreCase)) continue;
            if (match) return null;
            match = data;
        }
        return match;
    }
}
