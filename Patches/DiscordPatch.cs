using System;
using AmongUs.Data;
using Discord;
using HarmonyLib;

namespace HoryTweaks;

// Originally from "Town of Us Rewritten", by Det
[HarmonyPatch(typeof(ActivityManager), nameof(ActivityManager.UpdateActivity))]
public class DiscordRPC
{
    private const string DefaultDetails = "HoryTweaks " + Main.ModVersion;
    private static int? room;
    private static string details;

    internal static void ClearRoom()
    {
        room = null;
        details = null;
    }

    public static void Prefix([HarmonyArgument(0)] Activity activity)
    {
        if (activity == null) return;
        activity.Details = DefaultDetails;
        activity.Assets = new ActivityAssets
        {
            LargeImage = "https://raw.githubusercontent.com/horizzon3507/HoryTweaks/main/Resources/Images/HoryTweaks-Icon.png"
        };

        try
        {
            var client = AmongUsClient.Instance;
            if (!client || !client.AmHost || activity.State == "In Menus" || DataManager.Settings.Gameplay.StreamerMode)
            {
                ClearRoom();
                return;
            }

            if (Utils.IsLobby && GameStartManager.InstanceExists)
            {
                var code = GameStartManager.Instance.GameRoomNameCode?.text;
                string region = Utils.GetRegionName();
                if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(region)) return;
                room = client.GameId;
                details = $"HoryTweaks - {code} ({region})";
            }
            if (room == client.GameId && (Utils.IsLobby || Utils.InGame)) activity.Details = details;
        }
        catch (Exception ex)
        {
            ClearRoom();
            Logger.Exception(ex, "DiscordPatch");
        }
    }
}
