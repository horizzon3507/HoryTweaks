using System;

namespace HoryTweaks;

// Only count the first explicit claim about each player. Never answer a guess during the match.
internal sealed class RoleClaims
{
    private readonly HashSet<int> named = new();
    private readonly HashSet<string> correctRoles = new();
    private bool missed;
    internal bool Noteworthy => !missed && correctRoles.Count >= 3;

    internal void Observe(MatchStats speaker, Dictionary<byte, MatchStats> roster, string message)
    {
        if (!speaker.Alive || string.IsNullOrWhiteSpace(message) || message.Length > 120 || message[0] == '/') return;
        var rest = message.AsSpan();
        while (!rest.IsEmpty)
        {
            int end = rest.IndexOfAny(',', ';', '\n');
            if (end < 0) end = rest.Length;
            ObserveClaim(speaker, roster, rest[..end].Trim());
            if (end == rest.Length) break;
            rest = rest[(end + 1)..];
        }
    }

    private void ObserveClaim(MatchStats speaker, Dictionary<byte, MatchStats> roster, ReadOnlySpan<char> claim)
    {
        int split = claim.IndexOf(':');
        int skip = 1;
        if (split < 0)
        {
            split = claim.IndexOf(" é ", StringComparison.OrdinalIgnoreCase);
            skip = 3;
        }
        if (split < 0)
        {
            split = claim.IndexOf(" is ", StringComparison.OrdinalIgnoreCase);
            skip = 4;
        }
        if (split <= 0) return;
        var name = claim[..split].Trim();
        var role = claim[(split + skip)..].Trim();
        if (name.IsEmpty || role.IsEmpty) return;
        MatchStats target = null;
        foreach (var row in roster.Values)
        {
            if (!name.Equals(row.Name, StringComparison.OrdinalIgnoreCase)) continue;
            if (target != null) return;
            target = row;
        }
        if (target == null || !target.Alive || target.Client == speaker.Client || speaker.Impostor && target.Impostor) return;
        string guess = role.ToString().ToLowerInvariant() switch
        {
            "engineer" or "engenheiro" or "engenheira" => "Engineer",
            "scientist" or "cientista" => "Scientist",
            "tracker" or "rastreador" or "rastreadora" => "Tracker",
            "detective" or "detetive" => "Detective",
            "judge" or "juiz" or "juíza" => "Judge",
            "noisemaker" or "barulhento" or "barulhenta" => "Noisemaker",
            "shapeshifter" or "metamorfo" => "Shapeshifter",
            "phantom" or "fantasma" => "Phantom",
            "viper" or "víbora" => "Viper",
            _ => null
        };
        if (guess == null || !named.Add(target.Client)) return;
        if (target.Role == guess) correctRoles.Add(guess);
        else missed = true;
    }
}
