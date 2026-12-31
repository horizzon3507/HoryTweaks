using System;

namespace HoryTweaks;

internal sealed record ChatCommand(string Name, string DescriptionKey, string Argument = null, bool Local = false)
{
    internal string Prompt { get; } = Argument == null ? Name : $"{Name} {{{Argument}}}";
    internal string Completion { get; } = Argument == null ? Name : Name + " ";

    internal static IReadOnlyList<ChatCommand> Help { get; private set; }
    internal static IReadOnlyList<ChatCommand> GuestHelp { get; private set; }
    private static ChatCommand[] parameterized;
    private static Dictionary<string, ChatCommand> guestPrefixes;
    private static readonly Dictionary<string, ChatCommand> Prefixes = BuildIndex();

    private static Dictionary<string, ChatCommand> BuildIndex()
    {
        ChatCommand[] commands =
        [
            new("/help", "helpDesc", Local: true),
            new("/sns", "snsDesc"),
            new("/shiftandseek", "snsDesc"),
            new("/sns2", "snsTwoDesc"),
            new("/0kc", "0kcDesc"),
            new("/0killcooldown", "0kcDesc"),
            new("/sr", "SrDesc"),
            new("/speedrun", "SrDesc"),
            new("/pns", "pnsDesc"),
            new("/poofandseek", "pnsDesc"),
            new("/eg", "egDesc"),
            new("/endgame", "egDesc"),
            new("/em", "emDesc"),
            new("/endmeeting", "emDesc"),
            new("/forceskip", "forceSkipDesc", "true/false"),
            new("/ht", "htDesc"),
            new("/socials", "htDesc"),
            new("/s", "sDesc"),
            new("/start", "sDesc"),
            new("/r", "rDesc"),
            new("/roles", "rolesDesc"),
            new("/kick", "kickDesc", "name"),
            new("/ckick", "ckickDesc", "color"),
            new("/ban", "banDesc", "name"),
            new("/cban", "cbanDesc", "color"),
            new("/dump", "dumpDesc", Local: true),
            new("/col", "colDesc", "color"),
            new("/color", "colDesc", "color"),
            new("/colour", "colDesc", "color"),
            new("/colorall", "colorAllDesc", "color"),
            new("/name", "nameDesc", "name"),
            new("/reload", "reloadDesc", Local: true),
            new("/vip", "vipDesc", "name"),
            new("/moderator", "moderatorDesc", "name"),
            new("/admin", "adminDesc", "name"),
            new("/removevip", "cremoveVipDesc", "name"),
            new("/removemoderator", "removeModeratorDesc", "name"),
            new("/removeadmin", "removeAdminDesc", "name"),
            new("/player", "playerDesc", "name", Local: true),
            new("/history", "historyDesc", Local: true),
            new("/summary", "summaryDesc", Local: true),
            new("/lastgame", "lastgameDesc"),
            new("/t", "templateDesc", "template"),
            new("/seeker", "seekerDesc", "name"),
            new("/seekers", "seekersDesc"),
            new("/clearseeker", "clearSeekerDesc"),
            new("/mapvote", "mapVoteDesc"),
            new("/gmvote", "modeVoteDesc"),
            new("/vote", "voteDesc", "letter"),
            new("/private", "privateDesc"),
            new("/public", "publicDesc"),
            new("/l", "lastgameDesc"),
            new("/clearseekers", "clearSeekerDesc"),
            new("/shiftandseek2", "snsTwoDesc")
        ];
        parameterized = commands.Where(c => c.Argument != null).ToArray();
        Help = commands.GroupBy(c => c.Name == "/roles" ? "rDesc" : c.DescriptionKey)
            .Select(group => new ChatCommand(string.Join(", ", group.Select(c => c.Name)), group.Key, group.First().Argument, group.First().Local))
            .ToArray();
        GuestHelp = Help.Where(c => c.Local).ToArray();
        guestPrefixes = Index(commands.Where(c => c.Local).ToArray());
        return Index(commands);
    }

    private static Dictionary<string, ChatCommand> Index(ChatCommand[] commands)
    {
        var index = new Dictionary<string, ChatCommand>(StringComparer.OrdinalIgnoreCase);
        foreach (var command in commands) index.Add(command.Name, command);
        foreach (var command in commands)
            for (int i = 1; i < command.Name.Length; i++)
                index.TryAdd(command.Name[..i], command);
        return index;
    }

    internal static bool TryPage(string text, out string command, out int page)
    {
        command = null;
        page = 1;
        if (text.Length < 5 || text[0] != '/') return false;
        int space = text.IndexOf(' ');
        var verb = space < 0 ? text.AsSpan() : text.AsSpan(0, space);
        if (verb.Equals("/history", StringComparison.OrdinalIgnoreCase)) command = "/history";
        else if (verb.Equals("/summary", StringComparison.OrdinalIgnoreCase)) command = "/summary";
        else if (verb.Equals("/help", StringComparison.OrdinalIgnoreCase)) command = "/help";
        else return false;
        if (space >= 0 && int.TryParse(text.AsSpan(space + 1), out int value) && value > 0) page = value;
        return true;
    }

    // Returns an empty argument for a bare verb, null for any other command.
    internal static string ArgumentOf(string verb, string text)
    {
        if (!text.StartsWith(verb, StringComparison.OrdinalIgnoreCase)) return null;
        if (text.Length == verb.Length) return "";
        return text[verb.Length] == ' ' ? text[(verb.Length + 1)..].Trim() : null;
    }

    internal static string ColorArgument(string text)
    {
        int space = text.IndexOf(' ');
        return space is 4 or 6 or 7 && text.AsSpan(0, space) is "/col" or "/color" or "/colour"
            ? text[(space + 1)..].Trim() : null;
    }

    internal static string RequestedName(string message) =>
        ArgumentOf("/name", message) ?? ArgumentOf("/cmd name", message);

    internal static ChatCommand Match(string input, out ReadOnlySpan<char> argument, bool guest = false)
    {
        argument = default;
        if (string.IsNullOrEmpty(input) || input[0] != '/') return null;
        int space = input.IndexOf(' ');
        if (space < 0) return (guest ? guestPrefixes : Prefixes).GetValueOrDefault(input);
        var verb = input.AsSpan(0, space);
        foreach (var command in parameterized)
        {
            if (guest && !command.Local) continue;
            if (!verb.Equals(command.Name, StringComparison.OrdinalIgnoreCase)) continue;
            var value = input.AsSpan(space + 1);
            if (value.IndexOfAny('\r', '\n') >= 0) return null;
            argument = value.TrimStart();
            return command;
        }
        return null;
    }

    internal static string Best(ReadOnlySpan<char> prefix, string current, string candidate) =>
        !string.IsNullOrEmpty(candidate) && candidate.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && (current == null || StringComparer.OrdinalIgnoreCase.Compare(candidate, current) < 0)
            ? candidate : current;
}
