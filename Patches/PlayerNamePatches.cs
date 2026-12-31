namespace HoryTweaks;

[HarmonyPatch]
internal static class PlayerNamePatches
{
    internal static readonly LobbyNames Aliases = new();

    internal static void Rename(PlayerControl player, string name)
    {
        var host = AmongUsClient.Instance;
        if (!host || !host.AmHost || !Utils.IsLobby || !player) return;
        var data = player.Data;
        if (!data || data.Disconnected || player.OwnerId != data.ClientId ||
            host.GetClient(data.ClientId) is not { } client || client.Character != player ||
            !Aliases.Set(data.ClientId, player.NetId, name, player.AmOwner)) return;
        if (data.PlayerName == name && client.PlayerName == name) return;

        // Synchronize the default outfit and ClientData before the vanilla broadcast. Leave the profile untouched.
        data.UpdateName(name, client);
        player.RpcSetName(name);
    }

    private static string Alias(PlayerControl player) =>
        Aliases.Active && player && Utils.IsLobby && AmongUsClient.Instance && AmongUsClient.Instance.AmHost
            ? Aliases.Get(player.OwnerId, player.NetId, player.AmOwner) : null;

    private static string RosterAlias(NetworkedPlayerInfo data)
    {
        if (!Aliases.Active || !data || data.Disconnected || !Utils.IsLobby) return null;
        var player = data.Object;
        return player && player.OwnerId == data.ClientId ? Alias(player) : null;
    }

    // Only the host runs CheckName. Rich text in a requested name would reach every client.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckName)), HarmonyPrefix]
    internal static bool Sanitize(PlayerControl __instance, ref string playerName)
    {
        if (Alias(__instance) is { } alias)
        {
            Rename(__instance, alias);
            return false;
        }
        string clean = PlayerName.WithoutTags(playerName);
        if (clean != playerName) playerName = string.IsNullOrWhiteSpace(clean) ? PlayerName.Fallback : clean;
        return true;
    }

    // SetAppearanceFromSaveData and ClientInitialize both pass through SetName.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetName)), HarmonyPrefix]
    internal static void KeepAlias(PlayerControl __instance, ref string playerName)
    {
        if (Alias(__instance) is { } alias) playerName = alias;
    }

    // CoSetName can finish after a newer command. A profile sync can also write both names directly.
    [HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.PlayerName), MethodType.Setter), HarmonyPrefix]
    internal static void KeepOutfitName(NetworkedPlayerInfo __instance, ref string __0)
    {
        if (RosterAlias(__instance) is { } alias) __0 = alias;
    }

    [HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.UpdateName)), HarmonyPrefix]
    internal static void KeepClientName(NetworkedPlayerInfo __instance, ref string __0) =>
        KeepOutfitName(__instance, ref __0);

    // A roster refresh can replace the outfit without calling SetName. Do not echo another RPC.
    [HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.Deserialize)), HarmonyPostfix]
    internal static void Restore(NetworkedPlayerInfo __instance)
    {
        if (RosterAlias(__instance) is not { } alias) return;
        var player = __instance.Object;
        var client = AmongUsClient.Instance.GetClient(__instance.ClientId);
        if (client == null || client.Character != player || (__instance.PlayerName == alias && client.PlayerName == alias)) return;
        __instance.UpdateName(alias, client);
        player.RawSetName(alias);
    }
}
