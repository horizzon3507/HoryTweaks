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
    // Any id outside the palette. 18 is the one known as Fortegreen.
    internal const byte NoColor = byte.MaxValue;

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
                : !Same(data.PlayerName, target) && !Same($"ID{data.PlayerId}", target)) continue;
            if (match) return null;
            match = data;
        }
        return match;
    }

    // Lists every match, so shared names stay distinguishable. An empty target lists the whole room.
    internal static List<NetworkedPlayerInfo> Search(string target)
    {
        var matches = new List<NetworkedPlayerInfo>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            var data = player ? player.Data : null;
            if (!data || data.Disconnected || data.PlayerId >= 254) continue;
            if (target.Length == 0 || Same(data.PlayerName, target) || Same(data.FriendCode, target) ||
                Same($"ID{data.PlayerId}", target)) matches.Add(data);
        }
        return matches;
    }

    private static bool Same(string value, string target) => string.Equals(value, target, StringComparison.OrdinalIgnoreCase);
}
