using AmongUs.GameOptions;
using Hazel;
using System;

namespace HoryTweaks;

internal static class EACR
{
    public static bool PlayerControlReceiveRpc(PlayerControl pc, byte callId, MessageReader reader)
    {
        if (!AmongUsClient.Instance.AmHost || !pc || reader == null) return false;
        string reason;
        switch (callId)
        {
            case 101: // Aum Chat
            case 119: // KN Chat
            case 201: // SMC Chat
                var copy = MessageReader.Get(reader);
                try
                {
                    var first = copy.ReadString();
                    var second = copy.ReadString();
                    copy.ReadInt32();
                    if (string.IsNullOrEmpty(first) && string.IsNullOrEmpty(second)) return false;
                }
                catch (Exception) { return false; }
                finally { copy.Recycle(); }
                reason = callId switch { 101 => "Among Us Menu Chat", 119 => "KillNetwork Chat", _ => "SlopMenuCrew Chat" };
                break;
            case unchecked((byte)42069): // 85 AUM
                if (reader.BytesRemaining < 1 || SabotageSystemTypeRepairDamagePatch.ReadAmount(reader) != pc.PlayerId) return false;
                reason = "Among Us Menu";
                break;
            case 250: // KN
                if (reader.BytesRemaining != 0) return false;
                reason = "KillNetwork";
                break;
            case unchecked((byte)420): // 164 Sicko
                reason = "SickoMenu";
                break;
            case 202: // SMC
                reason = "SlopMenuCrew";
                break;
            default: return false;
        }
        if (Options.DetectBadRPC.GetBool()) Punish(pc, $"Sent invalid RPC: {reason}");
        return true;
    }

    internal static bool IsImpostor(RoleTypes role) =>
        role is RoleTypes.Impostor or RoleTypes.Shapeshifter or RoleTypes.Phantom or RoleTypes.Viper;

    internal static bool RpcUpdateSystemCheck(PlayerControl player, SystemTypes system, MessageReader reader)
    {
        bool meeting = Utils.IsMeeting && MeetingHud.Instance.state != MeetingHud.MeetingStates.Animating;
        if (!Options.DetectBadSabotage.GetBool()) return meeting;
        bool invalid = meeting || (system == SystemTypes.Sabotage
            ? player.Data.Role && !player.Data.Role.IsImpostor
            : SystemUpdateRules.InvalidUpdate(system, Utils.GetActiveMapId(), SabotageSystemTypeRepairDamagePatch.ReadAmount(reader)));
        if (invalid) Punish(player, "invalidly sabotaged");
        return meeting;
    }

    internal static void VentCheat(PlayerControl player) =>
        Check(player, Options.DetectBadVent, "invalidly vented");

    internal static void TaskCheat(PlayerControl player) =>
        Check(player, Options.DetectBadTask, "invalidly completed a task");

    internal static void MurderCheat(PlayerControl player) =>
        Check(player, Options.DetectBadKill, "invalidly murdered a player");

    internal static void MeetingCheat(PlayerControl player) =>
        Check(player, Options.DetectBadMeeting, "invalidly called a meeting");

    internal static void CheckAnimation(PlayerControl player)
    {
        if (!AmongUsClient.Instance.AmHost || !player || player.AmOwner || !Options.DetectBadAnimation.GetBool()) return;
        var data = player.Data;
        if (!data || !data.Role || data.Disconnected) return;
        if (IsImpostor(data.RoleType) || GameManager.Instance && GameManager.Instance.LogicOptions?.GetVisualTasks() == false)
            Punish(player, "sent an invalid animation");
    }

    private static void Check(PlayerControl player, OptionItem setting, string reason)
    {
        if (setting.GetBool()) Punish(player, reason);
    }

    private static void Punish(PlayerControl player, string reason)
    {
        var client = AmongUsClient.Instance;
        var data = player ? player.Data : null;
        if (!client || !client.AmHost || !data || data.Disconnected || data.ClientId < 0) return;
        string message = $"{data.PlayerName} {reason} (hacking)";
        int penalty = Options.HackingPunishment.GetValue();
        if (data.ClientId != client.HostId && penalty is 0 or 1) client.KickPlayer(data.ClientId, penalty == 0);
        Logger.SendInGame(message);
        Logger.Info($" {message}", "EACR");
    }
}
