using System;
using System.Globalization;
using System.Text;

namespace HoryTweaks;

internal static class PlayerName
{
    internal const int GameLimit = 10;
    internal const int ExtendedLimit = 20;
    internal const string Fallback = "Crewmate";

    // The ranges the game's own name box accepts.
    private static bool Standard(char c) => c is ' ' or >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z'
        or >= '\u00C0' and <= '\u00FF' or >= '\u0400' and <= '\u045F' or >= '\u2C61' and <= '\uD7A3';

    // Angle brackets open rich text tags. Format characters can hide or reverse a name.
    internal static bool Allowed(char c, bool extended) => Standard(c) || extended && c is not ('<' or '>') &&
        char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
            or UnicodeCategory.PrivateUse or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
            or UnicodeCategory.OtherNotAssigned);

    internal static bool Valid(string name, bool extended)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > (extended ? ExtendedLimit : GameLimit)) return false;
        foreach (char c in name)
            if (!Allowed(c, extended)) return false;
        return true;
    }

    // What an official server would accept for a longer or decorated name.
    internal static string Standardize(string name, int limit = GameLimit)
    {
        var result = new StringBuilder(limit);
        foreach (char c in name ?? "")
            if (Standard(c) && (c != ' ' || result.Length > 0 && result[^1] != ' '))
            {
                result.Append(c);
                if (result.Length == limit) break;
            }
        string plain = result.ToString().TrimEnd();
        return plain.Length > 0 ? plain : Fallback;
    }

    internal static string WithoutTags(string name) =>
        name != null && name.AsSpan().IndexOfAny('<', '>') >= 0 ? name.Replace("<", "").Replace(">", "") : name;
}
