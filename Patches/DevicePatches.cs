using System;
using Hazel;
using UnityEngine;

namespace HoryTweaks;

// https://github.com/ykundesu/SuperNewRoles/blob/master/SuperNewRoles/Mode/SuperHostRoles/BlockTool.cs
[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
internal static class DisableDevice
{
    private static readonly HashSet<int> Blocked = new();
    private static readonly List<MapArea> Areas = new(4);
    private static int frame;
    private static byte map;
    private static bool initialized;

    public static void Postfix()
    {
        Blocked.Clear();
        Areas.Clear();
        frame = 0;
        initialized = AmongUsClient.Instance.AmHost;
        if (!initialized || !Options.DisableDevices.GetBool()) return;
        map = Utils.GetActiveMapId();
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<MapConsole> admins = null;
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<SystemConsole> consoles = null;

        void Add(OptionItem option, MapArea area, string name, bool admin = false)
        {
            if (!option.GetBool()) return;
            Areas.Add(area);
            if (admin)
            {
                foreach (var panel in admins ??= Object.FindObjectsOfType<MapConsole>(true))
                    if (panel && (name == null || panel.name == name))
                        Disable(map is 0 or 1 or 3 ? (Collider2D)panel.GetComponent<CircleCollider2D>() : panel.GetComponent<BoxCollider2D>());
            }
            else
            {
                foreach (var panel in consoles ??= Object.FindObjectsOfType<SystemConsole>(true))
                    if (panel && panel.name == name)
                        Disable(map switch
                        {
                            0 or 3 => panel.GetComponent<PolygonCollider2D>(),
                            4 when name == "panel_vitals" => panel.GetComponent<CircleCollider2D>(),
                            _ => panel.GetComponent<BoxCollider2D>()
                        });
            }
        }

        switch (map)
        {
            case 0 or 3:
                float sign = map == 0 ? 1 : -1;
                Add(Options.DisableSkeldAdmin, new(sign * 3.48f, -8.62f, 1.5f), null, true);
                Add(Options.DisableSkeldCamera, new(sign * -13.06f, -2.45f, 1.5f), "SurvConsole");
                break;
            case 1:
                Add(Options.DisableMiraHQAdmin, new(21.02f, 19.09f, 2.2f), null, true);
                Add(Options.DisableMiraHQDoorLog, new(16.22f, 5.82f, 2.2f), "SurvLogConsole");
                break;
            case 2:
                Add(Options.DisablePolusAdmin, new(22.80f, -21.52f, 1.4f), null, true);
                if (Options.DisablePolusAdmin.GetBool()) Areas.Add(new(24.66f, -21.52f, 1.4f));
                Add(Options.DisablePolusCamera, new(2.96f, -12.74f, 1.4f), "Surv_Panel");
                Add(Options.DisablePolusVital, new(26.70f, -15.94f, 1.4f), "panel_vitals");
                break;
            case 4:
                Add(Options.DisableAirshipCockpitAdmin, new(-22.32f, 0.91f, 1.6f), "panel_cockpit_map", true);
                Add(Options.DisableAirshipRecordsAdmin, new(19.89f, 12.60f, 1.6f), "records_admin_map", true);
                Add(Options.DisableAirshipCamera, new(8.10f, -9.63f, 1.6f), "task_cams");
                Add(Options.DisableAirshipVital, new(25.24f, -7.94f, 1.6f), "panel_vitals");
                break;
            case 5:
                Add(Options.DisableFungleVital, new(-2.50f, -9.80f, 1.7f), "VitalsConsole");
                break;
        }
    }

    private static void Disable(Collider2D collider)
    {
        if (collider) collider.enabled = false;
    }

    private static bool NearDevice(PlayerControl player)
    {
        var pos = player.GetTruePosition();
        foreach (var area in Areas)
            if (area.Contains(pos.x, pos.y)) return true;
        return false;
    }

    internal static void Forget(int clientId) => Blocked.Remove(clientId);

    internal static void FixedUpdate()
    {
        if (!initialized && ShipStatus.Instance && OnGameStartPatch.PastStartScreen) Postfix();
        if (Areas.Count == 0 || !OnGameStartPatch.PastStartScreen || ++frame < 6) return;
        frame = 0;
        var ship = ShipStatus.Instance;
        if (!ship) return;
        if (ship.Systems.TryGetValue(SystemTypes.Comms, out var system) &&
            (map is 1 or 5 ? system.TryCast<HqHudSystemType>()?.IsActive : system.TryCast<HudOverrideSystemType>()?.IsActive) == true)
        {
            Blocked.Clear();
            return;
        }

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || player.AmOwner || player.PlayerId >= 254) continue;
            var data = player.Data;
            if (!data || data.Disconnected || data.ClientId < 0) continue;
            try
            {
                int id = data.ClientId;
                bool block = !data.IsDead && !player.inVent && NearDevice(player);
                if (Blocked.Contains(id) == block) continue;
                Send(player, id, block ? (byte)128 : (byte)16);
                if (block) Blocked.Add(id);
                else
                {
                    if (map is 1 or 5) Send(player, id, 17);
                    Blocked.Remove(id);
                }
            }
            catch (Exception ex) { Logger.Exception(ex, "DisableDevice"); }
        }
    }

    private static void Send(PlayerControl target, int clientId, byte amount)
    {
        var client = AmongUsClient.Instance;
        var writer = client.StartRpcImmediately(ShipStatus.Instance.NetId,
            (byte)RpcCalls.UpdateSystem, SendOption.Reliable, clientId);
        writer.Write((byte)SystemTypes.Comms);
        writer.WritePacked(target.NetId);
        writer.Write(amount);
        client.FinishRpcImmediately(writer);
    }
}
