namespace HoryTweaks;

// Chosen in the Evil Tweaks page and kept in memory only. A match consumes it, so the next one starts clean.
internal static class EvilSelection
{
    // A player's task count travels as one byte, so 255 is the most anyone can hold.
    internal const int TasksPerKind = byte.MaxValue / 3;

    internal static bool Mario, LightningKill, HundredTasks;
    internal static byte? Paint;
    internal static bool Any => Mario || LightningKill || HundredTasks || Paint != null;

    internal static void Clear()
    {
        Mario = LightningKill = HundredTasks = false;
        Paint = null;
    }
}
