using AmongUs.GameOptions;
using UnityEngine;
using InnerNet;
using System.Diagnostics;
using System.IO;
using System;
using AmongUs.InnerNet.GameDataMessages;

namespace HoryTweaks;

public static class Utils
{
    public static bool IsLobby => AmongUsClient.Instance && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Joined;
    public static bool InGame => AmongUsClient.Instance && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started;
    public static bool isHideNSeek => GameOptionsManager.Instance.CurrentGameOptions.GameMode == GameModes.HideNSeek;
    public static bool IsOnlineGame => AmongUsClient.Instance.NetworkMode == NetworkModes.OnlineGame;

    public static bool IsShip => ShipStatus.Instance != null;
    public static bool CanMove => PlayerControl.LocalPlayer?.CanMove is true;
    public static bool IsDead => PlayerControl.LocalPlayer?.Data?.IsDead is true;

    public static bool IsFreePlay => AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay;
    public static bool IsMeeting => InGame && (MeetingHud.Instance);
    public static bool HandlingGameEnd;
    public static bool CanCallMeetings;

    public static string ColorString(Color32 color, string str) => $"<#{color.r:x2}{color.g:x2}{color.b:x2}{color.a:x2}>{str}</color>";
    public static byte GetActiveMapId()
    {
        byte id = GameOptionsManager.Instance.CurrentGameOptions.MapId;
        return MapArea.ResolveMap(id, CreateOptionsPickerPatch.FlippedSkeld);
    }

    internal static readonly AccessList Access = new(BanManager.VipListPath, BanManager.ModeratorListPath, BanManager.AdminListPath);

    public static string GetTabName(TabGroup tab, bool description = false)
    {
        string key = tab switch
        {
            TabGroup.SystemSettings => "systemSettings",
            TabGroup.ModerationSettings => "moderationSettings",
            TabGroup.ModSettings => "gameplaySettings",
            TabGroup.GamemodeSettings => "gamemodeSettings",
            _ => null
        };
        return key == null ? "" : Translator.Get(description ? key + "Desc" : key);
    }

    public static void DestroyTranslator(this GameObject obj)
    {
        var translator = obj.GetComponent<TextTranslatorTMP>();
        if (translator != null)
        {
            Object.Destroy(translator);
        }
    }

    public static void DestroyTranslator(this MonoBehaviour obj) => obj.gameObject.DestroyTranslator();

    internal static void ShowOptionChange(OptionItem optionItem)
    {
        if (!HudManager.InstanceExists || !HudManager.Instance.Notifier) return;
        var notificationPopper = HudManager.Instance.Notifier;
        string value = optionItem is BooleanOptionItem ? (optionItem.GetBool() ? "On" : "Off") : optionItem.GetString();
        string optionName = optionItem.GetOptionNameSCM();
        for (var parent = optionItem.Parent; parent != null; parent = parent.Parent)
            optionName = parent.GetOptionNameSCM() + " → " + optionName;
        string text = $"<font=\"Barlow-Black SDF\" material=\"Barlow-Black Outline\">{optionName}</font>: <font=\"Barlow-Black SDF\" material=\"Barlow-Black Outline\">{value}</font>";
        if (notificationPopper.lastMessageKey == 10000 + optionItem.Id && notificationPopper.activeMessages.Count > 0)
        {
            notificationPopper.activeMessages[notificationPopper.activeMessages.Count - 1].UpdateMessage(text);
        }
        else
        {
            notificationPopper.lastMessageKey = 10000 + optionItem.Id;
            LobbyNotificationMessage settingmessage = Object.Instantiate(notificationPopper.notificationMessageOrigin, Vector3.zero, Quaternion.identity, notificationPopper.transform);
            settingmessage.transform.localPosition = new Vector3(0f, 0f, -2f);
            settingmessage.SetUp(text, notificationPopper.settingsChangeSprite, notificationPopper.settingsChangeColor, new Action(() =>
            {
                notificationPopper.OnMessageDestroy(settingmessage);
            }));
            notificationPopper.ShiftMessages();
            notificationPopper.AddMessageToQueue(settingmessage);
        }
        SoundManager.Instance.PlaySoundImmediate(notificationPopper.settingsChangeSound, false, 1f, 1f, null);
    }

    public static string GetOptionNameSCM(this OptionItem optionItem)
    {
        if (optionItem.Name == "Enable")
        {
            int id = optionItem.Id;
            while (id % 10 != 0)
                --id;
            var optionItem2 = OptionItem.AllOptions.FirstOrDefault(opt => opt.Id == id);
            return optionItem2 != null ? optionItem2.GetName() : optionItem.GetName();
        }
        else
        return optionItem.GetName();
    }

    internal static bool OfficialRegion
    {
        get
        {
            var region = ServerManager.InstanceExists ? ServerManager.Instance.CurrentRegion : null;
            return region == null || RegionLabel.Matches(region.PingServer, "among.us");
        }
    }

    internal static void ShowPopup(string text)
    {
        if (!DisconnectPopup.InstanceExists) return;
        var popup = DisconnectPopup.Instance;
        popup.ShowCustom(text);
        // The options menu sits in front of the popup's usual depth.
        var position = popup.transform.localPosition;
        popup.transform.localPosition = new Vector3(position.x, position.y, -800f);
    }

    public static string GetRegionName(IRegionInfo region = null)
    {
        // Joining games shows incorrect regions
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost) return "";
        if (client.NetworkMode != NetworkModes.OnlineGame) return "Server: Local Game";
        region ??= ServerManager.Instance?.CurrentRegion;
        if (region == null) return "";
        string name = region.Name ?? "";

        // Official servers
        if (RegionLabel.Matches(region.PingServer, "among.us")) return RegionLabel.Official(name);
        // Modded Servers
        return RegionLabel.Custom(name, region.Servers?.FirstOrDefault()?.Ip);
    }

    public static void ClearLeftoverData()
    {
        Logger.Info(" Cleared Leftover Data", "Utils");

        RpcSetTasksPatch.GlobalTaskIds = null;
        HandlingGameEnd = false;
        GameStartManagerUpdatePatch.Reset();
        Main.GameTimer = 0f;
        Main.AfkTimer = 0f;
        FixedUpdate.Afk.Clear();


        ChatDelivery.LeaveRoom(TaskScope.Menu);
        CanCallMeetings = true;

        PlayerControlCompleteTaskPatch.playerTasksCompleted.Clear();

        OnPlayerJoinedPatch.JoinNum = 0;

        PlayerControlSetRolePatch.End();
        SeekerSelection.Manual.Clear();

        OnGameStartPatch.PastStartScreen = false;

        FixedUpdate.ResetMovement();

        CancelPoll();
    }

    public static void ShowLastResult(byte playerId = byte.MaxValue)
    {
        if (InGame)
        {
            Logger.SendInGame($"Hi, you're currently in-game. Let's use this command afterwards");
            return;
        }

        if (string.IsNullOrEmpty(NormalGameEndChecker.LastWinReason))
        {
            Logger.SendInGame($"Your command was canceled due to not having the required info");
            return;
        }

        PlayerControl.LocalPlayer.RpcSendChat($"{NormalGameEndChecker.LastWinReason}");
    }

    public static bool TryGetColorId(string input, out byte colorId) => PlayerColor.TryParse(input, out colorId);

    public static void ChatCommand(ChatController chat, string msg, string msg2, bool multi)
    {
        if (ChatDelivery.Busy) return;
        SendChatPatch.ClearInput(chat);
        ScheduleChat(msg, multi ? msg2 : null, 0f);
    }

    public static void ModeratorChatCommand(string msg, string msg2, bool multi) => Reply(null, msg, multi ? msg2 : null);

    internal static void Reply(ChatController chat, string message, string second = null, string third = null) =>
        ScheduleChat(message, second, chat ? 0f : 2.2f, third);

    private static bool ScheduleChat(string first, string second, float delay, string third = null)
    {
        var sender = PlayerControl.LocalPlayer;
        return sender && ChatDelivery.Start(text => sender && sender == PlayerControl.LocalPlayer &&
            AmongUsClient.Instance && AmongUsClient.Instance.AmHost && sender.RpcSendChat(text),
            delay, first, second, third);
    }

    // 0 = no winner. 1 = solo winner. 2 = add winner.
    public static void CustomWinnerEndGame(PlayerControl winner, int winnerType)
    {
        if (HandlingGameEnd || !InGame || !AmongUsClient.Instance.AmHost || winnerType is not (0 or 1)) return;
        HandlingGameEnd = true;
        var game = GameManager.Instance;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || !player.Data || player.Data.Disconnected) continue;
            bool wins = winnerType == 1 && player == winner;
            player.RpcSetRole(wins ? RoleTypes.ImpostorGhost : RoleTypes.CrewmateGhost, false);
        }

        new LateTask(() =>
        {
            if (game && GameManager.Instance == game && HandlingGameEnd && InGame && AmongUsClient.Instance.AmHost)
                game.RpcEndGame(GameOverReason.ImpostorsByVote, false);
        }, 1f, "CustomWinnerEndGame");
    }

    public static void ContinueEndGame(GameOverReason gameOverReason)
    {
        if (HandlingGameEnd || !InGame || !AmongUsClient.Instance.AmHost || !GameManager.Instance) return;
        HandlingGameEnd = true;
        GameManager.Instance.RpcEndGame(gameOverReason, false);
        Logger.Info($" {gameOverReason}", "ContinueEndGame");
    }

    public static void DumpLog()
    {
#if ANDROID
        string root = BanManager.DataPath;
#else
        string root = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(root)) root = BepInEx.Paths.GameRootPath;
#endif
        try
        {
            string source = Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log");
            string path = LogExport.Copy(source, root, Main.ModVersion, DateTime.Now);
            Logger.SendInGame($"Log saved in HT-logs/{Path.GetFileName(path)}");
#if !ANDROID
            if (OperatingSystem.IsWindows())
            {
                try { Process.Start("explorer.exe", $"/select,\"{path}\"")?.Dispose(); }
                catch (System.ComponentModel.Win32Exception ex) { Logger.Warn(ex.Message, "DumpLog"); }
            }
#endif
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(ex, "DumpLog");
            Logger.SendInGame("Could not copy LogOutput.log");
        }
    }

    private static readonly Dictionary<(string Path, float Scale), Sprite> CachedSprites = new();

    public static Sprite LoadSprite(string path, float pixelsPerUnit = 1f)
    {
        var key = (path, pixelsPerUnit);
        if (CachedSprites.TryGetValue(key, out var sprite) && sprite && sprite.texture) return sprite;
        Texture2D texture = null;
        try
        {
            using var stream = typeof(Utils).Assembly.GetManifestResourceStream(path)
                ?? throw new FileNotFoundException("Missing embedded image", path);
            using var reader = new BinaryReader(stream);
            byte[] bytes = reader.ReadBytes(checked((int)stream.Length));
            texture = new Texture2D(2, 2, TextureFormat.ARGB32, true);
            if (!ImageConversion.LoadImage(texture, bytes, true)) throw new InvalidDataException(path);
            sprite = Sprite.Create(texture, new(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
            sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
            return CachedSprites[key] = sprite;
        }
        catch (Exception error)
        {
            if (texture) Object.Destroy(texture);
            Logger.Error($"Failed to load {path}: {error.Message}", "LoadSprite");
            return null;
        }
    }

    public static void ForceSkipMeeting(bool countVotes)
    {
        if (InGame && AmongUsClient.Instance.AmHost) MeetingVotes.Complete(MeetingHud.Instance, countVotes);
    }

        // Logger.Info($"Found {methodName}.MoveNext", "GetStateMachineMoveNext");
    public static readonly Dictionary<byte, string> StoredRoleText = new();
    public static string GetRoleText(PlayerControl p)
    {
        if (!p || !p.Data) return "";
        var role = p.Data.RoleType;
        string color = EACR.IsImpostor(role) || role == RoleTypes.ImpostorGhost ? "#ff1919" : "#8cffff";
        return $"<color={color}>{role}</color>";
    }

    internal static LobbyPoll Poll { get; private set; }
    internal static PollSchedule AutomaticPolls;
    internal static void CancelPoll(bool keepSchedule = false)
    {
        Poll = null;
        if (!keepSchedule) AutomaticPolls = null;
    }

    public static void MapVote(bool moderator)
    {
        bool all = !Options.CustomizeMapVote.GetBool();
        StartPoll(new LobbyPoll(true, Options.MapVoteDuration.GetInt(), Time.unscaledTimeAsDouble + (moderator ? 2.2 : 0),
            new("Skeld", 0, all || Options.IncludeSkeld.GetBool()),
            new("Mira", 1, all || Options.IncludeMira.GetBool()),
            new("Polus", 2, all || Options.IncludePolus.GetBool()),
            new("Airship", 4, all || Options.IncludeAirship.GetBool()),
            new("Fungle", 5, all || Options.IncludeFungle.GetBool()),
            new("Dleks", 3, all || Options.IncludeDleks.GetBool())));
    }

    public static void ModeVote(bool moderator)
    {
        bool all = !Options.CustomizeModeVote.GetBool();
        StartPoll(new LobbyPoll(false, Options.ModeVoteDuration.GetInt(), Time.unscaledTimeAsDouble + (moderator ? 2.2 : 0),
            new("Standard", 0, all || Options.IncludeStandard.GetBool()),
            new("0 Kill Cooldown", 0, all || Options.IncludeNoKillCooldown.GetBool(), ZeroCooldown: true),
            new("Speedrun", 2, all || Options.IncludeSpeedrun.GetBool()),
            new("Shift and Seek", 1, all || Options.IncludeShiftAndSeek.GetBool()),
            new("Poof and Seek", 3, all || Options.IncludePoofAndSeek.GetBool())));
    }

    private static void StartPoll(LobbyPoll poll)
    {
        if (Poll != null || ChatDelivery.Busy || GameStartManagerUpdatePatch.CountingDown ||
            !IsLobby || !AmongUsClient.Instance.AmHost || !poll.HasChoices) return;
        Poll = poll;
        TickPoll(Time.unscaledTimeAsDouble);
    }

    internal static void TickPoll(double now)
    {
        var poll = Poll;
        if (poll == null || ChatDelivery.Busy || !PlayerControl.LocalPlayer) return;
        if (poll.Open(now) && !ScheduleChat(poll.Announcement, null, 0f))
        {
            Poll = null;
            return;
        }
        if (!poll.Closed(now)) return;
        Poll = null;
        var (winner, results) = poll.Result();
        ScheduleChat(SendChatPatch.ConvertNum(results), null, 0f);
        if (winner == null) return;
        if (!poll.IsMap)
        {
            Options.Gamemode.SetValue(winner.Id);
            FixedUpdateInGamePatch.ApplyMode(winner.Id, winner.ZeroCooldown);
        }
        else if (!CreateOptionsPickerPatch.SelectMap(winner.Id))
            Logger.Warn("Map picker unavailable at vote completion", "MapPoll");
    }

    // As of v2026.8.18, Innersloth bans the host for hacking if the start game button is pressed when any player is not Serialized (or something similar).
    // CheckValidData serves as an emergency blockage to prevent this and stop host from being kicked.
    public static bool CheckValidData()
    {
        if (!AmongUsClient.Instance.AmHost) return true;

        foreach (var p in PlayerControl.AllPlayerControls)
        {
            if (p == null || !p.hasBeenSerialized)
            {
                return false;
            }
        }
        return true;
    }

    public static string ConvertPlatform(Platforms input)
    {
        if (input == Platforms.StandaloneSteamPC) return "Steam";
        if (input == Platforms.Playstation) return "PS";
        if (input == Platforms.StandaloneWin10) return "Win10";
        if (input == Platforms.StandaloneEpicPC) return "Epic";

        return input.ToString();
    }
}