global using HarmonyLib;
global using System.Collections.Generic;
global using System.Linq;
global using Object = UnityEngine.Object;

using AmongUs.GameOptions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using System;
using UnityEngine;

namespace HoryTweaks;

// dotnet build -c release
// dotnet build -c android

[BepInAutoPlugin("HoryTweaks")]
[BepInProcess("Among Us.exe")]
public partial class Main : BasePlugin
{
    public Harmony Harmony { get; } = new(Id);
    public static BepInEx.Logging.ManualLogSource Logger;
    public static BasePlugin Instance;

    internal static readonly ConfigEntry<string>[] PresetNames = new ConfigEntry<string>[5];

    public static ConfigEntry<bool> GM { get; private set; }
    public static ConfigEntry<bool> ShowFps { get; private set; }
    public static ConfigEntry<bool> EvilRoom { get; private set; }
    public static ConfigEntry<bool> AutoStart { get; private set; }
    public static ConfigEntry<bool> InstantStart { get; private set; }
    public static ConfigEntry<bool> ScrollZoom { get; private set; }
    public static ConfigEntry<bool> ChatDarkMode { get; private set; }
    public static ConfigEntry<bool> BetterColorblindText { get; private set; }
    public static ConfigEntry<bool> EssentialBadge { get; private set; }
    public static ConfigEntry<bool> UnlockEverything { get; private set; }
    public static ConfigEntry<bool> LobbyMusic { get; private set; }
    public static ConfigEntry<bool> DisableInfoWhenDead { get; private set; }
    public static ConfigEntry<bool> DisableCommandHelper { get; private set; }
    public static ConfigEntry<bool> DisableCompatibilityWarning { get; private set; }
    public static ConfigEntry<bool> DisableChatModifier { get; private set; }
    public static ConfigEntry<bool> DisableLobbyInfo { get; private set; }
    internal const int OutfitSlots = 6;
    public static ConfigEntry<int> FavoriteColor { get; private set; }
    // The animation test scene's own name and two characters.
    public static ConfigEntry<string> AnimationName { get; private set; }
    public static ConfigEntry<string> AnimationOtherName { get; private set; }
    public static ConfigEntry<int> AnimationColor { get; private set; }
    public static ConfigEntry<string> AnimationOutfit { get; private set; }
    public static ConfigEntry<int> AnimationOtherColor { get; private set; }
    public static ConfigEntry<string> AnimationOtherOutfit { get; private set; }
    public static ConfigEntry<bool> AnimationKiller { get; private set; }
    public static ConfigEntry<int> AnimationFormat { get; private set; }
    public static ConfigEntry<bool> AnimationSound { get; private set; }
    public static ConfigEntry<int> OutfitSlot { get; private set; }
    internal static readonly ConfigEntry<string>[] Outfits = new ConfigEntry<string>[OutfitSlots];

    public static NormalGameOptionsV12 NormalOptions => GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
    public static HideNSeekGameOptionsV12 HideNSeekOptions => GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentHideNSeekGameOptions : null;
    public static MapNames CurrentMap => (MapNames)NormalOptions.MapId;

    public static bool HasArgumentException;
    public const string CredentialsText = "<color=#FFD700>HoryTweaks</color><color=#ffffff> " + ModVersion + "</color>";
    public const string ModVersion = "v2.5.0";

    public static float GameTimer;
    public static float AfkTimer;

    public static readonly Dictionary<int, int> SayStartTimes = [];
    public static readonly Dictionary<int, int> SayDeniedWordTimes = [];

    public static PlayerControl[] AllPlayerControls
    {
        get
        {
            var players = PlayerControl.AllPlayerControls;
            if (players == null || players.Count == 0) return [];
            var result = new PlayerControl[players.Count];
            int count = 0;
            foreach (var player in players)
                if (player && player.PlayerId < 254) result[count++] = player;
            if (count != result.Length) Array.Resize(ref result, count);
            return result;
        }
    }

    public override void Load()
    {
        Logger = BepInEx.Logging.Logger.CreateLogSource("HoryTweaks");
        Instance = this;

        Translator.Init();
        ConfigBatch.Bind(Config, RegisterSettings);
        BanManager.Init();

        Harmony.PatchAll();

        Application.runInBackground = true;
        ConsoleManager.DetachConsole();
    }

    private void RegisterSettings()
    {
        for (int i = 0; i < PresetNames.Length; i++)
            PresetNames[i] = Config.Bind("Preset Name Options", $"Preset{i + 1}", $"Preset {i + 1}");

        GM = Config.Bind("Client Options", "Game Master", false);
        ShowFps = Config.Bind("Client Options", "Show FPS", false);
        EvilRoom = Config.Bind("Client Options", "Evil Tweaks Room", true);
        AutoStart = Config.Bind("Client Options", "Auto Start", false);
        InstantStart = Config.Bind("Client Options", "Instant Start", false);
        ScrollZoom = Config.Bind("Client Options", "Scroll Zoom", true);
        ChatDarkMode = Config.Bind("Client Options", "Chat Dark Mode", true);
        BetterColorblindText = Config.Bind("Client Options", "Better Colorblind Text", true);
        UnlockEverything = Config.Bind("Client Options", "Unlock Everything", false);
        EssentialBadge = Config.Bind("Client Options", "Essential Badge", false);
        LobbyMusic = Config.Bind("Client Options", "Lobby Music", false);
        DisableInfoWhenDead = Config.Bind("Client Options", "Disable Task/Kill View", false);
        DisableCommandHelper = Config.Bind("Client Options", "Disable Command Helper", false);
        DisableCompatibilityWarning = Config.Bind("Client Options", "Disable Compatibility Warning", false);
        DisableChatModifier = Config.Bind("Client Options", "Disable Chat Modifications", false);
        DisableLobbyInfo = Config.Bind("Client Options", "Disable Lobby Info", false);
        FavoriteColor = Config.Bind("Profile", "Favorite Color", -1);
        AnimationName = Config.Bind("Animations", "Name", "");
        AnimationOtherName = Config.Bind("Animations", "Other Name", "");
        AnimationColor = Config.Bind("Animations", "Your Color", -1);
        AnimationOutfit = Config.Bind("Animations", "Your Outfit", "");
        AnimationOtherColor = Config.Bind("Animations", "Other Color", 1);
        AnimationOtherOutfit = Config.Bind("Animations", "Other Outfit", "");
        AnimationKiller = Config.Bind("Animations", "You Are The Killer", true);
        AnimationFormat = Config.Bind("Animations", "Export Format", 1);
        AnimationSound = Config.Bind("Animations", "Sound", false);
        OutfitSlot = Config.Bind("Profile", "Outfit Preset", 0);
        for (int i = 0; i < Outfits.Length; i++)
            Outfits[i] = Config.Bind("Profile", $"Outfit {i + 1}", "");

        Options.Load();
    }

    [HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
    class ModManagerLateUpdatePatch
    {
        public static void Prefix(ModManager __instance)
        {
            if (!Application.runInBackground) Application.runInBackground = true;
            if (LateTask.Count != 0) LateTask.Update(Time.deltaTime);
        }
    }

    // Innersloth now censors messages with more than 5 numbers. Sucks to be them.
    public static readonly char[] CircledDigits =
    {
        '⓪', // 0
        '①', // 1
        '②', // 2
        '③', // 3
        '④', // 4
        '⑤', // 5
        '⑥', // 6
        '⑦', // 7
        '⑧', // 8
        '⑨'  // 9
    };
}