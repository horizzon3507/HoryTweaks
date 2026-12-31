using AmongUs.GameOptions;

namespace HoryTweaks;

[HarmonyPatch(typeof(HudManager), nameof(HudManager.CoShowIntro))]
internal static class CoShowIntroPatch
{
    public static void Postfix()
    {
        if (!AmongUsClient.Instance.AmHost) return;
        Logger.Info(" Intro initiated", "CoShowIntro");
        bool normal = !Utils.isHideNSeek;
        int mode = normal ? Options.Gamemode.GetValue() : -1;
        bool shieldTeam = mode == 1 && !Options.SNSSuicideMode.GetBool();
        string first = NormalGameEndChecker.firstDeath;
        NormalGameEndChecker.firstDeath = "";
        bool shieldFirst = normal && mode != 1 && !string.IsNullOrEmpty(first) && Options.ShieldFirstDeath.GetBool();
        TeamShield.Pending = false;
        if (shieldTeam) OptionManager.SetShield(254f, false);

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || !player.Data || player.Data.Disconnected) continue;
            var data = player.Data;
            var cosmetics = player.cosmetics;
            if (cosmetics && cosmetics.nameText && cosmetics.nameText.text != data.PlayerName)
                cosmetics.nameText.text = data.PlayerName;
            player.protectedByGuardianId = -1;
            PlayerControlCompleteTaskPatch.playerTasksCompleted[player.PlayerId] = 0;

            if (data.IsDead || !cosmetics) continue;
            if (shieldFirst && first == data.PlayerName)
            {
                shieldFirst = false;
                int duration = Options.ShieldFirstDeathDuration.GetInt();
                OptionManager.SetShield(duration, true);
                Logger.Info($" {data.PlayerName} has been granted a shield for {duration}s", "RoleInfo");
            }
            else if (!shieldTeam || data.RoleType == RoleTypes.Shapeshifter) continue;
            player.RpcProtectPlayer(player, cosmetics.ColorId);
            data.MarkDirty();
        }

        if (!normal) return;
        if (Options.DisableAnnoyingMeetingCalls.GetBool())
        {
            Utils.CanCallMeetings = false;
            new LateTask(() => Utils.CanCallMeetings = true, 34f, "MeetingEnabled");
        }

        bool extra = shieldTeam && Options.SNSChatInGameExtend2.GetBool();
        if (mode == 1 && Options.SNSChatInGameExtend.GetBool()) SendChatPatch.DescribeMode("/sns", extra: extra);
        else if (extra)
            new LateTask(() =>
            {
                if (Utils.InGame && AmongUsClient.Instance.AmHost && HudManager.InstanceExists && HudManager.Instance.Chat)
                    SendChatPatch.DescribeMode("/sns2", HudManager.Instance.Chat);
            }, 6.6f, "SNSChatInGameExtend2");

        var plan = EvilSelection.LightningKill && EvilTweaks.Applies
            ? IntroCooldown.Instant(Options.DisablePeacePeriod.GetBool())
            : IntroCooldown.Choose(mode, Options.PNSChatInGame.GetBool(),
                Main.NormalOptions.KillCooldown, Options.DisablePeacePeriod.GetBool());
        if (plan.HasValue) OptionManager.SetCooldown(plan.Value);
        if (mode == 3 && Options.PNSChatInGameExtend.GetBool()) SendChatPatch.DescribeMode("/pns");
    }
}

[HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.BeginCrewmate))]
class BeginCrewmatePatch
{
    public static void Postfix(IntroCutscene __instance)
    {
        if (AmongUsClient.Instance.AmHost && Main.GM.Value) __instance.TeamTitle.text = "Game Master";
    }
}
