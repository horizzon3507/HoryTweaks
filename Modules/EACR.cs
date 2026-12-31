using AmongUs.GameOptions;
using Hazel;
using System;

namespace HoryTweaks;

internal static class EACR
{
    internal static bool TryPayload(MessageReader reader, Span<byte> copy, out RpcPayload payload)
    {
        payload = default;
        if (reader == null || reader.Buffer is not { } buffer) return false;
        int offset = reader.Offset, position = reader.Position, length = reader.Length;
        int size = buffer.Length;
        if ((uint)offset > size || (uint)length > size - offset || (uint)position > length ||
            length - position > copy.Length) return false;
        int count = length - position;
        for (int i = 0; i < count; i++) copy[i] = buffer[offset + position + i];
        payload = new(copy[..count]);
        return true;
    }

    internal static bool AllowRpc(PlayerControl pc, RpcCalls call, MessageReader reader, out string chat)
    {
        chat = null;
        switch (call)
        {
            case (RpcCalls)85 or (RpcCalls)101 or (RpcCalls)119 or (RpcCalls)164 or (RpcCalls)201 or (RpcCalls)202 or (RpcCalls)250:
                if (!Options.DetectBadRPC.GetBool() || !TryPayload(reader, stackalloc byte[1200], out var custom)) return true;
                if (custom.Signature((byte)call, pc.PlayerId) is not { } reason) return true;
                // Empty and one-byte IDs overlap other mods. Never ban on those alone.
                if ((byte)call is 85 or 164 or 250)
                {
                    Notify(pc, $"possible {reason} RPC");
                    return true;
                }
                Punish(pc, $"sent an invalid RPC ({reason})");
                return false;
            case RpcCalls.SetRole or RpcCalls.StartMeeting or RpcCalls.MurderPlayer or RpcCalls.ProtectPlayer
                or RpcCalls.Shapeshift or RpcCalls.SetName or RpcCalls.SetColor:
                // Online servers can also send authoritative results. A local host never receives its own broadcasts.
                if (!AmongUsClient.Instance.AmLocalHost || !Options.DetectBadRPC.GetBool()) return true;
                Notify(pc, $"blocked host-only {call} RPC");
                return false;
            case RpcCalls.SendChat:
                if (Options.DetectBadRPC.GetBool() && !Chat.Allow(pc.OwnerId, Environment.TickCount64))
                    return Block(pc, "chat flood blocked");
                break;
            case RpcCalls.CheckVanish or RpcCalls.CheckMurder or RpcCalls.CheckShapeshift or RpcCalls.CheckProtect:
            case RpcCalls.CheckName or RpcCalls.CheckColor or RpcCalls.PlayAnimation
                or RpcCalls.ReportDeadBody or RpcCalls.SetScanner or RpcCalls.CompleteTask or RpcCalls.CheckAppear:
                break;
            default: return true;
        }

        if (TryPayload(reader, stackalloc byte[362], out var payload))
        {
            bool valid = call switch
            {
                RpcCalls.SendChat => payload.Text(120, out chat),
                RpcCalls.CheckName => payload.Text(PlayerName.Limit, out var name) && !string.IsNullOrWhiteSpace(name),
                RpcCalls.SetScanner => payload.Length == 2 && payload.Flag,
                RpcCalls.CheckVanish => payload.Length is 0 or 4,
                RpcCalls.ReportDeadBody => payload.Length == 1 && (payload.First == byte.MaxValue ||
                    !Options.DetectBadMeeting.GetBool() || GameData.Instance && GameData.Instance.GetPlayerById(payload.First)),
                RpcCalls.CheckAppear => payload.Length == 1 && payload.Flag,
                RpcCalls.CompleteTask => payload.Number(out _),
                RpcCalls.CheckMurder or RpcCalls.CheckShapeshift or RpcCalls.CheckProtect =>
                    payload.Target(call == RpcCalls.CheckShapeshift),
                _ => payload.Length == 1
            };
            if (valid) return AllowAbility(pc, call);
        }
        if (Options.DetectBadRPC.GetBool()) Notify(pc, $"malformed {call} RPC blocked");
        return false;
    }

    private static bool AllowAbility(PlayerControl pc, RpcCalls call)
    {
        if (call is not (RpcCalls.CheckProtect or RpcCalls.CheckShapeshift or RpcCalls.CheckVanish or RpcCalls.CheckAppear)
            || !Options.DetectBadRPC.GetBool() || !OnGameStartPatch.PastStartScreen || !Utils.InGame) return true;
        var data = pc.Data;
        if (!data || data.Disconnected || !data.Role) return false;
        var expected = call switch
        {
            RpcCalls.CheckProtect => RoleTypes.GuardianAngel,
            RpcCalls.CheckVanish or RpcCalls.CheckAppear => RoleTypes.Phantom,
            _ => RoleTypes.Shapeshifter
        };
        if (data.RoleType == expected) return true;
        Notify(pc, $"invalid {call} request blocked");
        return false;
    }

    internal static bool IsImpostor(RoleTypes role) =>
        role is RoleTypes.Impostor or RoleTypes.Shapeshifter or RoleTypes.Phantom or RoleTypes.Viper;

    internal static bool RpcUpdateSystemCheck(PlayerControl player, SystemTypes system, MessageReader reader)
    {
        bool meeting = Utils.IsMeeting && MeetingHud.Instance.state != MeetingHud.MeetingStates.Animating;
        if (!Options.DetectBadSabotage.GetBool()) return meeting;
        if (meeting) return true;
        if (system != SystemTypes.Sabotage && !SystemUpdateRules.Checked(system)) return false;
        if (!TryPayload(reader, stackalloc byte[1], out var payload) || payload.Length != 1)
        {
            Notify(player, "malformed system update blocked");
            return true;
        }
        var data = player.Data;
        bool invalid = system == SystemTypes.Sabotage
            ? data.Role && !data.Role.IsImpostor && data.RoleType != RoleTypes.ImpostorGhost
            : SystemUpdateRules.InvalidUpdate(system, Utils.GetActiveMapId(), payload.First);
        if (invalid) Notify(player, "invalid system update blocked");
        return invalid;
    }

    internal static bool Block(PlayerControl player, string reason)
    {
        Notify(player, reason);
        return false;
    }

    internal static bool AllowAnimation(PlayerControl player)
    {
        if (!AmongUsClient.Instance.AmHost || !player || player.AmOwner || !Options.DetectBadAnimation.GetBool()) return true;
        var data = player.Data;
        if (!data || !data.Role || data.Disconnected) return false;
        if (data.Role.IsImpostor || GameManager.Instance && GameManager.Instance.LogicOptions?.GetVisualTasks() == false)
            return Block(player, "invalid task animation blocked");
        return true;
    }

    private static readonly Dictionary<int, long> Alerts = new(15);
    private static readonly ChatRate Chat = new();
    internal static void Reset()
    {
        Alerts.Clear();
        Chat.Clear();
    }

    internal static void Forget(int id)
    {
        Alerts.Remove(id);
        Chat.Forget(id);
    }

    private static void Notify(PlayerControl player, string reason) => Report(player, reason, false);
    private static void Punish(PlayerControl player, string reason) => Report(player, reason, true);

    private static void Report(PlayerControl player, string reason, bool actionable)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost || !player || player.AmOwner) return;
        var data = player.Data;
        if (!data || data.Disconnected) return;
        int id = data.ClientId;
        if (id < 0 || id == client.HostId || player.OwnerId != id || client.GetClient(id)?.Character != player) return;
        int penalty = actionable ? Options.HackingPunishment.GetValue() : 2;
        long now = Environment.TickCount64;
        if (penalty == 2 && now < Alerts.GetValueOrDefault(id)) return;
        Alerts[id] = now + 3000;
        string message = $"[EACR] {LocalPages.Plain(data.PlayerName)} (ID{data.PlayerId}) {reason}";
        if (penalty is 0 or 1) client.KickPlayer(id, penalty == 0);
        Logger.SendInGame(message);
        Logger.Info($" {message}", "EACR");
    }
}
