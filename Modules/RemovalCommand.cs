using System;

namespace HoryTweaks;

internal readonly record struct RemovalCommand(bool Ban, bool ByColor, string Target)
{
    internal static bool TryParse(string text, out RemovalCommand command)
    {
        command = default;
        int space = text.IndexOf(' ');
        if (space is < 4 or > 6) return false;
        var verb = text.AsSpan(0, space);
        if (verb is not ("/kick" or "/ban" or "/ckick" or "/cban")) return false;
        command = new(verb is "/ban" or "/cban", verb[1] == 'c', text[(space + 1)..].Trim());
        return true;
    }

    internal bool Allowed(int access, int kickLevel, int banLevel) =>
        access >= kickLevel && (!Ban || access >= banLevel);
}
