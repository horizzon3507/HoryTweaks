using HoryTweaks.Utilities;
using HarmonyLib;
using InnerNet;
using TMPro;
using UnityEngine;
using HoryTweaks.Game;
using HoryTweaks.Infrastructure.UnityInterop;

namespace HoryTweaks.Features.Lobby;

[HarmonyPatch]
internal static class FindAGameManagerPatch
{
    [HarmonyPatch(typeof(FindAGameManager), nameof(FindAGameManager.Start))]
    [HarmonyPrefix]
    private static void FindAGameManager_Start_Prefix(FindAGameManager __instance)
    {
        // Apply custom UI colors to all Find Game menu buttons
        if (__instance.refreshButton != null)
            __instance.refreshButton.gameObject.SetUIColors();
        if (__instance.BackButton != null)
            __instance.BackButton.gameObject.SetUIColors();
        if (__instance.clearFilterButton != null)
            __instance.clearFilterButton.gameObject.SetUIColors("Disabled");
        if (__instance.serverButton != null)
        {
            __instance.serverButton.gameObject.SetUIColors("Inactive", "Disabled", "Background");
            __instance.serverButton.activeTextColor = Color.cyan * 0.3f;
        }

        if (__instance.gameContainers == null || __instance.gameContainers.Length == 0)
            return;

        // Modify game container hover colors
        foreach (var con in __instance.gameContainers)
        {
            if (con == null)
                continue;
            var roll = con.GetComponent<ButtonRolloverHandler>();
            if (roll != null)
                roll.OverColor = (roll.OverColor * 0.6f) + (Colors.Theme * 0.5f);
        }

        // Keep vanilla container ownership, spacing, clipping, and count intact. The previous
        // implementation reparented the containers into a hand-built Scroller and cloned five more;
        // on the 2026.9.29 menu that breaks hit-testing and can cover the list with the cutoff sprite.
    }

    [HarmonyPatch(typeof(FindAGameManager), nameof(FindAGameManager.HandleList))]
    [HarmonyPostfix]
    private static void FindAGameManager_HandleList_Postfix(FindAGameManager __instance, HttpMatchmakerManager.FindGamesListFilteredResponse response)
    {
        if (__instance == null || __instance.gameContainers == null || response == null || response.Games == null)
            return;

        // Clear existing containers before populating with new data
        __instance.ResetContainers();
        GameListing[] games = response.Games.ToArray();

        // Sort games: first by player count (highest first), then by host name
        games = [.. games.OrderByDescending(game => game.PlayerCount).ThenBy(game => game.TrueHostName)];
        int gameNum = 0;
        int count = 0;

        // Populate visible containers with available games
        while (count < __instance.gameContainers.Length && count < games.Count())
        {
            if (games[count].Options != null && __instance.gameContainers[gameNum] != null)
            {
                __instance.gameContainers[gameNum].gameObject.SetActive(true);
                __instance.gameContainers[gameNum].SetGameListing(games[count]);
                __instance.gameContainers[gameNum].SetupGameInfo();
                gameNum++;
            }
            count++;
        }

        // Add true host name and platform info to each game container
        foreach (var container in __instance.gameContainers)
        {
            if (container == null)
                continue;

            Transform child = container.transform.Find("Container");
            if (child == null)
                continue;

            Transform tmproObject = child.Find("TrueHostName_TMP");

            TMP_Text? tmpro = null;

            if (tmproObject != null)
            {
                tmpro = tmproObject.GetComponent<TextMeshPro>();
            }

            if (!container.gameObject.activeSelf || container.gameListing == null)
            {
                if (tmpro != null)
                    tmpro.text = string.Empty;
                continue;
            }

            if (tmpro == null)
            {
                tmpro = CreateNewTextMeshPro(child);
            }

            if (tmpro != null)
            {
                tmpro.font = container.capacity?.font;
                tmpro.fontSize = 3f;
                tmpro.text = FormatGameInfoText(container.gameListing);
            }
        }
    }

    private static TMP_Text CreateNewTextMeshPro(Transform parent)
    {
        // Create new TextMeshPro component for displaying host info
        var tmproObject = new GameObject("TrueHostName_TMP").transform;
        tmproObject.SetParent(parent, true);

        // Position text in container
        var aspectPos = tmproObject.gameObject.AddComponent<AspectPosition>();
        aspectPos.Alignment = AspectPosition.EdgeAlignments.Center;
        aspectPos.anchorPoint = new Vector2(0.2f, 0.5f);
        aspectPos.DistanceFromEdge = new Vector3(10.9f, -2.17f, -2f);
        aspectPos.AdjustPosition();

        return tmproObject.gameObject.AddComponent<TextMeshPro>();
    }

    private static string FormatGameInfoText(GameListing listing)
    {
        // Format game info text with host name, platform, and game code
        var hostStr = !string.IsNullOrEmpty(listing.TrueHostName) ? listing.TrueHostName : listing.HostName;
        return @$"{hostStr}{Environment.NewLine}<size=65%>{Utils.GetPlatformName(listing.Platform)} ({GameCode.IntToGameName(listing.GameId)})";
    }
}