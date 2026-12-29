using System;
using System.IO;
using System.Runtime.CompilerServices;
using LogLevel = BepInEx.Logging.LogLevel;

namespace HoryTweaks;

internal static class Logger
{
    private static readonly Dictionary<string, long> NextDetail = new();

    public static void SendInGame(string text)
    {
        if (HudManager.InstanceExists && HudManager.Instance.Notifier)
            HudManager.Instance.Notifier.AddDisconnectMessage(LocalPages.Plain(text));
    }

    private static void Write(LogLevel level, string text, string tag, bool escape = true,
        string file = "", int line = 0, string member = "")
    {
        string source = "";
        if (level is LogLevel.Error or LogLevel.Warning && Environment.TickCount64 >= NextDetail.GetValueOrDefault(tag))
        {
            source = $"[{Path.GetFileNameWithoutExtension(file)}.{member}({Path.GetFileName(file)}:{line})]";
            NextDetail[tag] = Environment.TickCount64 + 3000;
        }
        if (escape) text = text.Replace("\r", "\\r").Replace("\n", "\\n");
        Main.Logger.Log(level, $"[{DateTime.Now:HH:mm:ss}]{source}[{tag}]{text}");
    }

    public static void Info(string text, string tag) => Write(LogLevel.Info, text, tag);
    public static void Msg(string text, string tag) => Write(LogLevel.Message, text, tag);

    public static void Warn(string text, string tag, [CallerLineNumber] int line = 0,
        [CallerFilePath] string file = "", [CallerMemberName] string member = "") =>
        Write(LogLevel.Warning, text, tag, true, file, line, member);

    public static void Error(string text, string tag, bool escape = true, [CallerLineNumber] int line = 0,
        [CallerFilePath] string file = "", [CallerMemberName] string member = "") =>
        Write(LogLevel.Error, text, tag, escape, file, line, member);

    public static void Exception(Exception ex, string tag, [CallerLineNumber] int line = 0,
        [CallerFilePath] string file = "", [CallerMemberName] string member = "") =>
        Write(LogLevel.Error, ex.ToString(), tag, false, file, line, member);
}
