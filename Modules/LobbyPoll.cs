using System;

namespace HoryTweaks;

internal sealed class LobbyPoll
{
    internal sealed record Choice(string Name, byte Id, bool Enabled, bool ZeroCooldown = false)
    {
        internal int Votes { get; set; }
    }

    private readonly Dictionary<int, int> voters = new();
    private readonly Choice[] choices;

    private readonly double opensAt;
    private double closesAt;
    private readonly int duration;
    internal bool IsMap { get; }
    private string Topic => IsMap ? "Map" : "Gamemode";

    internal LobbyPoll(bool map, int seconds, double opensAt, params Choice[] choices)
    {
        IsMap = map;
        duration = seconds;
        this.opensAt = opensAt;
        this.choices = choices;
    }

    internal bool HasChoices => choices.Any(c => c.Enabled);
    internal bool Closed(double now) => closesAt > 0 && now >= closesAt;
    internal bool Open(double now)
    {
        if (closesAt > 0 || now < opensAt || !HasChoices) return false;
        closesAt = now + duration;
        return true;
    }

    internal void Vote(int clientId, string text, double now)
    {
        if (closesAt == 0 || Closed(now) || text.Length != 7 || !text.StartsWith("/vote ", StringComparison.Ordinal)) return;
        int index = text[6] - 'a';
        if ((uint)index >= choices.Length || !choices[index].Enabled || !voters.TryAdd(clientId, index)) return;
        choices[index].Votes++;
    }

    internal void Leave(int clientId, double now)
    {
        if (!Closed(now) && voters.Remove(clientId, out int index)) choices[index].Votes--;
    }

    internal string Announcement => $"{Topic} vote!\n{Ballot}\n/vote [letter] ({duration}s)";

    internal string Ballot => string.Join("\n", choices.Select((c, i) => c.Enabled ? $"{(char)('A' + i)}: {c.Name}" : null)
        .Where(line => line != null));

    internal (Choice Winner, string Message) Result()
    {
        Choice best = null;
        bool tied = false;
        var totals = new System.Text.StringBuilder();
        foreach (var choice in choices)
        {
            if (!choice.Enabled) continue;
            totals.Append($"\n{choice.Name}: {choice.Votes}");
            if (best == null || choice.Votes > best.Votes)
            {
                best = choice;
                tied = false;
            }
            else if (choice.Votes == best.Votes) tied = true;
        }
        if (best == null || best.Votes == 0) return (null, "No one voted.");
        if (tied) return (null, $"{Topic} vote tied.\n{totals}");
        return (best, $"Winner: {best.Name} ({best.Votes})\n{totals}");
    }
}

internal enum PollKind { None, Map, Mode }

internal sealed class PollSchedule
{
    private double mapAt, modeAt;

    internal PollSchedule(double now, int? mapDelay, int? modeDelay)
    {
        mapAt = now + mapDelay ?? double.PositiveInfinity;
        modeAt = now + modeDelay ?? double.PositiveInfinity;
    }

    internal bool Pending => !double.IsPositiveInfinity(mapAt) || !double.IsPositiveInfinity(modeAt);

    internal bool Due(double now) => now >= Math.Min(mapAt, modeAt);

    internal PollKind TakeDue(double now, bool busy)
    {
        if (busy || !Due(now)) return PollKind.None;
        if (mapAt <= modeAt)
        {
            mapAt = double.PositiveInfinity;
            return PollKind.Map;
        }
        modeAt = double.PositiveInfinity;
        return PollKind.Mode;
    }
}
