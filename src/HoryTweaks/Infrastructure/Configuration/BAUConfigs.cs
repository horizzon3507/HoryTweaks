using HoryTweaks.Modules.Support;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Networking;

namespace HoryTweaks.Infrastructure.Configuration;

/// <summary>
/// Manages configuration entries for the Better Among Us.
/// </summary>
internal static class BAUConfigs
{
    /// <summary>
    /// Gets the configuration entry for sending Better RPC setting.
    /// </summary>
    internal static BAUConfigEntry<bool> SendBetterRpc { get; } = new("Better Options", "SendBetterRpc", true);

    /// <summary>
    /// Gets the configuration entry for better notifications setting.
    /// </summary>
    internal static BAUConfigEntry<bool> BetterNotifications { get; } = new("Better Options", "BetterNotifications", true);

    /// <summary>
    /// Gets the configuration entry for force own language setting.
    /// </summary>
    internal static BAUConfigEntry<bool> ForceOwnLanguage { get; } = new("Better Options", "ForceOwnLanguage", false);

    /// <summary>
    /// Gets the configuration entry for chat dark mode setting.
    /// </summary>
    internal static BAUConfigEntry<bool> ChatDarkMode { get; } = new("Better Options", "ChatDarkMode", true);

    /// <summary>
    /// Gets the configuration entry for hiding the HoryTweaks console.
    /// </summary>
    internal static BAUConfigEntry<bool> HideConsole { get; } = new("Better Options", "HideConsole", false);

    /// <summary>
    /// Gets the configuration entry for lobby player info setting.
    /// </summary>
    internal static BAUConfigEntry<bool> LobbyPlayerInfo { get; } = new("Better Options", "LobbyPlayerInfo", true);

    /// <summary>
    /// Gets the configuration entry for hiding extra mod information from the HUD.
    /// </summary>
    internal static BAUConfigEntry<bool> LessInfo { get; } = new("Better Options", "LessInfo", false);

    /// <summary>
    /// Gets the configuration entry for disable lobby theme setting.
    /// </summary>
    internal static BAUConfigEntry<bool> DisableLobbyTheme { get; } = new("Better Options", "DisableLobbyTheme", true);

    /// <summary>
    /// Legacy unlock FPS setting. Kept so existing config files remain readable; the runtime feature
    /// is controlled only by the hidden feature flag below.
    /// </summary>
    internal static BAUConfigEntry<bool> UnlockFPS { get; } = new("Better Options", "UnlockFPS", false);

    /// <summary>
    /// Hidden experimental feature flag for unlock FPS. Not exposed in the in-game options UI.
    /// </summary>
    internal static BAUConfigEntry<bool> UnlockFPSFeatureFlag { get; } = new("Feature Flags", "UnlockFPS", false);

    internal static bool UnlockFPSEnabled => UnlockFPSFeatureFlag.Value;

    /// <summary>
    /// Gets the configuration entry for skipping the startup splash intro once loading is ready.
    /// </summary>
    internal static BAUConfigEntry<bool> SkipIntro { get; } = new("Better Options", "SkipIntro", true);

    /// <summary>
    /// Gets the configuration entry for show FPS setting.
    /// </summary>
    internal static BAUConfigEntry<bool> ShowFPS { get; } = new("Better Options", "ShowFPS", false);

    /// <summary>
    /// Gets the configuration entry for minimap icons setting.
    /// </summary>
    internal static BAUConfigEntry<bool> MinimapIcons { get; } = new("Better Options", "MinimapIcons", true);

    /// <summary>
    /// Gets the configuration entry for new minimap colors setting.
    /// </summary>
    internal static BAUConfigEntry<bool> BetterMinimapColors { get; } = new("Better Options", "BetterMinimapColors", true);

    /// <summary>
    /// Gets the configuration entry for vent color groups setting.
    /// </summary>
    internal static BAUConfigEntry<bool> VentColorGroups { get; } = new("Better Options", "VentColorGroups", true);

    /// <summary>
    /// Gets the configuration entry for better color blind text setting.
    /// </summary>
    internal static BAUConfigEntry<bool> BetterColorblindText { get; } = new("Better Options", "BetterColorblindText", true);

    /// <summary>
    /// Gets the configuration entry for placing the colorblind name above the player name instead of below it.
    /// </summary>
    internal static BAUConfigEntry<bool> ColorblindTextOnTop { get; } = new("Better Options", "ColorblindTextOnTop", false);

    /// <summary>
    /// Gets the configuration entry for compress settings file setting.
    /// </summary>
    internal static BAUConfigEntry<bool> CompressSettingFiles { get; } = new("Better Options", "CompressSettingFiles", false);

    /// <summary>
    /// Gets the configuration entry for scroll wheel zoom setting.
    /// </summary>
    internal static BAUConfigEntry<bool> ScrollZoom { get; } = new("Better Options", "ScrollZoom", true);

    /// <summary>
    /// Gets the configuration entry for command prefix setting.
    /// </summary>
    internal static BAUConfigEntry<string> CommandPrefix { get; } = new("Mod", "CommandPrefix", "/");

    /// <summary>
    /// Gets the configuration entry for favorite color setting.
    /// </summary>
    internal static BAUConfigEntry<int> FavoriteColor { get; } = new("Mod", "FavoriteColor", -1);

    /// <summary>
    /// Gets the configuration entry for the settings preset.
    /// </summary>
    internal static BAUConfigEntry<int> SettingsPreset { get; } = new("Mod", "SettingsPreset", 0);

    /// <summary>
    /// Gets the configuration entry for auto rejoining the lobby after an involuntary disconnect.
    /// </summary>
    internal static BAUConfigEntry<bool> AutoRejoin { get; } = new("Better Options", "AutoRejoin", true);

    /// <summary>
    /// Gets the configuration entry for Hazel UDP resilience, fast-path packet dispatch, and background-suspend tolerance.
    /// </summary>
    internal static BAUConfigEntry<bool> NetworkOptimization { get; } = new("Better Options", "NetworkOptimization", true);

    /// <summary>
    /// Gets the configuration entry for extended chat history setting.
    /// </summary>
    internal static BAUConfigEntry<bool> ChatExtendedHistory { get; } = new("Better Options", "ChatExtendedHistory", true);

    /// <summary>
    /// Gets the configuration entry for recording finished matches to the local match history.
    /// </summary>
    internal static BAUConfigEntry<bool> MatchHistory { get; } = new("Better Options", "MatchHistory", true);

    /// <summary>
    /// Gets the configuration entry for recording lightweight real-POV MP4 replays alongside match history.
    /// </summary>
    internal static BAUConfigEntry<bool> MatchVideoReplay { get; } = new("Better Options", "MatchVideoReplay", true);

    /// <summary>
    /// Gets the configuration entry for flashing the game window when unfocused on lobby full, game start or meetings.
    /// </summary>
    internal static BAUConfigEntry<bool> WindowAlerts { get; } = new("Better Options", "WindowAlerts", true);

    /// <summary>
    /// Loads configuration options from BepInEx config file.
    /// </summary>
    internal static void LoadConfigs()
    {
        BAUModdedSupportEvents.OnBAUConfigEntriesLoadedEvent.InvokeAll([
            SendBetterRpc, BetterNotifications,
            ForceOwnLanguage, ChatDarkMode, HideConsole, LobbyPlayerInfo,
            LessInfo, DisableLobbyTheme, UnlockFPS, UnlockFPSFeatureFlag, SkipIntro, ShowFPS,
            MinimapIcons, BetterMinimapColors, VentColorGroups,
            BetterColorblindText, ColorblindTextOnTop, CompressSettingFiles,
            ScrollZoom, CommandPrefix,
            FavoriteColor, SettingsPreset, AutoRejoin, NetworkOptimization, ChatExtendedHistory, MatchHistory,
            MatchVideoReplay, WindowAlerts
        ]);

        OptionsMenuBehaviourPatch.UpdateFrameRate();
        ConnectionResiliencePatch.ApplyToActiveClient();
    }
}