using System;

namespace HoryTweaks;

internal static class PlayerName
{
    internal const int Limit = 10;
    internal const string Fallback = "Crewmate";

    // The ranges the game's own name box accepts.
    private static bool Allowed(char c) => c is ' ' or >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z'
        or >= '\u00C0' and <= '\u00FF' or >= '\u0400' and <= '\u045F' or >= '\u2C61' and <= '\uD7A3';

    internal static bool Valid(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > Limit) return false;
        foreach (char c in name)
            if (!Allowed(c)) return false;
        return true;
    }

    internal static string WithoutTags(string name) =>
        name != null && name.AsSpan().IndexOfAny('<', '>') >= 0 ? name.Replace("<", "").Replace(">", "") : name;
}
