using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace HoryTweaks;

public static class Translator
{
    public enum SupportedLangs
    {
        English,
        Italian,
        SimplifiedChinese,
        Spanish,
        Japanese,
        Russian
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly List<(string[] Keys, string[] Labels)> choices = new();
    private static Dictionary<string, string> labels = new();
    private static Dictionary<string, string> defaults = new();
    public static SupportedLangs _currentLang;
    private static string LanguageFolder => $"{BanManager.DataPath}/Language";

    public static void Init()
    {
        Logger.Info($" HoryTweaks {Main.ModVersion}", "Init");

        _currentLang = SupportedLangs.English;
        try
        {
            Directory.CreateDirectory(LanguageFolder);
            string path = Path.Combine(LanguageFolder, "YourLanguage.txt");

            if (!File.Exists(path))
            {
                Logger.Warn($" Creating a new language file", "Translator");
                File.WriteAllText(path, "# In this file you can set your HoryTweaks language.\n# To set the language, replace the 'English' text below with the language you want to select.\n# Supported languages: English, Spanish, SimplifiedChinese, Italian, Japanese, Russian\n\nEnglish");
            }

            string l = File.ReadLines(path).Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0 && !x.StartsWith('#')) ?? "English";

            if (!l.Contains(',') && Enum.TryParse(l, true, out SupportedLangs lang) && Enum.IsDefined(lang)) _currentLang = lang;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(ex, "Translator");
        }

        using var stream = typeof(Translator).Assembly.GetManifestResourceStream($"HoryTweaks.Resources.Language.{_currentLang}.json")
            ?? throw new FileNotFoundException($"Missing embedded translation for {_currentLang}");
        defaults = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
        labels = defaults;
        try
        {
            if (!File.Exists(LanguagePath))
            {
                Save(defaults);
                return;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(LanguagePath));
            if (document.RootElement.ValueKind != JsonValueKind.Object) return;
            var custom = new Dictionary<string, string>(defaults.Count);
            bool invalid = false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                try
                {
                    int count = custom.Count;
                    if (property.Value.ValueKind == JsonValueKind.String)
                        custom[property.Name] = property.Value.GetString();
                    if (custom.Count == count) invalid = true;
                }
                catch (InvalidOperationException)
                {
                    // JsonDocument defers validation of escaped surrogate pairs until decoding.
                    invalid = true;
                }
            }
            labels = custom;
            // Leave invalid files intact so the user can fix individual entries.
            if (invalid) return;
            bool changed = false;
            foreach (var pair in defaults) changed |= custom.TryAdd(pair.Key, pair.Value);
            if (changed) Save(custom);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Logger.Exception(ex, "Translator");
        }
        finally { RefreshChoices(); }
    }

    internal static string[] Choices(params string[] keys)
    {
        var values = Array.ConvertAll(keys, Get);
        choices.Add((keys, values));
        return values;
    }

    private static void RefreshChoices()
    {
        foreach (var (keys, values) in choices)
            for (int i = 0; i < keys.Length; i++) values[i] = Get(keys[i]);
    }

    private static string LanguagePath => Path.Combine(LanguageFolder, $"{_currentLang}.json");

    private static void Save(Dictionary<string, string> values, bool backup = false)
    {
        string path = LanguagePath;
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(values, JsonOptions);
        if (backup && File.Exists(path))
        {
            if (File.ReadAllBytes(path).AsSpan().SequenceEqual(content)) return;
            File.Copy(path, $"{path}.{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.bak");
        }
        AtomicFile.Write(path, temp => File.WriteAllBytes(temp, content));
    }

    internal static string OptionLabel(string key) => defaults.ContainsKey(key) ? Get(key) : key;

    private static string Lookup(string key) =>
        labels.GetValueOrDefault(key) ?? defaults.GetValueOrDefault(key) ?? $"<MISSING:{key}>";

    public static string Get(string key) => SendChatPatch.ConvertNum(Lookup(key));

    public static string Get(string key, params object[] args)
    {
        try { return SendChatPatch.ConvertNum(string.Format(Lookup(key), args)); }
        catch (FormatException)
        {
            var fallback = defaults.GetValueOrDefault(key);
            if (fallback == null) return Get(key);
            try { return SendChatPatch.ConvertNum(string.Format(fallback, args)); }
            catch (FormatException) { return SendChatPatch.ConvertNum(fallback); }
        }
    }

    public static bool Reload()
    {
        try
        {
            Save(defaults, backup: true);
            labels = defaults;
            RefreshChoices();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(ex, "Translator");
            return false;
        }
    }
}
