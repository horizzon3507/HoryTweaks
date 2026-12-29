namespace HoryTweaks;

internal readonly record struct TaskProgress(int Completed, int Total)
{
    public override string ToString() => $"  {Completed}/{Total}";

    internal bool RepeatedAfterFinish(int previous) => Total > 0 && Completed == Total && previous == Total;

    internal static bool HasWon(int completed, int total, int percent) =>
        total > 0 && percent is > 0 and <= 100 && completed * 100L >= total * (long)percent;
}
