using System;

namespace HoryTweaks;

internal static class MeetingVotes
{
    internal static bool Open(MeetingHud meeting) => meeting && meeting.CurrentState is
        MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted;

    internal static void Complete(MeetingHud meeting, bool count)
    {
        if (!Open(meeting)) return;
        var states = Array.Empty<MeetingHud.VoterState>();
        NetworkedPlayerInfo exiled = null;
        bool tie = false;
        if (count)
        {
            var areas = meeting.playerStates;
            if (areas == null || !GameData.Instance) return;
            states = new MeetingHud.VoterState[areas.Length];
            for (int i = 0; i < states.Length; i++)
            {
                var area = areas[i];
                if (!area) return;
                states[i] = new() { VoterId = area.PlayerId, VotedForId = area.VotedForId };
            }

            var votes = meeting.CalculateVotes();
            if (votes == null) return;
            if (votes.Count > 0)
            {
                var winner = votes.MaxPair(out tie);
                if (!tie && winner.Value > 0)
                {
                    var target = GameData.Instance.GetPlayerById(winner.Key);
                    if (target && !target.Disconnected && !target.IsDead) exiled = target;
                }
            }
        }
        meeting.RpcVotingComplete(states, exiled, tie, false, 0);
    }
}
