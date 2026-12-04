using UnityEngine;

namespace HoryTweaks;

internal static class ChatTheme
{
    private static readonly Color32 DarkInputBackground = new(40, 40, 40, byte.MaxValue);
    private static readonly Color32 LightInputBackground = new(255, 255, 255, byte.MaxValue);
    private static readonly Color DarkIconColor = new(0.5f, 0.5f, 0.5f, 1f);
    private static readonly Color LightIconColor = Color.white;
    private static readonly Color DarkBubbleTextColor = Color.white;
    private static readonly Color LightBubbleTextColor = new(0.15f, 0.15f, 0.15f, 1f);
    private static readonly Color DarkBubbleColor = new(0.15f, 0.15f, 0.15f, 1f);
    private static readonly Color LightBubbleColor = Color.white;

    public static bool Enabled => Main.ChatDarkMode.Value;

    public static void ApplyToHud()
    {
        if (!HudManager.InstanceExists || HudManager.Instance == null || HudManager.Instance.Chat == null) return;

        Apply(HudManager.Instance.Chat);
    }

    public static void Apply(ChatController chat)
    {
        if (chat == null) return;

        ApplyInput(chat);
        ApplyQuickChat(chat);
        ApplyBubbles(chat);
    }

    public static void ApplyInput(ChatController chat)
    {
        if (chat == null || chat.freeChatField == null || chat.freeChatField.background == null || chat.freeChatField.textArea == null) return;
        if (chat.freeChatField.textArea.compoText == null || chat.freeChatField.textArea.outputText == null) return;

        Color32 backgroundColor = Enabled ? DarkInputBackground : LightInputBackground;
        Color textColor = Enabled ? Color.white : Color.black;

        chat.freeChatField.background.color = backgroundColor;
        chat.freeChatField.textArea.compoText.Color(textColor);
        chat.freeChatField.textArea.outputText.color = textColor;
    }

    public static void ApplyBubble(ChatBubble bubble)
    {
        if (bubble == null || bubble.TextArea == null || bubble.Background == null) return;

        float alpha = bubble.Background.color.a;
        if (Enabled)
        {
            bubble.TextArea.color = DarkBubbleTextColor;
            bubble.Background.color = new Color(DarkBubbleColor.r, DarkBubbleColor.g, DarkBubbleColor.b, alpha);
        }
        else
        {
            bubble.TextArea.color = LightBubbleTextColor;
            bubble.Background.color = new Color(LightBubbleColor.r, LightBubbleColor.g, LightBubbleColor.b, alpha);
        }
    }

    private static void ApplyQuickChat(ChatController chat)
    {
        if (chat.quickChatField != null && chat.quickChatField.background != null && chat.quickChatField.text != null)
        {
            chat.quickChatField.background.color = Enabled ? DarkInputBackground : LightInputBackground;
            chat.quickChatField.text.color = Enabled ? Color.white : Color.black;
        }

        Color iconColor = Enabled ? DarkIconColor : LightIconColor;
        SetIconColor(chat.quickChatButton == null ? null : chat.quickChatButton.transform.Find("QuickChatIcon"), iconColor);
        SetIconColor(chat.openKeyboardButton == null ? null : chat.openKeyboardButton.transform.Find("OpenKeyboardIcon"), iconColor);
    }

    private static void ApplyBubbles(ChatController chat)
    {
        if (chat.chatBubblePool == null || chat.chatBubblePool.activeChildren == null) return;

        foreach (PoolableBehavior child in chat.chatBubblePool.activeChildren.ToArray())
        {
            if (child == null) continue;

            ApplyBubble(child.GetComponent<ChatBubble>());
        }
    }

    private static void SetIconColor(Transform iconTransform, Color color)
    {
        if (iconTransform == null) return;

        SpriteRenderer renderer = iconTransform.GetComponent<SpriteRenderer>();
        if (renderer == null) return;

        renderer.color = color;
    }
}
