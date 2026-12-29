using AmongUs.Data;
using Hazel;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.ShowButtons))]
public static class EndGameManagerPatch
{
    public static void Postfix(EndGameManager __instance)
    {
        Logger.Info(" -------- GAME ENDED --------", "EndGame");

        Utils.ClearLeftoverData();

        if (__instance && AmongUsClient.Instance && AmongUsClient.Instance.AmHost && Options.AutoRejoinLobby.GetBool())
            __instance.Navigation?.NextGame();
    }
}

[HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
class NormalGameEndChecker
{
    public static string LastWinReason = "";
    public static string firstDeath;

    public static bool Prefix() =>
        !Options.NoGameEnd.GetBool() && Options.Gamemode.GetValue() != 2 && !Utils.HandlingGameEnd;

    // Resolve the result once, from the actual end event. Custom modes can override the vanilla reason.
    public static void Finish(GameOverReason reason, IEnumerable<string> impostors)
    {
        if (string.IsNullOrEmpty(LastWinReason))
        {
            LastWinReason = reason switch
            {
                GameOverReason.CrewmatesByVote => "Crewmates Win!",
                GameOverReason.CrewmatesByTask => "Crewmates Win! (Tasks)",
                GameOverReason.ImpostorsByKill or GameOverReason.ImpostorsByVote => "Impostors Win!",
                GameOverReason.ImpostorsBySabotage => "Impostors Win! (Sabotage)",
                _ => reason.ToString()
            };
        }
        if (Options.Gamemode.GetValue() == 2) return;
        string list = string.Join("\n", impostors);
        if (list.Length > 0) LastWinReason += "\n\n" + list;
        if (!string.IsNullOrEmpty(firstDeath)) LastWinReason += "\n\n1st death: " + firstDeath;
    }
}

[HarmonyPatch(typeof(LogicGameFlowHnS), nameof(LogicGameFlowHnS.CheckEndCriteria))]
class HNSGameEndChecker
{
    public static bool Prefix()
    {
        if (Options.NoGameEnd.GetBool()) return false;
        else return true;
    }
}