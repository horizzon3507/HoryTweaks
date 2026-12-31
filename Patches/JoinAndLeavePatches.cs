using AmongUs.Data;
using AmongUs.GameOptions;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch]
internal static class OnGameJoinedPatch
{
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined)), HarmonyPostfix]
    private static void Joined()
    {
        Logger.Info(" -------- GAME JOINED --------", "OnGameJoined");

        LobbyLabel.Clear();
        EACR.Reset();
        PlayerNamePatches.Aliases.Clear();
        MeetingHudStartPatch.ClearLabels();
        SeekerSelection.Manual.Clear();
        PlayerControlSetRolePatch.End();
        bool host = AmongUsClient.Instance.AmHost;
        if (!host) CreateOptionsPickerPatch.ResetMap();
        DiscordRPC.ClearRoom();
        ChatDelivery.LeaveRoom(TaskScope.Rehost);
        bool rehosting = DisconnectManager.Rehosting;
        DisconnectManager.Rehosting = false;
        Utils.CancelPoll();
        OnPlayerJoinedPatch.JoinNum = 0;
        Main.SayStartTimes.Clear();
        Main.SayDeniedWordTimes.Clear();
        SetLevelPatch.HandledLevelKicks.Clear();
        if (!host)
        {
            GameStartManagerUpdatePatch.Reset();
            return;
        }
        StartHostTimers();

        if (Options.AutoSendGameInfo.GetBool() && !string.IsNullOrEmpty(NormalGameEndChecker.LastWinReason))
            ChatDelivery.Start(text => Utils.IsLobby && AmongUsClient.Instance.AmHost && PlayerControl.LocalPlayer &&
                PlayerControl.LocalPlayer.RpcSendChat(text), 3f, NormalGameEndChecker.LastWinReason);

        if (rehosting && Options.Public.GetBool()) AmongUsClient.Instance.ChangeGamePublic(true);
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnBecomeHost)), HarmonyPostfix]
    private static void InheritLobby()
    {
        if (Utils.IsLobby && AmongUsClient.Instance.AmHost) StartHostTimers();
    }

    private static void StartHostTimers()
    {
        GameStartManagerUpdatePatch.Reset(Main.AutoStart.Value);
        Utils.AutomaticPolls = new PollSchedule(Time.unscaledTimeAsDouble,
            Options.AutomaticMapPoll.GetBool() ? Options.TimeBeforeMapPoll.GetInt() : null,
            Options.AutomaticModePoll.GetBool() ? Options.TimeBeforeModePoll.GetInt() : null);
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
class OnPlayerJoinedPatch
{
    public static int JoinNum;
    static void Postfix([HarmonyArgument(0)] ClientData client)
    {
        GameStartManagerUpdatePatch.RosterChanged();
        if (client == null) return;
        LobbyLabel.Forget(client.Id);
        EACR.Forget(client.Id);
        PlayerNamePatches.Aliases.Forget(client.Id);
        string code = client.FriendCode, name = client.PlayerName;
        Logger.Info($" {name} / {code} / {client.PlatformData?.Platform}", "Joined The Game");
        if (!AmongUsClient.Instance.AmHost || BanManager.CheckBanPlayer(client) ||
            BanManager.IsPlayerInDenyName(client, name)) return;

        if (Utils.IsOnlineGame && Options.KickInvalidFriendCodes.GetBool() && !AccessList.ValidCode(code))
        {
            bool ban = Options.TempBanInvalidFriendCodes.GetBool();
            AmongUsClient.Instance.KickPlayer(client.Id, ban);
            string message = Translator.Get(ban ? "invalidFriendCodeBan" : "invalidFriendCodeKick", name);
            Logger.Info(message, ban ? "BanInvalidFriendCode" : "KickInvalidFriendCode");
            Logger.SendInGame(message);
            return;
        }

        if (!Options.EnableJoinMessages.GetBool() || ++JoinNum < Options.MessagePerPlayerNum.GetInt()) return;
        JoinNum = 0;
        SendChatPatch.SendTemplate("welcome");
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
class OnPlayerLeftPatch
{
    static void Postfix([HarmonyArgument(0)] ClientData client)
    {
        GameStartManagerUpdatePatch.RosterChanged();
        if (client == null) return;
        LobbyLabel.Forget(client.Id);
        EACR.Forget(client.Id);
        PlayerNamePatches.Aliases.Forget(client.Id);
        if (!AmongUsClient.Instance.AmHost) return;
        Utils.Poll?.Leave(client.Id, Time.unscaledTimeAsDouble);
        Main.SayStartTimes.Remove(client.Id);
        Main.SayDeniedWordTimes.Remove(client.Id);
        SeekerSelection.Manual.Remove(client.Id);
        DisableDevice.Forget(client.Id);
        FixedUpdate.Afk.Forget(client.Id);
        FixedUpdate.BadMovementTimer.Remove(client.Id);
        Logger.Info($" {client.PlayerName} left the game", "OnPlayerLeft");

        if (!Utils.InGame) return;
        PlayerControlCompleteTaskPatch.CalculateTaskWin();
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetLevel))]
public static class SetLevelPatch
{
    public static List<PlayerControl> HandledLevelKicks = [];
    public static void Prefix(PlayerControl __instance, uint level)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost) return;
        var data = __instance.Data;
        if (!data || data.Disconnected || data.ClientId < 0 || data.ClientId == client.HostId) return;

        long actual = (long)level + 1;
        int minimum = Options.KickLowLevelPlayer.GetInt();
        int maximum = Options.KickHighLevelPlayer.GetInt();
        bool low = Options.EnableKickLowLevelPlayer.GetBool() && actual < minimum;
        bool high = Options.EnableKickHighLevelPlayer.GetBool() && actual > maximum;
        if ((!low && !high) || (low && level == 0 && Options.DontKickLevelOnes.GetBool())) return;
        if (HandledLevelKicks.Contains(__instance) || Utils.Access.Lookup(data.FriendCode) > 0) return;

        bool ban = (low ? Options.TempBanLowLevelPlayer : Options.TempBanHighLevelPlayer).GetBool();
        string reason = low ? $"under level {minimum}" : $"above level {maximum}";
        string message = $"{data.PlayerName} (level {actual}) was {(ban ? "banned" : "kicked")} for being {reason}";
        HandledLevelKicks.Add(__instance);
        client.KickPlayer(data.ClientId, ban);
        Logger.Info(message, "LevelModeration");
        Logger.SendInGame(message);
/*
        int access = Utils.CheckAccessLevel(__instance.Data.FriendCode);
        string color = access switch
        {
            1 => "yellow",
            2 => "purple",
            3 => "red",
            _ => "white"
        };

        if (Main.DisableLobbyInfo.Value)
        {
            __instance.cosmetics.nameText.text = $"<color={color}>{__instance.Data.PlayerName}</color>";
        }
        else
        {
            __instance.cosmetics.nameText.text = $"<size=70%><color=#00ffff>Lv.{level}</color> | <color=yellow>{AmongUsClient.Instance.GetClientFromCharacter(__instance).PlatformData.Platform}</size>\n<color={color}>{__instance.Data.PlayerName}</color>";
        }*/
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
public static class ShowLobbyTimer_GameStartManager_Start_Postfix
{
    public static void Postfix(GameStartManager __instance)
    {
        if (__instance == null || !GameData.Instance || !AmongUsClient.Instance || AmongUsClient.Instance.NetworkMode == NetworkModes.LocalGame || !AmongUsClient.Instance.AmHost) return;

        // Toes who nose
        //Main.NormalOptions.MaxPlayers = 100;
        //OptionManager.SyncGameOptions();
        HudManager.Instance.ShowLobbyTimer(600);
    }
}

[HarmonyPatch(typeof(GameData), nameof(GameData.ShowNotification))]
public static class ShowNotificationPatch
{
    static bool Prefix(string playerName, DisconnectReasons reason)
    {
        string action = reason switch
        {
            DisconnectReasons.ExitGame => "left",
            DisconnectReasons.Sanctions or DisconnectReasons.Hacking or DisconnectReasons.Banned => "was banned from",
            DisconnectReasons.DuplicateConnectionDetected or DisconnectReasons.ClientTimeout or DisconnectReasons.Kicked => "was kicked from",
            _ => null
        };
        string message = $" {playerName} {action ?? "disconnected from"} the game. ({reason})";
        Logger.Info(message, "ShowNotificationPatch");
        if (action == null) return true;
        Logger.SendInGame(message);
        return false;
    }
}
