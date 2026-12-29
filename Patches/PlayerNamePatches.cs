namespace HoryTweaks;

[HarmonyPatch]
internal static class PlayerNamePatches
{
    // Only the host runs CheckName. Rich text in a requested name would reach every client.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckName)), HarmonyPrefix]
    private static void Sanitize(ref string playerName)
    {
        string clean = PlayerName.WithoutTags(playerName);
        if (clean != playerName) playerName = string.IsNullOrWhiteSpace(clean) ? PlayerName.Fallback : clean;
    }
}
