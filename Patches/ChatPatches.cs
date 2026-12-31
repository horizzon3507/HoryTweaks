using AmongUs.GameOptions;
using Hazel;
using InnerNet;
using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace HoryTweaks;

[HarmonyPatch]
internal static class ChatControllerThemePatch
{
    [HarmonyPatch(typeof(ChatController), nameof(ChatController.OnEnable)), HarmonyPostfix]
    private static void Enable(ChatController __instance)
    {
        ChatTheme.ApplyInput(__instance);
        Configure(__instance);
    }

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.Toggle)), HarmonyPostfix]
    private static void Toggle(ChatController __instance)
    {
        if (!__instance.IsOpenOrOpening) return;
        Configure(__instance);
        ChatTheme.Apply(__instance);
    }

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.GetPooledBubble)), HarmonyPostfix]
    private static void Bubble(ChatBubble __result) => ChatTheme.ApplyBubble(__result);

    [HarmonyPatch(typeof(ChatBubble), nameof(ChatBubble.SetName)), HarmonyPostfix]
    private static void Name(ChatBubble __instance) => ChatTheme.ApplyBubble(__instance);

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.UpdateChatMode)), HarmonyPostfix]
    internal static void Configure(ChatController __instance)
    {
        if (!__instance || !__instance.freeChatField) return;
        var box = __instance.freeChatField.textArea;
        bool modified = !Main.DisableChatModifier.Value;
        if (!box || !modified && box.allowAllCharacters) return;
        box.characterLimit = modified ? 120 : 100;
        box.AllowSymbols = box.AllowEmail = modified;
        if (__instance.freeChatField.charCountText && box.text != null) __instance.freeChatField.UpdateCharCount();
        Cooldown(__instance);
    }

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat)), HarmonyPostfix]
    private static void Cooldown(ChatController __instance)
    {
        if (!Main.DisableChatModifier.Value && __instance.timeSinceLastMessage < 0.9f)
            __instance.timeSinceLastMessage = 0.9f;
    }

    internal static void RefreshInput()
    {
        if (HudManager.InstanceExists && HudManager.Instance) Configure(HudManager.Instance.Chat);
    }
}

[HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
internal static class SendChatPatch
{
    public static string ConvertNum(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        int digitCount = 0;

        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] is >= '0' and <= '9' && ++digitCount > 5)
            {
                var sb = new System.Text.StringBuilder(input.Length);

                foreach (char c in input)
                {
                    if (c is >= '0' and <= '9')
                        sb.Append(Main.CircledDigits[c - '0']);
                    else
                        sb.Append(c);
                }
                return sb.ToString();
            }
        }
        return input;
    }

    internal static void SendTemplate(string name, ChatController chat = null)
    {
        BanManager.LoadTemplates();
        if (!BanManager.Templates.TryGetValue(name, out var raw))
        {
            if (!chat) return;
            Logger.Info($"Could not find template '{name}'", "TemplateManager");
            chat.AddChat(PlayerControl.LocalPlayer, $"Template '{name}' not found.");
            return;
        }
        string message = BanManager.CheckTemplate(raw);
        if (message.Length == 0) return;
        if (message.Length > 120)
            HudManager.Instance?.Chat?.AddChat(PlayerControl.LocalPlayer, Translator.Get("tooLongTemplate"));
        else Utils.Reply(chat, message);
    }

    internal static bool ControlGame(string text, Func<int> access = null)
    {
        if (text is "/em" or "/endmeeting")
        {
            if (!Utils.InGame || !MeetingVotes.Open(MeetingHud.Instance) ||
                access != null && access() < Options.SlashEndMeetingCmd.GetValue()) return true;
            MeetingHud.Instance.RpcClose();
            foreach (var player in PlayerControl.AllPlayerControls)
                if (player && player.Data?.RoleType == RoleTypes.Shapeshifter)
                    player.CmdCheckRevertShapeshift(false);
            return true;
        }

        if (text is not ("/s" or "/start" or "/eg" or "/endgame" or "/private" or "/public")) return false;
        if (access != null && access() < Options.SlashStartAndEndGameCmd.GetValue()) return true;
        if (text is "/eg" or "/endgame")
        {
            if (Utils.InGame && GameManager.Instance) GameManager.Instance.RpcEndGame(GameOverReason.ImpostorDisconnect, false);
        }
        else if (Utils.IsLobby)
        {
            if (text is "/private" or "/public") AmongUsClient.Instance.ChangeGamePublic(text == "/public");
            else if (GameStartManager.InstanceExists) GameStartManager.Instance.BeginGame();
        }
        return true;
    }

    internal static bool ShareInfo(string text, ChatController chat, Func<int> access = null)
    {
        if (text is "/mapvote" or "/gmvote")
        {
            if (Utils.IsLobby && (access == null || access() >= Options.SlashMapAndSeekerCmd.GetValue()))
            {
                if (text == "/mapvote") Utils.MapVote(access != null);
                else Utils.ModeVote(access != null);
            }
            return true;
        }
        if (text is "/l" or "/lastgame" or "/ht" or "/socials")
        {
            if (access != null && access() < Options.SlashLastGameCmd.GetValue()) return true;
            string reply = text is "/ht" or "/socials"
                ? "HT socials:\n\ng i t h u b . c o m /\nhorizzon3507/HoryTweaks"
                : Utils.InGame ? null : NormalGameEndChecker.LastWinReason;
            if (!string.IsNullOrEmpty(reply)) Utils.Reply(chat, reply);
            return true;
        }
        if (!text.StartsWith("/t ", StringComparison.Ordinal)) return DescribeMode(text, chat, access);
        if (access == null || access() >= Options.SlashRolesAndGamemodeCmd.GetValue())
            SendTemplate(text[3..].Trim(), chat);
        return true;
    }

    internal static bool DescribeMode(string text, ChatController chat = null, Func<int> access = null, bool extra = false)
    {
        const string detail = "Correctly killing a target will directly turn them into a ghost and leave no dead body";
        bool current = text is "/r" or "/roles";
        if (current)
        {
            text = Options.Gamemode.GetValue() switch
            {
                1 => "/sns",
                2 => "/sr",
                3 => "/pns",
                _ when GameOptionsManager.Instance.CurrentGameOptions.GetFloat(FloatOptionNames.KillCooldown) == 0.001f => "/0kc",
                _ => ""
            };
        }

        (string first, string second) = text switch
        {
            "/0kc" or "/0killcooldown" => ("0 Kill Cooldown:\n\nImpostors have no kill cooldown, and optionally can't kill after a game starts for 5 seconds", null),
            "/sns" or "/shiftandseek" => ("Shift and Seek:\n\nImpostors can only kill someone while shapeshifted as them\nMeetings & Reports = Off", $"Crewmates win by tasks/surviving {Options.CrewAutoWinsGameAfter.GetInt()}s\nImpostors win by killing Crewmates"),
            "/sns2" or "/shiftandseek2" => (detail, null),
            "/sr" or "/speedrun" => ($"Speedrun:\n\nEveryone is a crewmate. The 1st player to finish tasks wins the game. Game auto ends after {Options.GameAutoEndsAfter.GetInt()}s", null),
            "/pns" or "/poofandseek" => ($"Poof and Seek:\n\nImpostors can only move while vanished\n Meetings & Reports = Off\nVisibly moving {Options.BadMoveTimeToSuicide.GetInt()}s as Phantom = Suicide", $"Crewmates win by doing tasks or surviving {Options.PNSCrewAutoWinsGameAfter.GetInt()}s\nImpostors win by killing everyone"),
            _ => (null, null)
        };
        if (first == null && !current) return false;
        if (access != null && access() < Options.SlashRolesAndGamemodeCmd.GetValue()) return true;
        if (first != null) Utils.Reply(chat, first, second, extra ? detail : null);
        if (current && chat) chat.timeSinceLastMessage = 0.8f;
        return true;
    }

    internal static void ClearInput(ChatController chat)
    {
        var input = chat.freeChatField.textArea;
        input.Clear();
        input.SetText(string.Empty);
    }

    private static bool EditAccess(ChatController chat, string text)
    {
        int space = text.IndexOf(' ');
        if (space < 0 || text[0] != '/') return false;
        string command = text[1..space];
        bool remove = command.StartsWith("remove", StringComparison.Ordinal);
        string level = remove ? command[6..] : command;
        string path = level switch
        {
            "vip" => BanManager.VipListPath,
            "moderator" => BanManager.ModeratorListPath,
            "admin" => BanManager.AdminListPath,
            _ => null
        };
        if (path == null) return false;

        string name = text[(space + 1)..].Trim();
        string message = Translator.Get("permFail", LocalPages.Plain(name));
        var target = PlayerTarget.Find(name);
        try
        {
            if (target && Utils.Access.Edit(path, target.FriendCode, remove))
                message = Translator.Get(level + (remove ? "Remove" : "Add"), target.PlayerName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(e, "EditAccess");
        }
        chat.AddChat(PlayerControl.LocalPlayer, message);
        return true;
    }

    public static bool Prefix(ChatController __instance)
    {
        if (!__instance.freeChatField || !__instance.freeChatField.textArea || !PlayerControl.LocalPlayer) return true;
        string typed = __instance.freeChatField.textArea.text ?? "";
        string msgtext = typed.Trim();
        if (ChatHistory.Handle(__instance, typed, msgtext)) return false;
        bool host = AmongUsClient.Instance.AmHost;
        if (msgtext.StartsWith('/'))
        {
            string text = msgtext.ToLowerInvariant();
            if (text == "/reload")
            {
                string key = Translator.Reload() ? "translationReloaded" : "translationResetFailed";
                __instance.AddChat(PlayerControl.LocalPlayer, Translator.Get(key));
            }
            else if (text == "/dump") Utils.DumpLog();
            else if (host) return Command(__instance, msgtext, text);
            else return true;
            ClearInput(__instance);
            return false;
        }
        if (!host) return true;
        if (__instance.timeSinceLastMessage < 3f || ChatDelivery.Busy) return false;
        Logger.Info($" {PlayerControl.LocalPlayer.Data.PlayerName}: {msgtext}", "SendChat");
        return true;
    }

    private static bool Command(ChatController chat, string typed, string text)
    {
        if (text == "/forceskip" || text.StartsWith("/forceskip ", StringComparison.Ordinal))
        {
            if (Utils.IsMeeting)
            {
                string arg = text["/forceskip".Length..].Trim();
                if (arg is "" or "true" or "false") Utils.ForceSkipMeeting(arg == "true");
                else chat.AddChat(PlayerControl.LocalPlayer, Translator.Get("forceSkipDesc"));
            }
        }
        else if (!ControlGame(text) && !EditAccess(chat, text) && !HandleSeekers(text, chat))
        {
            if (chat.timeSinceLastMessage < 3f || ChatDelivery.Busy) return false;
            if (ChatCommand.ColorArgument(text) is { } color)
            {
                if (!Utils.TryGetColorId(color, out byte id)) return false;
                PlayerControl.LocalPlayer.RpcSetColor(id);
            }
            else if (ChatCommand.ArgumentOf("/colorall", text) is { } everyone) ColorEveryone(chat, everyone);
            else if (ChatCommand.ArgumentOf("/name", typed) is { } name) Rename(chat, name);
            else if (RemovalCommand.TryParse(text, out var removal))
            {
                if (!RemovePlayer(removal)) return false;
            }
            else if (!ShareInfo(text, chat))
            {
                Utils.Poll?.Vote(PlayerControl.LocalPlayer.Data.ClientId, text, Time.unscaledTimeAsDouble);
                //__instance.freeChatField.textArea.SetText(converted);
                //Utils.ChatCommand(__instance, $"{converted}", "", false);
                return true;
            }
        }
        ClearInput(chat);
        return false;
    }

    private static void ColorEveryone(ChatController chat, string color)
    {
        if (!Utils.TryGetColorId(color, out byte id))
        {
            chat.AddChat(PlayerControl.LocalPlayer, Translator.Get("colorUnknown", LocalPages.Plain(color)));
            return;
        }
        FavoriteColor.Paused = true;
        try
        {
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                var data = player ? player.Data : null;
                if (data && !data.Disconnected && data.DefaultOutfit?.ColorId != id) player.RpcSetColor(id);
            }
        }
        finally { FavoriteColor.Paused = false; }
        chat.timeSinceLastMessage = 0.8f;
    }

    private static void Rename(ChatController chat, string name)
    {
        string error = !Utils.IsLobby ? Translator.Get("lobbyOnly")
            : PlayerName.Valid(name) ? null
            : Translator.Get("nameInvalid", PlayerName.Limit);
        if (error != null)
        {
            chat.AddChat(PlayerControl.LocalPlayer, error);
            return;
        }
        PlayerNamePatches.Rename(PlayerControl.LocalPlayer, name);
        chat.timeSinceLastMessage = 0.8f;
    }

    // Banning works by name and color. Commands are separated incase someone has a color as their name
    internal static bool RemovePlayer(RemovalCommand command, string actor = null)
    {
        var data = PlayerTarget.Find(command.Target, command.ByColor);
        if (!data || actor != null && Utils.Access.Lookup(data.FriendCode) > 0) return false;
        string name = data.PlayerName;
        AmongUsClient.Instance.KickPlayer(data.ClientId, command.Ban);
        Logger.Info($" {actor} {(command.Ban ? "banned" : "kicked")} {name}", "Kick&BanCommand");
        return true;
    }

    internal static bool HandleSeekers(string text, ChatController chat, Func<int> access = null)
    {
        bool clear = text is "/clearseeker" or "/clearseekers";
        bool add = text.StartsWith("/seeker ", StringComparison.Ordinal);
        if (!clear && !add && (access != null || text != "/seekers")) return false;
        if (access != null && access() < Options.SlashMapAndSeekerCmd.GetValue()) return true;
        var selected = SeekerSelection.Manual;
        if (clear)
        {
            selected.Clear();
            chat.AddChat(PlayerControl.LocalPlayer, Translator.Get("clearedSeekers"));
            return true;
        }
        if (add && (!Utils.IsLobby || !Utils.isHideNSeek)) return true;
        if (add)
        {
            string name = text[8..].Trim();
            var target = PlayerTarget.Find(name, allowOwner: !Main.GM.Value);
            if (!target)
            {
                chat.AddChat(PlayerControl.LocalPlayer, Translator.Get("permFail", LocalPages.Plain(name)));
                return true;
            }
            if (!selected.Contains(target.ClientId)) selected.Add(target.ClientId);
        }
        var names = new Dictionary<int, string>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || Main.GM.Value && player.AmOwner) continue;
            var data = player.Data;
            if (data && !data.Disconnected && selected.Contains(data.ClientId)) names[data.ClientId] = LocalPages.Plain(data.PlayerName);
        }
        int limit = Options.NumSeekers.GetInt();
        var ordered = selected.Where(names.ContainsKey).Select(id => names[id]);
        chat.AddChat(PlayerControl.LocalPlayer, Translator.Get("seekers") + $"({names.Count}/{limit}) " + string.Join(", ", ordered));
        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
public static class RPCHandlerPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] byte callId, [HarmonyArgument(1)] MessageReader reader)
    {
        if (!AmongUsClient.Instance.AmHost || !__instance) return true;
        if (!EACR.AllowRpc(__instance, (RpcCalls)callId, reader, out string message)) return false;
        if (message == null) return true;
        var data = __instance.Data;
        if (!data || data.Disconnected || __instance.AmOwner || __instance.OwnerId != data.ClientId ||
            AmongUsClient.Instance.GetClient(data.ClientId) is not { } connection || connection.Character != __instance) return false;
        if (string.IsNullOrWhiteSpace(message)) return true;
        Logger.Info($" {data.PlayerName}: {message}", "SendChat");

        // A player's replicated data alone cannot grant moderator privileges.
        int? level = data.FriendCode == connection.FriendCode ? null : 0;
        bool command = message[0] == '/';
        bool moderate = Options.EnableDeniedWords.GetBool() || Options.AutoKickStart.GetBool() && Utils.IsLobby;
        if (!command && Utils.IsMeeting) MatchSummary.CheckClaims(data, message);
        if (!command && !moderate) return true;
        string text = message.ToLowerInvariant();
        if (moderate && BanManager.Moderate(__instance, text, ref level)) return true;
        if (command) Dispatch(__instance, message, text.TrimEnd(), level);
        return true;
    }

    private static void Dispatch(PlayerControl player, string message, string text, int? level)
    {
        int Access() => level ??= Utils.Access.Lookup(player.Data.FriendCode);
        if (SendChatPatch.ControlGame(text, Access)) return;
        if (SendChatPatch.HandleSeekers(text, HudManager.Instance.Chat, Access)) return;
        if (ChatCommand.ColorArgument(text) is { } color)
        {
            if (!Utils.InGame && Utils.TryGetColorId(color, out byte id) &&
                Access() >= Options.SlashColorCmd.GetValue() && (id <= 17 || Options.AllowFortegreen.GetBool()))
                player.RpcSetColor(id);
            return;
        }
        if (ChatCommand.RequestedName(message) is { } name)
        {
            if (Utils.IsLobby && PlayerName.Valid(name) && Access() >= Options.SlashNameCmd.GetValue() &&
                AmongUsClient.Instance.GetClient(player.Data.ClientId) is { } client && !BanManager.IsPlayerInDenyName(client, name))
                PlayerNamePatches.Rename(player, name);
            return;
        }
        if (RemovalCommand.TryParse(text, out var removal))
        {
            if (removal.Allowed(Access(), Options.SlashKickCmd.GetValue(), Options.SlashBanCmd.GetValue()))
                SendChatPatch.RemovePlayer(removal, player.Data.PlayerName ?? "");
            return;
        }
        Utils.Poll?.Vote(player.Data.ClientId, text, Time.unscaledTimeAsDouble);
        if (!ChatDelivery.Busy && !GameStartManagerUpdatePatch.CountingDown)
            SendChatPatch.ShareInfo(text, null, Access);
    }
}

[HarmonyPatch(typeof(FreeChatInputField), nameof(FreeChatInputField.UpdateCharCount))]
public static class FreeChatInputFieldUpdateCharCountPatch
{
    public static void Postfix(FreeChatInputField __instance)
    {
        if (!Main.DisableChatModifier.Value && __instance.charCountText && __instance.textArea)
            __instance.charCountText.SetText($"{__instance.textArea.text?.Length ?? 0}/120");
    }
}

// https://github.com/astra1dev/AUnlocker/blob/main/src/Patches/ChatPatches.cs
[HarmonyPatch(typeof(TextBoxTMP), nameof(TextBoxTMP.Update))]
public static class TextBoxTMPUpdatePatch
{
    public static void Postfix(TextBoxTMP __instance)
    {
        if (!__instance.hasFocus) return;
        CommandHelper.TryAutocomplete(__instance);

        if (Main.DisableChatModifier.Value) return;
        ChatHistory.Recall(__instance);
        if (!(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) return;
        bool cut = Input.GetKeyDown(KeyCode.X);
        if (cut || Input.GetKeyDown(KeyCode.C))
        {
            GUIUtility.systemCopyBuffer = __instance.text;
            if (cut) __instance.SetText("");
        }
        else if (Input.GetKeyDown(KeyCode.V))
        {
            string current = __instance.text ?? "";
            string next = LocalPages.Paste(current, GUIUtility.systemCopyBuffer, __instance.characterLimit);
            if (next != current) __instance.SetText(next);
        }
    }
}
