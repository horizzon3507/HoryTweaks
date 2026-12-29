namespace HoryTweaks;

internal struct LobbyMode
{
    private struct Override<T> where T : struct, System.IEquatable<T>
    {
        private T original;
        private T? applied;

        internal T Update(T current, T? target)
        {
            // Keep edits made by the host while a mode was active.
            if (!applied.HasValue || !current.Equals(applied.Value)) original = current;
            applied = target;
            return target ?? original;
        }
    }

    private Override<float> cooldown;
    private Override<(int, int)> shift, phantom, viper;
    private bool votedZero;
    internal bool Seek { get; private set; }
    internal readonly bool Active => Seek || votedZero;

    internal float Cooldown(int mode, bool? zeroVote, float current)
    {
        votedZero = mode == 0 && (zeroVote ?? (votedZero && current == 0.001f));
        return cooldown.Update(current, mode == 1 ? 2.5f : mode == 3 ? 1f : votedZero ? 0.001f : null);
    }

    internal ((int, int) Shift, (int, int) Phantom, (int, int) Viper) Rates(
        int mode, (int, int) s, (int, int) p, (int, int) v)
    {
        Seek = mode is 1 or 3;
        return (shift.Update(s, mode == 1 ? (3, 100) : Seek ? (0, 0) : null),
            phantom.Update(p, mode == 3 ? (3, 100) : Seek ? (0, 0) : null),
            viper.Update(v, Seek ? (0, 0) : null));
    }
}
