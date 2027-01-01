using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils;
using UnityEngine;

namespace HoryTweaks;

// The extra button belongs to the living crew host, never to the role itself.
[HarmonyPatch]
internal static class EvilKill
{
    private static KillButton extra;
    private static bool viperBody;

    // Only a Viper, or a host the crew was told is one, leaves Viper bodies on other screens.
    internal static bool ViperReady => EvilRoles.Disguised;

    private static PlayerControl Host
    {
        get
        {
            if (EvilSelection.Kill == KillKind.Off || !Utils.InGame || !OnGameStartPatch.PastStartScreen ||
                Utils.HandlingGameEnd || !EvilTweaks.Powers || !GameManager.Instance) return null;
            var player = PlayerControl.LocalPlayer;
            return player && HostFeatures.Crew(player.Data) ? player : null;
        }
    }

    // Do not lend CanUseKillButton: other role and HUD logic reads that flag too.
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update)), HarmonyPostfix]
    internal static void Sync()
    {
        if (!extra && EvilSelection.Kill == KillKind.Off) return;
        var host = Host;
        if (!host || Utils.IsMeeting || ExileController.Instance || !HudManager.InstanceExists)
        {
            var player = PlayerControl.LocalPlayer;
            var current = player && player.Data ? player.Data.Role : null;
            if (extra && current && !current.IsImpostor && !current.CanUseKillButton)
            {
                extra.SetTarget(null);
                extra.Hide();
            }
            extra = null;
            return;
        }
        var hud = HudManager.Instance;
        extra = hud.KillButton;
        if (!extra) return;
        if (!extra.isActiveAndEnabled && host.CanMove) extra.Show();
        // SetKillTimer ignores crew roles, so a timer left by an earlier role is cleared directly.
        host.killTimer = 0f;
        if (extra.isCoolingDown) extra.SetCoolDown(0f, 1f);
        extra.SetTarget(Closest(host));
    }

    // The game clears the target of crew roles on every physics step, and a click in that gap was lost.
    [HarmonyPatch(typeof(KillButton), nameof(KillButton.SetTarget)), HarmonyPrefix]
    private static void Aim(KillButton __instance, [HarmonyArgument(0)] ref PlayerControl target)
    {
        if (__instance == extra && !target && Host is { } host) target = Closest(host);
    }

    // Anyone alive and in reach, impostors included.
    private static PlayerControl Closest(PlayerControl host)
    {
        if (!host.CanMove || host.isKilling || host.inVent || Utils.IsMeeting || ExileController.Instance) return null;
        var from = host.GetTruePosition();
        float best = GameManager.Instance.LogicOptions.GetKillDistance();
        PlayerControl found = null;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || player == host || player.inVent || player.walkingToVent || player.onLadder || player.inMovingPlat || !player.Data ||
                !player.Data.Role || player.Data.IsDead || player.Data.Disconnected) continue;
            var way = player.GetTruePosition() - from;
            float distance = way.magnitude;
            if (distance > best || PhysicsHelpers.AnyNonTriggersBetween(from, way.normalized, distance, Constants.ShipAndObjectsMask)) continue;
            (found, best) = (player, distance);
        }
        return found;
    }

    [HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick)), HarmonyPrefix]
    private static bool Click(KillButton __instance)
    {
        var host = Host;
        if (!host) return true;
        var target = Closest(host);
        if (__instance == extra && __instance.isActiveAndEnabled && target)
            Kill(host, target);
        return false;
    }

    // The game only reads the kill key for impostors.
    [HarmonyPatch(typeof(KeyboardJoystick), nameof(KeyboardJoystick.HandleHud)), HarmonyPostfix]
    private static void KillKey()
    {
        if (!Input.GetKeyDown(KeyCode.Q)) return;
        var host = Host;
        var hud = HudManager.Instance;
        if (host && !host.Data.Role.IsImpostor && hud && !hud.Chat.IsOpenOrOpening) hud.KillButton.DoClick();
    }

    private static void Kill(PlayerControl host, PlayerControl target)
    {
        if (target.protectedByGuardianId >= 0)
        {
            Break(host, target);
            return;
        }
        var kind = EvilSelection.Kill;
        viperBody = kind == KillKind.Viper && ViperReady;
        bool dissolve = viperBody;
        try { host.RpcMurderPlayer(target, true); }
        finally { viperBody = false; }
        if (dissolve) Dissolve(host, target);
        // Bodies are local objects. Never move either player off-map or hide a body that a peer can report.
        if (kind == KillKind.Cleaner && AmongUsClient.Instance.NetworkMode != NetworkModes.OnlineGame &&
            AmongUsClient.Instance.allClients.Count <= 1) host.StartCoroutine(Clean(host, target));
    }

    // A shield stops the kill and is spent by it, on every screen, as with an impostor's kill.
    private static void Break(PlayerControl host, PlayerControl target)
    {
        var client = AmongUsClient.Instance;
        host.MurderPlayer(target, MurderResultFlags.FailedProtected);
        var writer = client.StartRpcImmediately(host.NetId, (byte)RpcCalls.MurderPlayer, Hazel.SendOption.Reliable, -1);
        writer.WritePacked(target.NetId);
        writer.Write((int)MurderResultFlags.FailedProtected);
        client.FinishRpcImmediately(writer);
    }

    [HarmonyPatch(typeof(NormalGameManager), nameof(NormalGameManager.GetDeadBody)), HarmonyPrefix]
    private static bool ViperBody(NormalGameManager __instance, ref DeadBody __result)
    {
        if (!viperBody) return true;
        __result = __instance.deadBodyPrefab[1];
        return false;
    }

    // A disguised host is no Viper on its own screen, so start the acid there by hand.
    private static void Dissolve(PlayerControl host, PlayerControl target)
    {
        foreach (var body in Object.FindObjectsOfType<DeadBody>())
            if (body.ParentId == target.PlayerId && body.TryCast<ViperDeadBody>() is { } acid)
                acid.SetupViperInfo(GameManager.Instance.LogicOptions.GetRoleFloat(FloatOptionNames.ViperDissolveTime), host, target);
    }

    private static System.Collections.IEnumerator Clean(PlayerControl host, PlayerControl target)
    {
        float until = Time.time + 10f;
        while (Time.time < until && Utils.InGame && !Utils.IsMeeting && host && target && target.Data)
        {
            // The kill animation still uses the body and enables it when it ends. Removing it earlier leaves the host stuck.
            if (!host.isKilling)
                foreach (var body in Object.FindObjectsOfType<DeadBody>())
                    if (body && body.enabled && body.ParentId == target.PlayerId && target.Data.IsDead)
                    {
                        Object.Destroy(body.gameObject);
                        yield break;
                    }
            yield return null;
        }
    }
}
