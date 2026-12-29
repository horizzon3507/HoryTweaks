namespace HoryTweaks;

internal sealed class AutoStartClock
{
    private double readyAt = double.PositiveInfinity;
    private double nextCheck;
    internal bool Ready { get; private set; }
    internal bool Automatic { get; private set; }

    internal void Reset(double now, int? delay)
    {
        readyAt = now + delay ?? double.PositiveInfinity;
        Automatic = false;
        Invalidate();
    }

    internal void Invalidate()
    {
        Ready = false;
        nextCheck = 0;
    }

    // Only the lobby UI may reuse readiness. BeginGame always checks live players.
    internal bool Refresh(double now, System.Func<bool> validate)
    {
        if (now < nextCheck) return false;
        Ready = validate();
        nextCheck = now + (Ready ? 0.2 : 0.05);
        return true;
    }

    internal bool TryStart(double now, int players, int minimum)
    {
        if (Automatic || !Ready || now < readyAt || players < minimum) return false;
        Automatic = true;
        return true;
    }
}
