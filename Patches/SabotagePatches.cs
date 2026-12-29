using Hazel;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch(typeof(SabotageSystemType), nameof(SabotageSystemType.UpdateSystem))]
public static class SabotageSystemTypeRepairDamagePatch
{
    private static bool Prefix([HarmonyArgument(0)] PlayerControl player, [HarmonyArgument(1)] MessageReader msgReader)
    {
        if (!AmongUsClient.Instance.AmHost) return true;
        if (!player || !player.Data || msgReader == null || msgReader.BytesRemaining < 1) return false;
        if (!Options.Sabotages.TryGetValue(Options.Gamemode.GetValue(), out var rules)) return true;
        var system = (SystemTypes)ReadAmount(msgReader);
        if ((!player.Data.IsDead || Options.DeadImpostorsCanSabotage.GetBool()) &&
            (!rules.TryGetValue(system, out var setting) || !setting.GetBool())) return true;

        Logger.Info($" Sabotage {system} by: {player.Data.PlayerName} was blocked", "SabotageCheck");
        return false;
    }

    internal static byte ReadAmount(MessageReader reader)
    {
        var copy = MessageReader.Get(reader);
        try { return copy.ReadByte(); }
        finally { copy.Recycle(); }
    }

    public static void Postfix(SabotageSystemType __instance, bool __runOriginal)
    {
        if (!__runOriginal || !AmongUsClient.Instance.AmHost || !Options.CustomizeSabotages.GetBool()) return;
        __instance.Timer = Options.SabotageCooldown.GetInt();
        __instance.IsDirty = true;
    }
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CloseDoorsOfType))]
class ShipStatusCloseDoorsPatch
{
    public static bool Prefix() =>
        !AmongUsClient.Instance.AmHost || !Options.Sabotages.TryGetValue(Options.Gamemode.GetValue(), out var rules)
        || !rules[SystemTypes.Doors].GetBool();
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.UpdateSystem), typeof(SystemTypes), typeof(PlayerControl), typeof(MessageReader))]
public static class MessageReaderUpdateSystemPatch
{
    public static bool Prefix(ShipStatus __instance, [HarmonyArgument(0)] SystemTypes systemType, [HarmonyArgument(1)] PlayerControl player, [HarmonyArgument(2)] MessageReader reader)
    {
        if (systemType is
            SystemTypes.Ventilation
            or SystemTypes.Security
            or SystemTypes.Decontamination
            or SystemTypes.Decontamination2
            or SystemTypes.Decontamination3
            or SystemTypes.MedBay) return true;

        if (!AmongUsClient.Instance.AmHost) return true;
        if (!player || !player.Data || reader == null || reader.BytesRemaining < 1) return false;
        if (player.Data.ClientId == AmongUsClient.Instance.HostId) return true;

        if (EACR.RpcUpdateSystemCheck(player, systemType, reader))
        {
            Logger.Info("EACR patched Sabotage RPC", "MessageReaderUpdateSystemPatch");
            return false;
        }
        else return true;
    }
}

[HarmonyPatch]
internal static class SabotageTimers
{
    private static readonly HashSet<SystemTypes> Active = new();

    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start)), HarmonyPrefix]
    private static void ResetTimers() => Active.Clear();

    private static bool Started(SystemTypes system, bool active)
    {
        if (!active)
        {
            if (Active.Count != 0) Active.Remove(system);
            return false;
        }
        return !Active.Contains(system) && Options.CustomizeSabotages.GetBool() &&
            AmongUsClient.Instance.AmHost && ShipStatus.Instance && Active.Add(system);
    }

    [HarmonyPatch(typeof(ReactorSystemType), nameof(ReactorSystemType.Deteriorate)), HarmonyPrefix]
    private static void Reactor(ReactorSystemType __instance, out bool __state)
    {
        __state = __instance.IsActive;
        if (!Started(SystemTypes.Reactor, __state)) return;
        var option = ShipStatus.Instance.Type switch
        {
            ShipStatus.MapType.Ship => Options.SkeldReactorDuration,
            ShipStatus.MapType.Hq => Options.MiraReactorDuration,
            ShipStatus.MapType.Pb => Options.PolusReactorDuration,
            ShipStatus.MapType.Fungle => Options.FungleReactorDuration,
            _ => null
        };
        if (option != null) __instance.Countdown = option.GetFloat();
    }

    [HarmonyPatch(typeof(HeliSabotageSystem), nameof(HeliSabotageSystem.Deteriorate)), HarmonyPrefix]
    private static void Heli(HeliSabotageSystem __instance, out bool __state)
    {
        __state = __instance.IsActive;
        if (Started(SystemTypes.HeliSabotage, __state) && Utils.GetActiveMapId() == 4)
            __instance.Countdown = Options.AirshipReactorDuration.GetFloat();
    }

    [HarmonyPatch(typeof(LifeSuppSystemType), nameof(LifeSuppSystemType.Deteriorate)), HarmonyPrefix]
    private static void Oxygen(LifeSuppSystemType __instance, out bool __state)
    {
        __state = __instance.IsActive;
        if (!Started(SystemTypes.LifeSupp, __state)) return;
        var map = ShipStatus.Instance.Type;
        if (map == ShipStatus.MapType.Ship) __instance.Countdown = Options.SkeldO2Duration.GetFloat();
        else if (map == ShipStatus.MapType.Hq) __instance.Countdown = Options.MiraO2Duration.GetFloat();
    }

    [HarmonyPatch(typeof(MushroomMixupSabotageSystem), nameof(MushroomMixupSabotageSystem.Deteriorate)), HarmonyPrefix]
    private static void Mixup(MushroomMixupSabotageSystem __instance)
    {
        if (Started(SystemTypes.MushroomMixupSabotage, __instance.IsActive) && Utils.GetActiveMapId() == 5)
            __instance.currentSecondsUntilHeal = Options.FungleMushroomMixupDuration.GetFloat();
    }

    private static void EndSabotage()
    {
        if (AmongUsClient.Instance.AmHost && !Utils.HandlingGameEnd && !Options.NoGameEnd.GetBool())
            Utils.ContinueEndGame(GameOverReason.ImpostorsBySabotage);
    }

    [HarmonyPatch(typeof(ReactorSystemType), nameof(ReactorSystemType.Deteriorate)), HarmonyPostfix]
    private static void EndReactor(ReactorSystemType __instance, bool __state)
    {
        if (__state && __instance.Countdown <= 0 && __instance.IsActive) EndSabotage();
    }

    [HarmonyPatch(typeof(HeliSabotageSystem), nameof(HeliSabotageSystem.Deteriorate)), HarmonyPostfix]
    private static void EndHeli(HeliSabotageSystem __instance, bool __state)
    {
        if (__state && __instance.Countdown <= 0 && __instance.IsActive) EndSabotage();
    }

    [HarmonyPatch(typeof(LifeSuppSystemType), nameof(LifeSuppSystemType.Deteriorate)), HarmonyPostfix]
    private static void EndOxygen(LifeSuppSystemType __instance, bool __state)
    {
        if (__state && __instance.Countdown <= 0 && __instance.IsActive) EndSabotage();
    }
}
