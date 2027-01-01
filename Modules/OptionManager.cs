using AmongUs.GameOptions;

namespace HoryTweaks;

[HarmonyPatch]
internal static class OptionManager
{
    private static float? originalCooldown;
    private static (float Duration, bool Visible)? originalShield;

    internal static void SetCooldown(IntroCooldown plan)
    {
        originalCooldown ??= Main.NormalOptions.KillCooldown;
        Main.NormalOptions.KillCooldown = plan.Initial;
        SyncGameOptions();
        new LateTask(() =>
        {
            if (!Utils.InGame || !AmongUsClient.Instance.AmHost || !originalCooldown.HasValue) return;
            Main.NormalOptions.KillCooldown = 0.001f;
            SyncGameOptions();
        }, plan.Delay, "NoKcdEnabled");
    }

    // Lightning Kill switched during a match. The match end restores whatever was first replaced.
    internal static void SetInstantKills(bool on)
    {
        if (on)
        {
            originalCooldown ??= Main.NormalOptions.KillCooldown;
            Main.NormalOptions.KillCooldown = 0.001f;
        }
        else if (originalCooldown is { } cooldown)
        {
            Main.NormalOptions.KillCooldown = cooldown;
            originalCooldown = null;
        }
        else return;
        SyncGameOptions();
    }

    internal static void SetShield(float duration, bool temporary)
    {
        if (!Main.NormalOptions.roleOptions.TryGetRoleOptions<GuardianAngelRoleOptionsV12>(
            RoleTypes.GuardianAngel, out var shield)) return;
        originalShield ??= (shield.ProtectionDurationSeconds, shield.ImpostorsCanSeeProtect);
        shield.ProtectionDurationSeconds = duration;
        if (temporary)
        {
            shield.ImpostorsCanSeeProtect = true;
            new LateTask(() =>
            {
                if (!Utils.InGame || !AmongUsClient.Instance.AmHost) return;
                RestoreShield();
                SyncGameOptions();
            }, duration, "RevertGAProtTime");
        }
        SyncGameOptions();
    }

    private static void RestoreShield()
    {
        if (originalShield is not { } saved) return;
        if (Main.NormalOptions.roleOptions.TryGetRoleOptions<GuardianAngelRoleOptionsV12>(
            RoleTypes.GuardianAngel, out var shield))
        {
            shield.ProtectionDurationSeconds = saved.Duration;
            shield.ImpostorsCanSeeProtect = saved.Visible;
        }
        originalShield = null;
    }

    internal static void SyncGameOptions()
    {
        if (!GameManager.Instance) return;
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        foreach (var component in GameManager.Instance.LogicComponents)
            component?.TryCast<LogicOptions>()?.SetGameOptions(options);
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected)), HarmonyPrefix]
    private static void Disconnect()
    {
        NormalGameEndChecker.firstDeath = "";
        NormalGameEndChecker.LastWinReason = "";
        CreateOptionsPickerPatch.ResetMap();
        RestoreOptions();
        if (AmongUsClient.Instance && AmongUsClient.Instance.AmHost) FixedUpdateInGamePatch.ApplyMode(0, false);
        FixedUpdateInGamePatch.Mode = default;
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd)), HarmonyPrefix]
    internal static void RestoreOptions()
    {
        ChatDelivery.LeaveRoom();
        Utils.CanCallMeetings = true;
        EvilRoles.ShowConfirm();
        if (!originalCooldown.HasValue && !originalShield.HasValue) return;
        if (Main.NormalOptions != null)
        {
            if (originalCooldown is { } cooldown) Main.NormalOptions.KillCooldown = cooldown;
            RestoreShield();
        }
        originalCooldown = null;
        originalShield = null;
    }
}
