namespace HoryTweaks;

// Chosen in the Evil Tweaks page and kept in memory only. A match consumes it, so the next one starts clean.
internal static class EvilSelection
{
    internal static bool Mario;
    internal static bool Any => Mario;

    internal static void Clear() => Mario = false;
}
