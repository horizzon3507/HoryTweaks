namespace HoryTweaks;

internal enum KillKind { Off, Normal, Viper, Cleaner }

// Chosen in the Evil Tweaks page and kept in memory only. A match consumes it, so the next one starts clean.
internal static class EvilSelection
{
    // A player's task count travels as one byte, so 255 is the most anyone can hold.
    internal const int TasksPerKind = byte.MaxValue / 3;

    internal static bool Vent, LightningKill, HundredTasks, FakeVisual;
    internal static byte? Paint;
    // The game's RoleTypes value the host wants to start with.
    internal static ushort? Class;
    internal static KillKind Kill;
    internal static bool Any => Vent || LightningKill || HundredTasks || Paint != null || Class != null || Kill != KillKind.Off || FakeVisual;

    internal static void Clear()
    {
        Vent = LightningKill = HundredTasks = FakeVisual = false;
        Paint = null;
        Class = null;
        Kill = KillKind.Off;
    }
}
