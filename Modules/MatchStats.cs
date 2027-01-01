namespace HoryTweaks;

internal sealed class MatchStats(int client, string name, string role, string color, bool impostor)
{
    internal int Client => client;
    internal string Name { get; } = LocalPages.Plain(name);
    internal string Role => role;
    internal string Color => color;
    internal bool Impostor => impostor;
    internal int ColorId { get; init; }
    internal TaskProgress? Tasks { get; private set; }

    internal void RecordTasks(int clientId, TaskProgress progress)
    {
        if (client != clientId || impostor || Left || progress.Total == 0 && Tasks.HasValue) return;
        Tasks = progress;
    }

    internal int Kills { get; private set; }
    internal bool Left { get; private set; }
    private bool dead;
    internal bool Alive => !dead && !Left;
    internal RoleClaims Claims { get; private set; }
    internal void ObserveClaims(Dictionary<byte, MatchStats> roster, string message) =>
        (Claims ??= new()).Observe(this, roster, message);

    internal bool Leave()
    {
        if (Left) return false;
        return Left = true;
    }

    internal bool Die(MatchStats killer = null)
    {
        if (Left || dead) return false;
        dead = true;
        if (killer != null && killer != this) killer.Kills++;
        return true;
    }
}
