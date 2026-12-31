using System;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch]
internal static class ChatHistory
{
    private static List<ChatLine> Lines = new();
    private static SentHistory Sent = new();
    private static bool displaying;
    private static int? room;

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined)), HarmonyPostfix]
    private static void Join()
    {
        if (room != AmongUsClient.Instance.GameId) Reset();
        room = AmongUsClient.Instance.GameId;
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected)), HarmonyPrefix]
    private static void Reset()
    {
        room = null;
        Lines = new();
        Sent = new();
        MatchSummary.Clear();
        LobbyLabel.Clear();
        EACR.Reset();
        PlayerNamePatches.Aliases.Clear();
    }

    // Grow only on demand. Large pools make vanilla realign hundreds of TMP objects per message.
    [HarmonyPatch(typeof(ChatController), nameof(ChatController.GetPooledBubble)), HarmonyPrefix]
    private static void Grow(ChatController __instance)
    {
        var pool = __instance.chatBubblePool;
        if (Main.DisableChatModifier.Value || !pool || !pool.Prefab || pool.NotInUse != 0 || pool.InUse >= 100) return;
        pool.poolSize = Math.Max(pool.poolSize, pool.InUse + 1);
        pool.CreateOneInactive(pool.Prefab);
    }

    // Record only rendered bubbles, after the game's visibility and censor checks.
    [HarmonyPatch(typeof(ChatBubble), nameof(ChatBubble.SetText)), HarmonyPostfix]
    private static void Record(ChatBubble __instance)
    {
        if (displaying || Main.DisableChatModifier.Value || !__instance.TextArea || !__instance.NameText) return;
        Lines.Add(new(DateTime.Now, __instance.NameText.text, __instance.TextArea.text));
    }

    internal static void Recall(TextBoxTMP box)
    {
        bool older = Input.GetKeyDown(KeyCode.UpArrow);
        if (!older && !Input.GetKeyDown(KeyCode.DownArrow)) return;
        if (!CommandHelper.IsChatTextArea(box) || !HudManager.Instance.Chat.IsOpenOrOpening) return;
        string current = box.text;
        string next = Sent.Move(older, current);
        if (next != current) box.SetText(next);
    }

    internal static bool Handle(ChatController chat, string typed, string text)
    {
        if (!Main.DisableChatModifier.Value) Sent.Add(typed);
        string output;
        if (ChatCommand.ArgumentOf("/player", text) is { } target) output = PlayerCard.Describe(target);
        else
        {
            if (!ChatCommand.TryPage(text, out string command, out int page)) return false;
            if (command == "/help" && !AmongUsClient.Instance.AmHost) return false;
            output = command switch
            {
                "/history" => LocalPages.Render(command, Lines, page, 6, true, ChatLine.Append),
                "/help" => LocalPages.Help(page),
                _ => MatchSummary.Page(page)
            };
        }
        chat.freeChatField.textArea.SetText("");
        displaying = true;
        try { chat.AddChat(PlayerControl.LocalPlayer, output, false); }
        finally { displaying = false; }
        return true;
    }
}
