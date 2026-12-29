using System;
using UnityEngine;
using TMPro;

namespace HoryTweaks;

[HarmonyPatch(typeof(TextBoxTMP), nameof(TextBoxTMP.SetText))]
internal static class CommandHelper
{
    private static TextMeshPro helper;
    private static TextBoxTMP owner;
    internal static bool IsChatTextArea(TextBoxTMP box)
    {
        if (!HudManager.InstanceExists || !HudManager.Instance) return false;
        var chat = HudManager.Instance.Chat;
        return chat && chat.freeChatField && box == chat.freeChatField.textArea;
    }

    private static string CompleteArgument(ChatCommand command, ReadOnlySpan<char> prefix)
    {
        string best = null;
        switch (command.Argument)
        {
            case "color":
                foreach (string color in PlayerColor.Names)
                    if (color.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return command.Completion + color;
                break;
            case "true/false":
                if ("true".AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) best = "true";
                else if ("false".AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) best = "false";
                break;
            case "template":
                foreach (var key in BanManager.Templates.Keys)
                    best = ChatCommand.Best(prefix, best, key);
                break;
            case "name":
                bool self = command.Name is "/player" or "/name" || command.Name == "/seeker" && !Main.GM.Value;
                if (command.Name == "/name") best = ChatCommand.Best(prefix, best, AmongUs.Data.DataManager.Player.Customization.Name);
                // An untouched /name offers the account's own name first, as the way back from a rename.
                if (prefix.IsEmpty && best != null) break;
                foreach (var player in PlayerControl.AllPlayerControls)
                {
                    if (!player || player.PlayerId >= 254 || player.AmOwner && !self) continue;
                    var data = player.Data;
                    if (data && !data.Disconnected) best = ChatCommand.Best(prefix, best, data.PlayerName);
                }
                break;
        }
        return best == null ? null : command.Completion + best;
    }

    internal static void TryAutocomplete(TextBoxTMP box)
    {
        if (!Input.GetKeyDown(KeyCode.Tab) || Main.DisableCommandHelper.Value || !IsChatTextArea(box)
            || !AmongUsClient.Instance) return;
        var input = box.text;
        var command = ChatCommand.Match(input, out var argument);
        if (command == null || !command.Local && !AmongUsClient.Instance.AmHost) return;
        string completion = input.Length <= command.Name.Length ? command.Completion : CompleteArgument(command, argument);
        if (completion != null && completion != input) box.SetText(completion);
    }

    internal static void Refresh()
    {
        if (owner) Postfix(owner);
    }

    [HarmonyPostfix]
    public static void Postfix(TextBoxTMP __instance)
    {
        var input = __instance.text;
        var command = ChatCommand.Match(input, out var argument);
        if (command == null || Main.DisableCommandHelper.Value || !AmongUsClient.Instance ||
            !command.Local && !AmongUsClient.Instance.AmHost || !IsChatTextArea(__instance))
        {
            if (helper && owner == __instance) helper.enabled = false;
            return;
        }

        if (!helper || owner != __instance)
        {
            var output = __instance.outputText;
            if (!output) return;
            if (helper) Object.Destroy(helper.gameObject);
            owner = __instance;
            helper = Object.Instantiate(output, output.transform.parent);
            helper.name = "HelperText";
            helper.color = new Color(0.7f, 0.7f, 0.7f, 0.7f);
            helper.transform.localPosition = output.transform.localPosition;
            helper.richText = true;
            helper.overrideColorTags = false;
            helper.enableWordWrapping = false;
            helper.enableAutoSizing = false;
            helper.overflowMode = TextOverflowModes.Truncate;
            helper.maxVisibleLines = 1;
        }

        string suggestion = input.Length <= command.Name.Length ? null : CompleteArgument(command, argument);
        string hint = LocalPages.Hint(input, command, suggestion);
        helper.text = hint;
        helper.enabled = hint.Length > 0;
    }
}
