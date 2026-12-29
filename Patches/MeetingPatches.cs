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
    public static void Postfix(MeetingHud __instance)
    {
        FixedUpdate.Afk.Clear();
        if (!AmongUsClient.Instance.AmHost || !Utils.IsDead || Main.DisableInfoWhenDead.Value || !GameData.Instance) return;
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
            taskTextMeeting.enableWordWrapping = false;
            taskTextMeeting.enabled = player.AmOwner || player.PlayerId == playerState.PlayerId;
        }
    }

    internal static void RefreshNames()
    {
        foreach (var player in PlayerControl.AllPlayerControls) RefreshName(player);
    }

    internal static void RefreshName(PlayerControl player, TaskProgress? progress = null)
    {
        if (!player || !player.Data || !player.Data.Role || !player.cosmetics || !player.cosmetics.nameText) return;
        player.cosmetics.nameText.text = $"{player.Data.PlayerName}<size=90%>{GetProgressText(player, progress)}</size>";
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