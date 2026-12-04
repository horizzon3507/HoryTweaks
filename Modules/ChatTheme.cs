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

    public static bool Enabled => Main.DarkTheme.Value;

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
}
