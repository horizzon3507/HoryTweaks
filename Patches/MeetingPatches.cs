using UnityEngine;

namespace HoryTweaks;

// Old patch for roles and abilities. Might use later.
/*
[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
public static class CheckForEndVotingPatch
{
    public static bool Prefix(MeetingHud __instance)
    {
        if (!AmongUsClient.Instance.AmHost) return true;

        if (!__instance.playerStates.All(ps => ps.AmDead || ps.DidVote)) return true;

        var votes = __instance.CalculateVotes();
        var visualVotes = new List<MeetingHud.VoterState>();

        foreach (var ps in __instance.playerStates)
        {
            if (ps == null) continue;

            byte voterId = ps.TargetPlayerId;
            byte votedFor = ps.VotedFor;
            PlayerControl pc = GameData.Instance.GetPlayerById(voterId)?.Object;
            if (pc == null) continue;
            if (votedFor == byte.MaxValue) continue;
            if (!votes.ContainsKey(votedFor)) votes[votedFor] = 0;

            visualVotes.Add(new MeetingHud.VoterState { VoterId = voterId, VotedForId = votedFor });

            if (!PlayerControlCompleteTaskPatch.playerTasksCompleted.ContainsKey(voterId)) PlayerControlCompleteTaskPatch.playerTasksCompleted[voterId] = 0;
            if (!MurderPlayerPatch.killCount.ContainsKey(voterId)) MurderPlayerPatch.killCount[voterId] = 0;

            int extraVotes = 0;
            int extraVotesCrewmate = Options.ExtraVotesCrewmate.GetInt();
            int extraVotesImpostor = Options.ExtraVotesImpostor.GetInt();
            int extraVotesPerTask = (int)(Options.ExtraVotesPerTask.GetFloat()*PlayerControlCompleteTaskPatch.playerTasksCompleted[voterId]+0.1f);
            int extraVotesPerKill = (int)(Options.ExtraVotesPerKill.GetFloat()*MurderPlayerPatch.killCount[voterId]+0.1f);

            if (!votes.TryGetValue(votedFor, out int currentVotes)) currentVotes = 0;            

            for (int i = 0; i < extraVotes; i++)
            {
                visualVotes.Add(new MeetingHud.VoterState { VoterId = voterId, VotedForId = votedFor });
                votes[votedFor]++;
            }
        }

        var max = votes.MaxPair(out var tie);
        var exiled = GameData.Instance.AllPlayers.ToArray().FirstOrDefault(p => !tie && p.PlayerId == max.Key);
        var statesArray = visualVotes.ToArray();

        __instance.RpcVotingComplete(statesArray, exiled, tie);

        return false;
    }
}
*/

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
class MeetingHudStartPatch
{
    private static bool MaySeeRoles => AmongUsClient.Instance && AmongUsClient.Instance.AmHost &&
        Utils.InGame && Utils.IsDead && !Main.DisableInfoWhenDead.Value;

    private static readonly Dictionary<byte, string> Decorated = new();
    private static readonly List<TMPro.TextMeshPro> MeetingLabels = new();

    public static void Postfix(MeetingHud __instance)
    {
        FixedUpdate.Afk.Clear();
        MeetingLabels.Clear();
        if (!MaySeeRoles || !GameData.Instance) return;
        foreach (var playerState in __instance.playerStates)
        {
            if (!playerState || !playerState.NameText) continue;
            var player = GameData.Instance.GetPlayerById(playerState.PlayerId)?.Object;
            if (!player || !player.Data || !player.Data.Role) continue;

            var textTemplate = playerState.NameText;
            var taskText = GetProgressText(player);

            var taskTextMeeting = UnityEngine.Object.Instantiate(textTemplate);
            taskTextMeeting.transform.SetParent(textTemplate.transform);
            taskTextMeeting.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            taskTextMeeting.fontSize = 1.6f;
            taskTextMeeting.text = taskText;
            taskTextMeeting.gameObject.name = "TaskTextMeeting";
            MeetingLabels.Add(taskTextMeeting);
            taskTextMeeting.enableWordWrapping = false;
            taskTextMeeting.enabled = player.AmOwner || player.PlayerId == playerState.PlayerId;
        }
    }

    internal static void CheckVisibility()
    {
        if (Decorated.Count == 0 && MeetingLabels.Count == 0 || MaySeeRoles) return;
        ClearLabels();
        if (Utils.InGame && !Utils.IsDead)
            Logger.Warn("Removed spectator labels after a change to living status", "EACR");
    }

    internal static void RefreshVisibility()
    {
        if (MaySeeRoles) RefreshNames();
        else ClearLabels();
    }

    internal static void RefreshNames()
    {
        if (!MaySeeRoles) return;
        foreach (var player in PlayerControl.AllPlayerControls) Decorate(player, null);
    }

    internal static void RefreshName(PlayerControl player, TaskProgress? progress = null)
    {
        if (MaySeeRoles) Decorate(player, progress);
    }

    private static void Decorate(PlayerControl player, TaskProgress? progress)
    {
        if (!player || !player.Data || !player.Data.Role || !player.cosmetics || !player.cosmetics.nameText) return;
        string text = $"{player.Data.PlayerName}<size=90%>{GetProgressText(player, progress)}</size>";
        Decorated[player.PlayerId] = text;
        player.cosmetics.nameText.text = text;
    }

    internal static void ClearLabels()
    {
        if (Decorated.Count > 0 && PlayerControl.AllPlayerControls != null)
        {
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                if (!player || !Decorated.TryGetValue(player.PlayerId, out var text) || !player.Data || !player.cosmetics) continue;
                var label = player.cosmetics.nameText;
                if (label && label.text == text) label.text = player.Data.PlayerName;
            }
        }
        Decorated.Clear();
        foreach (var label in MeetingLabels) if (label) label.enabled = false;
        MeetingLabels.Clear();
    }

    private static string GetProgressText(PlayerControl player, TaskProgress? current = null)
    {
        byte id = player.PlayerId;
        if (!Utils.StoredRoleText.TryGetValue(id, out var role)) role = Utils.GetRoleText(player);
        if (player.Data.Role.IsImpostor)
            return $"<color=red>({MatchSummary.Kills(id)}†)</color> - {role}";

        var progress = current ?? MatchSummary.UpdateTasks(player.Data) ?? default;
        return $"<color=green>({progress.Completed}/{progress.Total})</color> - {role}";
    }

    [HarmonyPatch(typeof(LogicOptionsNormal), nameof(LogicOptionsNormal.GetAnonymousVotes))]
    public static class LogicOptionsNormalGetAnonymousVotesPatch
    {
        public static void Postfix(ref bool __result)
        {
            if (Utils.IsDead)
            {
                __result = false;
            }
        }
    }
}

[HarmonyPatch]
internal static class GhostLabels
{
    // A successful kill request precedes death. Wait for the actual local death before revealing anything.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die)), HarmonyPostfix]
    private static void Died(PlayerControl __instance)
    {
        if (__instance && __instance.AmOwner) MeetingHudStartPatch.RefreshNames();
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Revive)), HarmonyPostfix]
    private static void Revived(PlayerControl __instance)
    {
        if (__instance && __instance.AmOwner) MeetingHudStartPatch.CheckVisibility();
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected)), HarmonyPrefix]
    private static void Reset() => MeetingHudStartPatch.ClearLabels();
}
