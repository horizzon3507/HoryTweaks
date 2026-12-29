using AmongUs.GameOptions;

namespace HoryTweaks;

[HarmonyPatch(typeof(Vent), nameof(Vent.EnterVent))]
class EnterVentPatch
{
    public static void Postfix(Vent __instance, [HarmonyArgument(0)] PlayerControl pc)
    {
        if (!AmongUsClient.Instance.AmHost || !pc || !__instance) return;
        var data = pc.Data;
        if (!data || !data.Role || data.Disconnected) return;
        bool impostor = EACR.IsImpostor(data.RoleType);
        if (__instance.Id > 15 || !impostor && data.RoleType != RoleTypes.Engineer && !data.IsDead)
            EACR.VentCheat(pc);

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
