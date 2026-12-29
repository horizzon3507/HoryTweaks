using System;
using System.Globalization;
using System.IO;

namespace HoryTweaks;

// Resources/Changelog holds one file per game language: "version date", a subtitle, then one change per line.
internal sealed record Changelog(Version Version, string Date, string Subtitle, string Text)
{
    // Official announcements count up from 1 and other mods use the 100000 range.
    internal const int FirstNumber = 1_000_000;

    internal int Number => Version.Major * FirstNumber + Version.Minor * 1000 + Version.Build;
    internal string Title => $"HoryTweaks {Version}";

    // A mod language other than the default was chosen by hand. Otherwise follow the game.
    internal static string PickLanguage(Translator.SupportedLangs mod, string game) => mod switch
    {
        Translator.SupportedLangs.English => game,
        Translator.SupportedLangs.SimplifiedChinese => "SChinese",
        _ => mod.ToString()
    };

    internal static Changelog Load(string language)
    {
        var assembly = typeof(Changelog).Assembly;
        using var stream = assembly.GetManifestResourceStream($"HoryTweaks.Resources.Changelog.{language}.txt")
            ?? assembly.GetManifestResourceStream("HoryTweaks.Resources.Changelog.English.txt")
            ?? throw new FileNotFoundException("Missing embedded changelog");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    internal static Changelog Parse(string content)
    {
        string[] lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] header = lines[0].Split(' ');
        var date = DateTime.ParseExact(header[1], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new(Version.Parse(header[0]), $"{date:yyyy-MM-dd}T12:00:00Z", lines[1], "• " + string.Join("\n\n• ", lines[2..]));
    }
}
