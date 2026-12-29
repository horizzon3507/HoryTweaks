using UnityEngine;

namespace HoryTweaks;

internal static class ChatTheme
{
    private static bool Enabled => Main.ChatDarkMode.Value;
    private static Color32 Background => Enabled ? new Color32(40, 40, 40, 255) : new Color32(255, 255, 255, 255);
    private static Color Text => Enabled ? Color.white : Color.black;
    private static Color Hover => Enabled ? new Color32(64, 64, 64, 255) : Color.green;

    internal static void ApplyToHud()
    {
        if (!HudManager.InstanceExists || !HudManager.Instance) return;
        var chat = HudManager.Instance.Chat;
        if (!chat) return;
        Apply(chat);

        var pool = chat.chatBubblePool;
        var bubbles = pool ? pool.activeChildren : null;
        if (bubbles == null) return;
        foreach (var child in bubbles)
            if (child) ApplyBubble(child.TryCast<ChatBubble>() ?? child.GetComponent<ChatBubble>());
    }

    internal static void Apply(ChatController chat)
    {
        if (!chat) return;
        ApplyInput(chat);
        var quick = chat.quickChatField;
        if (quick && quick.background && quick.text)
        {
            quick.background.color = Background;
            quick.text.color = Text;
        }

        var iconColor = Enabled ? Color.gray : Color.white;
        var quickButton = chat.quickChatButton;
        var keyboard = chat.openKeyboardButton;
        if (quickButton) SetIconColor(quickButton.transform.Find("QuickChatIcon"), iconColor);
        if (keyboard) SetIconColor(keyboard.transform.Find("OpenKeyboardIcon"), iconColor);
    }

    internal static void ApplyInput(ChatController chat)
    {
        var field = chat ? chat.freeChatField : null;
        if (!field || !field.background) return;
        var box = field.textArea;
        if (!box || !box.outputText) return;
        field.background.color = Background;
        box.outputText.color = Text;
        // The game repaints the field from these colors whenever the pointer enters or leaves it.
        if (field.background.TryGetComponent<ButtonRolloverHandler>(out var rollover))
        {
            rollover.OutColor = Background;
            rollover.OverColor = Hover;
        }
    }

    internal static void ApplyBubble(ChatBubble bubble)
    {
        if (!bubble) return;
        var text = bubble.TextArea;
        var background = bubble.Background;
        if (!text || !background) return;
        bool dark = Enabled;
        float shade = dark ? 0.15f : 1f;
        text.color = dark ? Color.white : new Color(0.15f, 0.15f, 0.15f, 1f);
        background.color = new Color(shade, shade, shade, background.color.a);
    }

    private static void SetIconColor(Transform icon, Color color)
    {
        if (icon && icon.TryGetComponent<SpriteRenderer>(out var renderer)) renderer.color = color;
    }
}
