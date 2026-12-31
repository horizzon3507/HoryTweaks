using AmongUs.GameOptions;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.FixedUpdate))]
public static class FixedUpdate
{
    internal static readonly Dictionary<int, float> BadMovementTimer = new();
    internal static readonly AfkTracker Afk = new();
    private static readonly List<PlayerControl> Phantoms = new(3);
    internal static bool RolesChanged = true;

    internal static void ResetMovement()
    {
        BadMovementTimer.Clear();
        Phantoms.Clear();
        RolesChanged = true;
    }
    private static float nextLobbyTick;

    public static void Postfix()
    {
        var client = AmongUsClient.Instance;
        if (!client) return;
        float now = Time.unscaledTime;
        if (now >= nextLobbyTick)
        {
            nextLobbyTick = now + 0.2f;
            FixedUpdateInGamePatch.Tick();
        }

        if (client.GameState != InnerNetClient.GameStates.Started || MeetingHud.Instance || ExileController.Instance) return;
        float delta = Time.fixedDeltaTime;
        Main.GameTimer += delta;
        Main.AfkTimer += delta;
        if (!client.AmHost)
        {
            RolesChanged = true;
            return;
        }
        DisableDevice.FixedUpdate();

        bool second = Main.AfkTimer >= 1f;
        if (second)
        {
            Main.AfkTimer = 0;
            if (OnGameStartPatch.PastStartScreen && Options.EnableAfkDetection.GetBool()) CheckAfk(Options.AfkTimer.GetInt());
            else Afk.Clear();
        }

        int mode = Options.Gamemode.GetValue();
        if (mode == 1)
        {
            if (TeamShield.Due(second) && !Options.SNSSuicideMode.GetBool() && !Utils.isHideNSeek)
                TeamShield.Refresh();
            return;
        }
        if (mode != 3 || !OnGameStartPatch.PastStartScreen || Utils.isHideNSeek) return;
        if (second || RolesChanged)
        {
            RolesChanged = false;
            Phantoms.Clear();
            foreach (var candidate in PlayerControl.AllPlayerControls)
            {
                if (!candidate) continue;
                var info = candidate.Data;
                if (info && info.RoleType == RoleTypes.Phantom) Phantoms.Add(candidate);
            }
        }
        if (Phantoms.Count == 0) return;
        int limit = Options.BadMoveTimeToSuicide.GetInt();
        foreach (var player in Phantoms)
        {
            if (!player) continue;
            var data = player.Data;
            if (!data || data.Disconnected || data.IsDead || data.ClientId < 0 ||
                data.RoleType != RoleTypes.Phantom || player.PhantomFadeActive) continue;
            var physics = player.MyPhysics;
            if (!physics || physics.GetVelocity() == Vector2.zero) continue;
            int id = data.ClientId;
            float elapsed = BadMovementTimer.GetValueOrDefault(id) + delta;
            BadMovementTimer[id] = elapsed;
            if (elapsed <= limit) continue;
            player.RpcSetRole(RoleTypes.ImpostorGhost);
            string message = $" {data.PlayerName} wrongfully moved for {limit}s and suicided";
            Logger.Info(message, "SNSKillManager");
            Logger.SendInGame(message);
        }
    }

    private static void CheckAfk(int interval)
    {
        bool spawnOnly = Options.OnlyDetectSpawn.GetBool();
        byte map = spawnOnly ? Utils.GetActiveMapId() : (byte)0;
        int penalty = Options.AfkPenalty.GetValue();
        Afk.Configure(interval, spawnOnly, penalty);
        var players = PlayerControl.AllPlayerControls;
        for (int i = players.Count - 1; i >= 0; i--)
        {
            var player = players[i];
            if (!player || player.AmOwner) continue;
            var data = player.Data;
            if (!data || data.Disconnected || data.IsDead || data.ClientId < 0) continue;
            int id = data.ClientId;
            var pos = player.GetTruePosition();
            if (!Afk.Check(id, pos.x, pos.y, Main.GameTimer, map)) continue;

            string key = penalty switch { 0 => "afkKick", 1 => "afkBan", _ => "afkNotify" };
            string message = Translator.Get(key, data.PlayerName, interval);
            if (penalty is 0 or 1) AmongUsClient.Instance.KickPlayer(id, penalty == 1);
            Logger.Info(message, "AfkManagement");
            Logger.SendInGame(message);
        }
    }
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SetRole))]
internal static class MovementRolePatch
{
    private static void Postfix() => FixedUpdate.RolesChanged = true;
}

internal static class FixedUpdateInGamePatch
{
    internal static LobbyMode Mode;

    internal static void ApplyMode(int mode, bool? zeroVote = null)
    {
        if (!Mode.Active && mode is not (1 or 3) && zeroVote != true) return;
        var options = Main.NormalOptions;
        if (options == null) return;
        float cooldown = options.KillCooldown;
        float desired = Mode.Cooldown(mode, zeroVote, cooldown);
        if (cooldown != desired) options.KillCooldown = desired;
        if (!Mode.Seek && mode is not (1 or 3)) return;
        var roles = options.roleOptions;
        (int, int) Read(RoleTypes role) => (roles.GetNumPerGame(role), roles.GetChancePerGame(role));
        var shift = Read(RoleTypes.Shapeshifter);
        var phantom = Read(RoleTypes.Phantom);
        var viper = Read(RoleTypes.Viper);
        var target = Mode.Rates(mode, shift, phantom, viper);
        if (shift != target.Shift) roles.SetRoleRate(RoleTypes.Shapeshifter, target.Shift.Item1, target.Shift.Item2);
        if (phantom != target.Phantom) roles.SetRoleRate(RoleTypes.Phantom, target.Phantom.Item1, target.Phantom.Item2);
        if (viper != target.Viper) roles.SetRoleRate(RoleTypes.Viper, target.Viper.Item1, target.Viper.Item2);
    }

    internal static void Tick()
    {
        if (!PlayerControl.LocalPlayer) return;
        MeetingHudStartPatch.CheckVisibility();
        bool lobby = Utils.IsLobby;
        if (lobby)
        {
            bool details = !Main.DisableLobbyInfo.Value;
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                if (!player) continue;
                var data = player.Data;
                if (!data || data.Disconnected) continue;
                var cosmetics = player.cosmetics;
                var text = cosmetics ? cosmetics.nameText : null;
                if (!text) continue;
                var platform = details ? LobbyLabel.Resolve(data.ClientId, player,
                    static p => AmongUsClient.Instance.GetClientFromCharacter(p)?.PlatformData?.Platform) : null;
                int access = Utils.Access.Lookup(data.FriendCode, label: true);
                //if (!LastColors.TryGetValue(__instance.PlayerId, out var lastColor) || lastColor != color || !__instance.cosmetics.nameText.text.Contains($"<color={color}>"))
                string label = new LobbyLabel(data.PlayerName, access, platform.HasValue ? data.PlayerLevel : 0, platform).Render(player.PlayerId);
                if (text.text != label) text.text = label;
            }
        }

        if (!AmongUsClient.Instance.AmHost)
        {
            Mode = default;
            if (Utils.Poll != null || Utils.AutomaticPolls != null) Utils.CancelPoll();
            return;
        }
        if (lobby && !GameStartManagerUpdatePatch.CountingDown)
        {
            if (Utils.Poll != null) Utils.TickPoll(Time.unscaledTimeAsDouble);
            else if (Utils.AutomaticPolls is { } schedule)
            {
                switch (schedule.TakeDue(Time.unscaledTimeAsDouble, ChatDelivery.Busy))
                {
                    case PollKind.Map: Utils.MapVote(true); break;
                    case PollKind.Mode: Utils.ModeVote(true); break;
                }
                if (!schedule.Pending) Utils.AutomaticPolls = null;
            }
        }
        else if (Utils.Poll != null) Utils.CancelPoll(keepSchedule: lobby);

        int gamemode = Options.Gamemode.GetValue();

        // SnS
        // Speedrun
        // PnS
        // 1 = Shift and Seek
        // 2 = Speedrun
        // 3 = Poof and Seek
        if (lobby)
        {
            ApplyMode(gamemode);
            return;
        }

        if (gamemode == 0 || Utils.HandlingGameEnd || !Utils.InGame || Utils.IsMeeting || ExileController.Instance ||
            Main.GameTimer <= 6 || Utils.isHideNSeek || Options.NoGameEnd.GetBool()) return;
        int limit = gamemode switch
        {
            1 => Options.CrewAutoWinsGameAfter.GetInt(),
            2 => Options.GameAutoEndsAfter.GetInt(),
            3 => Options.PNSCrewAutoWinsGameAfter.GetInt(),
            _ => 0
        };
        if (limit <= 0 || Main.GameTimer <= limit) return;
        Main.GameTimer = 0f;
        if (gamemode == 2)
        {
            NormalGameEndChecker.LastWinReason = $"No one wins. ({limit}s Timer)";
            Utils.CustomWinnerEndGame(PlayerControl.LocalPlayer, 0);
        }
        else
        {
            NormalGameEndChecker.LastWinReason = $"Crewmates Win! (Survived {limit}s)";
            Utils.ContinueEndGame(GameOverReason.CrewmatesByVote);
        }
        Logger.Info(NormalGameEndChecker.LastWinReason, "GameTimer");
    }
}
