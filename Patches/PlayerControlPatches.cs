using AmongUs.Data;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils;
using Hazel;
using InnerNet;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HoryTweaks;

[HarmonyPatch(typeof(CosmeticsLayer), nameof(CosmeticsLayer.GetColorBlindText))]
internal static class CosmeticsLayerPatch
{
    internal static void UpdateAllColorblindText()
    {
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            var layer = player ? player.cosmetics : null;
            var label = layer ? layer.colorBlindText : null;
            if (label) label.text = layer.GetColorBlindText();
        }

        var meeting = MeetingHud.Instance;
        if (!meeting || meeting.playerStates == null) return;
        foreach (var area in meeting.playerStates)
            if (area) area.SetColorblindText();
    }

    public static bool Prefix(CosmeticsLayer __instance, ref string __result)
    {
        if (!Main.BetterColorblindText.Value) return true;

        int colorId = __instance.bodyMatProperties.ColorId;
        if (colorId < 0 || colorId >= Palette.PlayerColors.Length) return true;

        string colorName = Palette.GetColorName(colorId);
        if (string.IsNullOrEmpty(colorName))
        {
            __result = string.Empty;
        }
        else
        {
            string text = char.ToUpperInvariant(colorName[0]) + colorName[1..].ToLowerInvariant();
            __result = Utils.ColorString(Palette.PlayerColors[colorId], text);
        }

        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Shapeshift))]
internal static class ShapeshiftColorblindPatch
{
    public static void Postfix(PlayerControl __instance, PlayerControl targetPlayer, bool animate)
    {
        if (!Main.BetterColorblindText.Value || !animate || __instance == null || targetPlayer == null || __instance.Data == null || targetPlayer.Data == null) return;
        if (targetPlayer.Data.PlayerId != __instance.Data.PlayerId) return;

        __instance.StartCoroutine(CoSetColorEarly(__instance));
    }

    private static System.Collections.IEnumerator CoSetColorEarly(PlayerControl player)
    {
        yield return new WaitForSeconds(0.3f);

        if (player && player.cosmetics && player.Data?.DefaultOutfit is { } outfit && Main.BetterColorblindText.Value)
            player.cosmetics.SetColor(outfit.ColorId);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
class ReportDeadBodyPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] NetworkedPlayerInfo target)
    {
        if (!AmongUsClient.Instance.AmHost || __instance == null) return true;
        if (Utils.isHideNSeek) return false;

        int mode = Options.Gamemode.GetValue();
        bool local = __instance == PlayerControl.LocalPlayer;
        // target == null means meeting
        if (mode == 0 && !target && !Utils.CanCallMeetings && Options.DisableAnnoyingMeetingCalls.GetBool())
        {
            Logger.Info($" {__instance.Data?.PlayerName} is calling a meeting too fast, attempt blocked", "ReportDeadBodyPatch");
            return false;
        }
        if (!local)
        {
            var data = __instance.Data;
            if (!data || data.Disconnected || !OnGameStartPatch.PastStartScreen || Utils.IsMeeting) return false;
            if (Options.DetectBadMeeting.GetBool() && (data.IsDead || target && !target.IsDead))
                return EACR.Block(__instance, "invalid meeting request blocked");
        }
        if (mode == 0 || !target && local) return true;
        string action = target ? $"reporting the body of {target.PlayerName}" : "trying to call a meeting";
        Logger.Info($" Stopped {__instance.Data?.PlayerName} {action}", "ReportDeadBodyPatch");
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RemoveProtection))]
internal static class ProtectionRemovedPatch
{
    public static void Postfix() => TeamShield.Pending = true;
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckMurder))]
internal static class MurderRequestPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (!AmongUsClient.Instance.AmHost || !__instance || __instance.AmOwner || !Options.DetectBadKill.GetBool()
            || !OnGameStartPatch.PastStartScreen || Utils.isHideNSeek) return true;
        var source = __instance.Data;
        var victim = target ? target.Data : null;
        if (!source || !source.Role || source.Disconnected || !victim || !victim.Role || victim.Disconnected) return false;
        if (!source.Role.IsImpostor || target == __instance || victim.Role.IsImpostor)
            return EACR.Block(__instance, "invalid kill request blocked");
        // Leave races with another kill or a meeting to the game's own rejection response.
        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
internal static class MurderPlayerPatch
{
    public static void Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] MurderResultFlags resultFlags)
    {
        if (!__instance || !target) return;
        var source = __instance.Data;
        var victim = target.Data;
        bool succeeded = resultFlags.HasFlag(MurderResultFlags.Succeeded);
        if (succeeded) MatchSummary.RecordKill(source, victim);
        if (!AmongUsClient.Instance.AmHost || !victim || !source) return;
        bool shiftAndSeek = Options.Gamemode.GetValue() == 1 && !Utils.isHideNSeek;
        if (succeeded)
        {
            if (shiftAndSeek && victim.PlayerId != __instance.shapeshiftTargetPlayerId)
            {
                Logger.SendInGame($"{source.PlayerName} directly misfired, forcing suicide");
                Logger.Info($" {source.PlayerName} directly misfired, forcing suicide", "MurderPlayer");
                __instance.RpcSetRole(RoleTypes.ImpostorGhost);
            }
            else
            {
                if (string.IsNullOrEmpty(NormalGameEndChecker.firstDeath)) NormalGameEndChecker.firstDeath = victim.PlayerName;
                Logger.Info($" {source.PlayerName} killed {victim.PlayerName}", "MurderPlayer");
            }
        }

        if (succeeded && !Main.DisableInfoWhenDead.Value && (target == PlayerControl.LocalPlayer || Utils.IsDead))
            MeetingHudStartPatch.RefreshNames();

        //1 = Shift and Seek
        if (shiftAndSeek && resultFlags.HasFlag(MurderResultFlags.FailedProtected))
        {
            TeamShield.Pending = true;
            if (victim.PlayerId == __instance.shapeshiftTargetPlayerId)
            {
                MatchSummary.RecordKill(source, victim);
                if (string.IsNullOrEmpty(NormalGameEndChecker.firstDeath)) NormalGameEndChecker.firstDeath = victim.PlayerName;
                Logger.Info($" {source.PlayerName} correctly killed {victim.PlayerName} ", "SNSKillManager");
                target.RpcSetRole(RoleTypes.CrewmateGhost);
            }
            else
            {
                Logger.Info($" {source.PlayerName} misfired trying to kill {victim.PlayerName}. Blocking kill", "SNSKillManager");
            }
        }
    }
}

/*
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckShapeshift))]
internal static class CheckShapeshiftPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (!AmongUsClient.Instance.AmHost) return true;

        // Canceling a Shapeshift freezes the player until they successfully Shapeshift again. Unavoidable game logic.
        if (Options.Gamemode.GetValue() == 1 && !Utils.isHideNSeek && __instance.isNew)
        {
            Logger.Info($" {__instance.Data.PlayerName} shapeshifted during misfire cooldown, making the game temporarily freeze them.", "SNSShapeshiftManager");
            Logger.SendInGame($" {__instance.Data.PlayerName} shapeshifted during misfire cooldown, making the game temporarily freeze them.");
            return false;
        }
        else return true;
    }
}
*/

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CompleteTask))]
class PlayerControlCompleteTaskPatch
{
    public static Dictionary<byte, int> playerTasksCompleted = new Dictionary<byte, int>();

    public static bool Prefix(PlayerControl __instance, uint idx)
    {
        if (!AmongUsClient.Instance.AmHost || !__instance || __instance.AmOwner || !Options.DetectBadTask.GetBool()
            || !OnGameStartPatch.PastStartScreen) return true;
        var data = __instance.Data;
        if (!data || !data.Role || data.Disconnected || data.Tasks == null) return false;
        if (data.Role.IsImpostor || data.FindTaskById(idx) is not { } task)
            return EACR.Block(__instance, "unassigned task blocked");
        return !task.Complete;
    }

    public static void Postfix(PlayerControl __instance, uint idx, bool __runOriginal)
    {
        if (!__runOriginal || !__instance) return;
        var data = __instance.Data;
        if (!data || !data.Role || data.Disconnected) return;
        bool host = AmongUsClient.Instance.AmHost;
        if (data.Role.IsImpostor) return;
        if (MatchSummary.UpdateTasks(data) is not { } progress || !host) return;
        var (completed, total) = progress;
        if (total == 0) return;
        if (progress.RepeatedAfterFinish(playerTasksCompleted.GetValueOrDefault(data.PlayerId)))
            return;
        playerTasksCompleted[data.PlayerId] = completed;
        Logger.Info($" {data.PlayerName} completed {idx}", "TaskPatch");

        if (Options.Gamemode.GetValue() != 2) CalculateTaskWin();
        else if (!Utils.HandlingGameEnd && !Options.NoGameEnd.GetBool() && !data.IsDead && completed == total)
        {
            NormalGameEndChecker.LastWinReason = $"{data.PlayerName} wins! (Completed tasks)";
            Utils.CustomWinnerEndGame(__instance, 1);
        }

        if (Utils.IsDead && !Main.DisableInfoWhenDead.Value) MeetingHudStartPatch.RefreshName(__instance, progress);
    }

    public static void CalculateTaskWin()
    {
        if (!OnGameStartPatch.PastStartScreen || Utils.HandlingGameEnd || Utils.isHideNSeek ||
            Options.Gamemode.GetValue() == 2 || Options.NoGameEnd.GetBool() || !GameData.Instance) return;

        //Logger.Info($" Checking if {GameData.Instance.CompletedTasks} - {ignoredCompletedTasks} >= ({GameData.Instance.TotalTasks} - {ignoredTasks}) * 0.01 * {Options.TaskPercentNeededToWin.GetInt()}", "TaskPatch");

        int percent = Options.TaskPercentNeededToWin.GetInt();
        if (TaskProgress.HasWon(GameData.Instance.CompletedTasks, GameData.Instance.TotalTasks, percent))
        {
            NormalGameEndChecker.LastWinReason = $"Crewmates Win! ({percent}% tasks completed)";
            Utils.ContinueEndGame(GameOverReason.CrewmatesByVote);
        }
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckSporeTrigger))]
public static class PlayerControlCheckSporeTriggerPatch
{
    public static bool Prefix() => !AmongUsClient.Instance.AmHost || !Options.DisableSporeTrigger.GetBool();
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.PlayAnimation))]
public static class PlayAnimationPatch
{
    public static bool Prefix(PlayerControl __instance, byte animType) =>
        (TaskTypes)animType is not (TaskTypes.PrimeShields or TaskTypes.ClearAsteroids or TaskTypes.EmptyGarbage)
        || EACR.AllowAnimation(__instance);
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetScanner))]
public static class SetScannerPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] bool on) =>
        !on || EACR.AllowAnimation(__instance);
}
