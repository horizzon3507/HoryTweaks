using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using System;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

// Innersloth's host-only registration must be present during the handshake, before AmHost is known.
// https://github.com/Innersloth-LLC/AmongUsModdingInformation#host-only-mod-registration-25-modded-flag
// The version also filters the public room list, so only a room opened with a feature that needs it registers.
[HarmonyPatch]
internal static class HostModRegistration
{
    private static bool registered;

    internal static bool Allows(InnerNetClient client) => client.NetworkMode != NetworkModes.OnlineGame || registered;

    internal static void Clear() => registered = false;

    [HarmonyPatch(typeof(Constants), nameof(Constants.GetBroadcastVersion)), HarmonyPostfix, HarmonyPriority(Priority.Last)]
    internal static void Version(ref int __result)
    {
        if (registered && __result > 0 && __result % 50 < 25) __result += 25;
    }

    [HarmonyPatch(typeof(HttpMatchmakerManager), nameof(HttpMatchmakerManager.CoFindHostServer)), HarmonyPrefix]
    internal static void Hosting() => registered = Main.FourImpostors.Value || EvilSelection.Any;

    [HarmonyPatch(typeof(HttpMatchmakerManager), nameof(HttpMatchmakerManager.CoRequestGameListFiltered)), HarmonyPrefix]
    private static void Listing() => Clear();

    [HarmonyPatch(typeof(HttpMatchmakerManager), nameof(HttpMatchmakerManager.CoFindGameCode)), HarmonyPrefix]
    private static void FindingCode() => Clear();

    [HarmonyPatch(typeof(HttpMatchmakerManager), nameof(HttpMatchmakerManager.CoFindGameInfo)), HarmonyPrefix]
    private static void FindingRoom() => Clear();
}

// Keep the vanilla lobby settings and saved profile valid. RoleManager passes
// the number of eligible players here immediately before assigning teams.
[HarmonyPatch(typeof(IGameOptionsExtensions), nameof(IGameOptionsExtensions.GetAdjustedNumImpostors))]
internal static class HostImpostorCount
{
    internal static void Postfix(IGameOptions __0, int __1, ref int __result)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost || client.NetworkMode is not (NetworkModes.LocalGame or NetworkModes.OnlineGame) ||
            !HostModRegistration.Allows(client) || __0 == null || __0.GameMode != GameModes.Normal || Main.GM.Value ||
            Options.Gamemode.GetValue() != 0 || !Main.FourImpostors.Value) return;
        if (__1 is >= 9 and <= 15) __result = 4;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGame))]
internal class CoStartGamePatch
{
    public static void Prefix()
    {
        if (!AmongUsClient.Instance.AmHost) return;

        Logger.Info(" -------- GAME STARTED --------", "StartGame");
        Logger.Info($" Gamemode: {Options.Gamemode.GetString()}", "StartGame");
        Logger.Info($" Players: {PlayerControl.AllPlayerControls.Count}", "StartGame");
        Logger.Info($" Map: {(MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId}", "StartGame");

        if (Main.GM.Value)
        {
            Logger.Info($" Game Master Enabled", "StartGame");      
        }

        PlayerControlSetRolePatch.Begin();
        Utils.HandlingGameEnd = false;
        RpcSetTasksPatch.Begin();
        NormalGameEndChecker.LastWinReason = "";
        EvilTweaks.Paint();

    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
class PlayerControlSetRolePatch
{
    private static readonly HashSet<byte> processed = new();
    private static HashSet<int> seekers;
    private static bool assigning;

    internal static void Begin()
    {
        End();
        assigning = Utils.isHideNSeek || Options.Gamemode.GetValue() == 2;
    }

    internal static void End()
    {
        assigning = false;
        seekers = null;
        processed.Clear();
    }

    public static void Prefix(PlayerControl __instance, ref RoleTypes roleType)
    {
        if (!assigning || !AmongUsClient.Instance.AmHost ||
            roleType is RoleTypes.ImpostorGhost or RoleTypes.CrewmateGhost or RoleTypes.GuardianAngel ||
            !processed.Add(__instance.PlayerId)) return;

        // canOverrideRole = false;

        if (Utils.isHideNSeek)
        {
            seekers ??= SeekerSelection.Choose(Options.NumSeekers.GetInt(), Main.GM.Value);
            var data = __instance.Data;
            if (data) roleType = seekers.Contains(data.ClientId) ? RoleTypes.Impostor : RoleTypes.Engineer;
        }
        else roleType = Options.EngineerMode.GetBool() ? RoleTypes.Engineer : RoleTypes.Crewmate;
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
internal static class OnGameStartPatch
{
    public static bool PastStartScreen;
    private static int ChatMode => AmongUsClient.Instance && AmongUsClient.Instance.AmHost && !Utils.isHideNSeek
        ? Options.Gamemode.GetValue() : 0;
    internal static bool FastIntro => ChatMode switch
    {
        1 => Options.SNSChatInGameFast.GetBool(),
        3 => Options.PNSChatInGameFast.GetBool(),
        _ => false
    };

    public static void Postfix()
    {
        bool chat = ChatMode switch
        {
            1 => Options.SNSChatInGame.GetBool(),
            3 => Options.PNSChatInGame.GetBool(),
            _ => false
        };
        if (chat && PlayerControl.LocalPlayer)
        {
            PlayerControl.LocalPlayer.CmdReportDeadBody(null);
            if (MeetingHud.Instance) MeetingHud.Instance.RpcClose();
        }

        Utils.CancelPoll();
        MatchSummary.Begin();
        PastStartScreen = true;
        if (!FastIntro) StartGameMaster();
    }

    internal static void StartGameMaster()
    {
        if (!AmongUsClient.Instance.AmHost || !Main.GM.Value || !PlayerControl.LocalPlayer || Utils.IsDead) return;
        Logger.Info(" Game Master Successful", "StartGame");
        PlayerControl.LocalPlayer.Exiled();
        PlayerControl.LocalPlayer.RpcSetRole(RoleTypes.CrewmateGhost);
    }

    // All Patches below are for the speeded up Chat In Game.
    // We force the complete intro to skip using 2 patches.
    // Some PlayerData related things return null when you do this, so we have to set those all as well.
    [HarmonyPatch(typeof(ShhhBehaviour), nameof(ShhhBehaviour.PlayAnimation))]
    public static class ShhhBehaviourPlayAnimationPatch
    {
        static bool Prefix()
        {
            if (!FastIntro || !HudManager.InstanceExists || !HudManager.Instance.shhhEmblem) return true;
            HudManager.Instance.shhhEmblem.gameObject.SetActive(false);
            return false;
        }
    }

    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
    public static class IntroCutsceneCoBeginPatch
    {
        public static void Postfix(IntroCutscene __instance, ref Il2CppSystem.Collections.IEnumerator __result)
        {
            PlayerControlSetRolePatch.End();
            if (FastIntro && __result != null) __result = SkipIntro(__instance, __result).WrapToIl2Cpp();
        }

        private static System.Collections.IEnumerator SkipIntro(IntroCutscene intro, Il2CppSystem.Collections.IEnumerator steps)
        {
            for (int i = 0; i < 1024; ++i)
                if (!steps.MoveNext()) yield break;
            if (intro) intro.gameObject.SetActive(false);
        }
    }

    private static NamePlateViewData meetingNameplate;
    [HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetNameplate))]
    public static class CosmeticsCacheGetNameplatePatch
    {
        public static bool Prefix(ref NamePlateViewData __result)
        {
            if (!MeetingHud.Instance || !FastIntro) return true;
            if (!meetingNameplate)
            {
                meetingNameplate = ScriptableObject.CreateInstance<NamePlateViewData>();
                meetingNameplate.Image = null;
            }
            __result = meetingNameplate;
            return false;
        }
    }

    [HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.Destroy))]
    public static class CosmeticsCacheDestroyPatch
    {
        public static void Postfix()
        {
            if (meetingNameplate) Object.Destroy(meetingNameplate);
            meetingNameplate = null;
        }
    }

    [HarmonyPatch(typeof(ShapeshifterPanel), nameof(ShapeshifterPanel.SetPlayer))]
    public static class ShapeshifterPanelSetPlayerPatch
    {
        public static bool Prefix(ShapeshifterPanel __instance, int index, NetworkedPlayerInfo playerInfo, Il2CppSystem.Action onShift)
        {
            if (!__instance || !playerInfo || !FastIntro) return true;
            __instance.shapeshift = onShift;
            __instance.PlayerIcon.SetFlipX(false);
            __instance.PlayerIcon.ToggleName(false);

            foreach (var spriteRenderer in __instance.GetComponentsInChildren<SpriteRenderer>())
            {
                spriteRenderer.material.SetInt(PlayerMaterial.MaskLayer, index + 2);
            }

            __instance.PlayerIcon.SetMaskLayer(index + 2);
            __instance.PlayerIcon.UpdateFromEitherPlayerDataOrCache(playerInfo, PlayerOutfitType.Default, PlayerMaterial.MaskType.ComplexUI, false, null);

            __instance.NameText.text = playerInfo.PlayerName;
            __instance.LevelNumberText.text = ProgressionManager.FormatVisualLevel(playerInfo.PlayerLevel);

            return false;
        }
    }
}
