using UnityEngine;

namespace HoryTweaks;

// Host-only features from the Tweaks panels. Mario lets the host use vents with any role.
[HarmonyPatch]
internal static class HostFeatures
{
    // The choice is made when a room is created, so the current one keeps what it had.
    internal static void RoomChoiceChanged()
    {
        var client = AmongUsClient.Instance;
        if (client && client.AmConnected && HudManager.InstanceExists) Logger.SendInGame(Translator.Get("evilRoomNext"));
    }

    internal static void ToggleMario()
    {
        Announce(EvilSelection.Mario, "marioMode");
        var player = PlayerControl.LocalPlayer;
        if (!Utils.IsShip || !HudManager.InstanceExists || !player) return;
        var button = HudManager.Instance.ImpostorVentButton;
        if (NeedsButton(player.Data)) button.Show();
        else if (player.Data && player.Data.Role && !player.Data.Role.CanVent) button.Hide();
    }

    internal static void Announce(bool enabled, string key)
    {
        // A toast, not a popup: popups opened over the Tweaks panel stack and can leave movement locked.
        if (enabled && Notice(key) is { } message) Logger.SendInGame(message);
    }

    private static string Notice(string key)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmConnected && !Utils.IsFreePlay || !HudManager.InstanceExists) return null;
        if (!client.AmHost) return Translator.Get("hostFeatureGuest", Translator.Get(key));
        if (!HostModRegistration.Allows(client)) return Translator.Get("hostFeatureRecreate", Translator.Get(key));
        return Translator.Get(key + "On");
    }

    [HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start)), HarmonyPostfix]
    private static void EnteredLobby()
    {
        var client = AmongUsClient.Instance;
        if (client && client.AmHost && client.NetworkMode == NetworkModes.OnlineGame && HostModRegistration.Allows(client))
            Logger.SendInGame(Translator.Get("hostFeatureListing"));
    }

    private static bool Mario(NetworkedPlayerInfo data)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost || !data || data.IsDead) return false;
        var player = data.Object;
        // Leaving stays possible when Mario is turned off inside a vent.
        return player && player.AmOwner && (player.inVent || EvilSelection.Mario && HostModRegistration.Allows(client));
    }

    private static bool NeedsButton(NetworkedPlayerInfo data) =>
        Mario(data) && data.Role && !data.Role.CanVent;

    // Vent.CanUse reads the role flag. Lend it for this check only, so other role logic stays vanilla.
    [HarmonyPatch(typeof(Vent), nameof(Vent.CanUse)), HarmonyPrefix]
    private static void LendVent([HarmonyArgument(0)] NetworkedPlayerInfo pc, out RoleBehaviour __state)
    {
        __state = NeedsButton(pc) ? pc.Role : null;
        if (__state) __state.CanVent = true;
    }

    [HarmonyPatch(typeof(Vent), nameof(Vent.CanUse)), HarmonyPostfix]
    private static void ReturnVent(RoleBehaviour __state)
    {
        if (__state) __state.CanVent = false;
    }

    // Crew roles also filter which objects can be targeted.
    [HarmonyPatch(typeof(CrewmateRole), nameof(CrewmateRole.CanUse)), HarmonyPostfix]
    private static void CrewmateTarget(CrewmateRole __instance, [HarmonyArgument(0)] IUsable usable, ref bool __result) =>
        AllowTarget(__instance, usable, ref __result);

    [HarmonyPatch(typeof(ScientistRole), nameof(ScientistRole.CanUse)), HarmonyPostfix]
    private static void ScientistTarget(ScientistRole __instance, [HarmonyArgument(0)] IUsable usable, ref bool __result) =>
        AllowTarget(__instance, usable, ref __result);

    private static void AllowTarget(RoleBehaviour role, IUsable usable, ref bool result)
    {
        if (!result && usable != null && usable.TryCast<Vent>() && role.Player && Mario(role.Player.Data)) result = true;
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.SetHudActive), [typeof(PlayerControl), typeof(RoleBehaviour), typeof(bool)]), HarmonyPostfix]
    private static void VentButtonVisibility(HudManager __instance, [HarmonyArgument(0)] PlayerControl localPlayer, [HarmonyArgument(2)] bool isActive)
    {
        if (isActive && Utils.IsShip && localPlayer && NeedsButton(localPlayer.Data)) __instance.ImpostorVentButton.Show();
    }

    // The game only reads the vent key for impostors.
    [HarmonyPatch(typeof(KeyboardJoystick), nameof(KeyboardJoystick.HandleHud)), HarmonyPostfix]
    private static void VentKey()
    {
        if (!Input.GetKeyDown(KeyCode.V)) return;
        var player = PlayerControl.LocalPlayer;
        var hud = HudManager.Instance;
        if (player && hud && !hud.Chat.IsOpenOrOpening && NeedsButton(player.Data)) hud.ImpostorVentButton.DoClick();
    }
}
