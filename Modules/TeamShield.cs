using AmongUs.GameOptions;

namespace HoryTweaks;

internal static class TeamShield
{
    internal static bool Pending { get; set; }

    internal static bool Due(bool second)
    {
        bool due = second || Pending;
        Pending = false;
        return due;
    }

    internal static void Refresh(bool force = false)
    {
        Pending = false;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || !force && player.protectedByGuardianId != -1) continue;
            var data = player.Data;
            if (!data || data.Disconnected || data.IsDead || data.RoleType == RoleTypes.Shapeshifter) continue;
            var cosmetics = player.cosmetics;
            if (!cosmetics) continue;
            player.RpcProtectPlayer(player, cosmetics.ColorId);
            data.MarkDirty();
        }
    }
}
