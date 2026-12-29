namespace HoryTweaks;

public partial class Main
{
    internal static readonly Main Instance = new();
    internal BepInEx.Configuration.ConfigFile Config;
    internal static readonly BepInEx.Configuration.ConfigEntry<string>[] PresetNames = new BepInEx.Configuration.ConfigEntry<string>[5];
    internal const string ModVersion = "test";
}

internal static class BanManager
{
    internal static string DataPath;
}

internal static class SendChatPatch
{
    internal static string ConvertNum(string value) => value;
}
