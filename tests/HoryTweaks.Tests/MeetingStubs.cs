internal sealed class GameData
{
    internal static GameData Instance = new();
    internal NetworkedPlayerInfo Player = new("voter", 0, 1);
    internal NetworkedPlayerInfo GetPlayerById(byte id) => Player.PlayerId == id ? Player : null;
    public static implicit operator bool(GameData data) => data != null;
}

internal sealed record PlayerVoteArea(byte PlayerId, byte VotedForId)
{
    public static implicit operator bool(PlayerVoteArea area) => area != null;
}

internal sealed class MeetingHud
{
    internal enum MeetingStates { Animating, Discussion, NotVoted, Voted, Results, Proceeding }
    internal struct VoterState { public byte VoterId, VotedForId; }
    internal MeetingStates CurrentState = MeetingStates.NotVoted;
    internal PlayerVoteArea[] playerStates = [new(0, 1), new(1, 0)];
    internal readonly VoteTotals Totals = new();
    internal VoteTotals CalculateVotes() => Totals;
    internal VoterState[] Sent;
    internal NetworkedPlayerInfo Exiled;
    internal bool Tie;
    public static implicit operator bool(MeetingHud hud) => hud != null;
    internal void RpcVotingComplete(VoterState[] states, NetworkedPlayerInfo target, bool tie, bool anonymous, ushort extra)
    {
        (Sent, Exiled, Tie) = (states, target, tie);
        CurrentState = MeetingStates.Results;
    }
}

internal sealed class VoteTotals : Dictionary<byte, int>
{
    internal KeyValuePair<byte, int> MaxPair(out bool tie)
    {
        var best = this.OrderByDescending(p => p.Value).First();
        tie = Values.Count(x => x == best.Value) > 1;
        return best;
    }
}
