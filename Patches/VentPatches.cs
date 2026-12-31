using Hazel;

namespace HoryTweaks;

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleRpc))]
internal static class VentRequestPatch
{
    public static bool Prefix(PlayerPhysics __instance, byte callId, MessageReader reader)
    {
        var call = (RpcCalls)callId;
        if (call is not (RpcCalls.EnterVent or RpcCalls.ExitVent) || !AmongUsClient.Instance.AmHost
            || !Options.DetectBadVent.GetBool()) return true;
        var player = __instance.myPlayer;
        if (!player || !ShipStatus.Instance) return false;
        if (!EACR.TryPayload(reader, stackalloc byte[5], out var packet) || !packet.Number(out uint id))
            return EACR.Block(player, "malformed vent request blocked");
        var data = player.Data;
        if (!data || data.Disconnected || !data.Role) return false;
        if (call == RpcCalls.EnterVent && !Utils.isHideNSeek && !data.IsDead && !data.Role.CanVent)
            return EACR.Block(player, "invalid vent entry blocked");
        var vents = ShipStatus.Instance.AllVents;
        if (vents == null) return false;
        foreach (var vent in vents) if (vent && vent.Id == id) return true;
        return EACR.Block(player, "unknown vent blocked");
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.EnterVent))]
class EnterVentPatch
{
    public static void Postfix(Vent __instance, [HarmonyArgument(0)] PlayerControl pc)
    {
        if (!AmongUsClient.Instance.AmHost || !pc || !__instance) return;
        var data = pc.Data;
        if (!data || !data.Role || data.Disconnected) return;
        bool impostor = EACR.IsImpostor(data.RoleType);
        if (!impostor || !pc.MyPhysics) return;
        bool blocked = Options.Gamemode.GetValue() switch
        {
            1 => !Options.SNSImpostorsCanVent.GetBool(),
            3 => !Options.PNSImpostorsCanVent.GetBool(),
            _ => false
        };
        if (!blocked) return;
        pc.MyPhysics.RpcBootFromVent(__instance.Id);
        string message = $"{data.PlayerName} tried to vent as Impostor, but got blocked";
        Logger.SendInGame(message);
        Logger.Info(message, "VentManager");
    }
}
