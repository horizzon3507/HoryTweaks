namespace HoryTweaks;

internal sealed record Outfit(string Hat, string Skin, string Visor, string Pet, string Plate)
{
    internal static readonly Outfit Empty = new("", "", "", "", "");

    internal static Outfit Parse(string saved)
    {
        var parts = (saved ?? "").Split('|');
        return parts.Length == 5 && System.Array.TrueForAll(parts, part => part.Length is > 0 and < 128)
            ? new(parts[0], parts[1], parts[2], parts[3], parts[4]) : Empty;
    }

    public override string ToString() => string.Join('|', Hat, Skin, Visor, Pet, Plate);
}
