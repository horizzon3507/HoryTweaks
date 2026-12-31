using System;
using System.Text;

namespace HoryTweaks;

// Pure text only. Keep Unity objects out of the room archive.
internal static class LocalPages
{
    internal static string Duration(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    internal static string Plain(string value) => (value ?? "").Replace('<', '‹').Replace('>', '›');

    internal static string Paste(string current, string clipboard, int limit)
    {
        if (string.IsNullOrEmpty(clipboard)) return current;
        if (limit <= 0) return current + clipboard;
        int available = limit - current.Length;
        if (available <= 0) return current;
        if (clipboard.Length <= available) return current + clipboard;
        if (char.IsSurrogatePair(clipboard, available - 1)) available--;
        return string.Concat(current.AsSpan(), clipboard.AsSpan(0, available));
    }

    internal static string Hint(string input, ChatCommand command, string suggestion)
    {
        if (input.Contains('\n') || input.Contains('\r')) return "";
        string completion = suggestion ?? command.Prompt;
        var typed = input.AsSpan();
        var candidate = completion.AsSpan();
        if (typed.Length >= command.Completion.Length && command.Argument != null &&
            typed.StartsWith(command.Completion, StringComparison.OrdinalIgnoreCase) &&
            candidate.StartsWith(command.Completion, StringComparison.OrdinalIgnoreCase))
        {
            typed = typed[command.Completion.Length..].TrimStart();
            candidate = candidate[command.Completion.Length..];
        }
        string suffix = candidate.Length > typed.Length && candidate.StartsWith(typed, StringComparison.OrdinalIgnoreCase)
            ? candidate[typed.Length..].ToString()
            : "   " + Translator.Get(command.DescriptionKey);
        return $"<color=#00000000>{Plain(input)}</color>{Plain(suffix).ReplaceLineEndings(" ")}";
    }

    private static StringBuilder Header(string title, int page, int pages, int rows) =>
        new StringBuilder(32 + 64 * Math.Min(rows, 8)).Append($"<b>{title}</b>   {page}/{pages}");

    internal static string Help(int requested, bool guest = false)
    {
        const int size = 5;
        var commands = guest ? ChatCommand.GuestHelp : ChatCommand.Help;
        int pages = (commands.Count + size - 1) / size;
        int page = Math.Clamp(requested, 1, pages);
        var result = Header("/help", page, pages, size);
        for (int i = (page - 1) * size; i < Math.Min(page * size, commands.Count); i++)
        {
            var command = commands[i];
            result.Append("\n<b>").Append(command.Prompt);
            if (command.Name is "/help" or "/history" or "/summary") result.Append(" [n]");
            result.Append("</b>  ").Append(Translator.Get(command.DescriptionKey));
        }
        if (page < pages) result.Append("\n→ /help ").Append(page + 1);
        return result.ToString();
    }

    internal static string Render(string title, IReadOnlyList<string> lines, int page, int size, bool newestFirst) =>
        Render(title, lines, page, size, newestFirst, static (output, line) => output.Append(line));

    internal static string Render<T>(string title, IReadOnlyList<T> lines, int page, int size, bool newestFirst,
        Action<StringBuilder, T> append)
    {
        if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        int pages = Math.Max(0, lines.Count - 1) / size + 1;
        page = Math.Clamp(page, 1, pages);
        int end = newestFirst ? lines.Count - (page - 1) * size : page == pages ? lines.Count : page * size;
        int start = newestFirst ? Math.Max(0, end - size) : (page - 1) * size;
        var result = Header(title, page, pages, end - start);
        for (int i = start; i < end; i++) append(result.Append('\n'), lines[i]);
        return result.ToString();
    }
}

internal readonly record struct ChatLine(DateTime Time, string Name, string Text)
{
    internal static void Append(StringBuilder output, ChatLine line) =>
        output.Append($"<color=#84B6E5>{line.Time:HH:mm}</color> {LocalPages.Plain(line.Name)}  {LocalPages.Plain(line.Text)}");
}

internal sealed class SentHistory
{
    private readonly List<string> messages = new();
    private int cursor;
    private string draft;

    internal void Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (messages.Count == 0 || messages[^1] != text) messages.Add(text);
        cursor = messages.Count;
        draft = null;
    }

    internal string Move(bool older, string current)
    {
        if (older ? cursor == 0 : cursor == messages.Count) return current;
        if (cursor == messages.Count) draft = current;
        cursor += older ? -1 : 1;
        return cursor == messages.Count ? draft : messages[cursor];
    }
}
