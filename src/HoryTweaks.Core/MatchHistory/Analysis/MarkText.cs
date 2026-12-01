namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Brazilian Portuguese phrasing of the editorially relevant events, shared by the chapter
/// builder and the mark list so both outputs describe one match in one voice. The phrasing
/// follows the in-game history strings where they exist, shortened where a chapter title or
/// editor mark has no room for a full sentence.
/// </summary>
internal static class MarkText
{
    /// <summary>
    /// Builds a player-id-to-display-name resolver for one match. With <paramref name="anonymize"/>
    /// off, names are the recorded ones; with it on, players become "Jogador N" numbered 1-based in
    /// ascending id order — deterministic by id, so the same match anonymizes identically every
    /// time and across every output (chapters, marks, shares) of one export session. Ids that belong
    /// to no roster player (including <see cref="MatchIds.Unknown"/>) resolve to "???" in both modes:
    /// they carry no identity worth hiding.
    /// </summary>
    internal static Func<byte, string> NameResolver(MatchRecord record, bool anonymize)
    {
        var names = new Dictionary<byte, string>(record.Players.Count);
        if (anonymize)
        {
            var ids = new SortedSet<byte>();
            foreach (var player in record.Players)
                ids.Add(player.Id);

            int next = 1;
            foreach (byte id in ids)
                names[id] = $"Jogador {next++}";
        }
        else
        {
            foreach (var player in record.Players)
                names[player.Id] = player.Name;
        }

        return id => names.TryGetValue(id, out var name) ? name : "???";
    }

    /// <summary>
    /// The pt-BR description of one kill: "Ana matou Bruno".
    /// </summary>
    internal static string Kill(Func<byte, string> name, byte killer, byte victim) =>
        $"{name(killer)} matou {name(victim)}";

    /// <summary>
    /// The pt-BR description of one body report: "Ana reportou o corpo de Bruno".
    /// </summary>
    internal static string BodyReport(Func<byte, string> name, byte reporter, byte victim) =>
        $"{name(reporter)} reportou o corpo de {name(victim)}";

    /// <summary>
    /// The pt-BR description of one emergency call: "Reunião de emergência de Carlos".
    /// </summary>
    internal static string EmergencyMeeting(Func<byte, string> name, byte caller) =>
        $"Reunião de emergência de {name(caller)}";

    /// <summary>
    /// The pt-BR description of one ejection: "Bruno foi ejetado".
    /// </summary>
    internal static string Ejected(Func<byte, string> name, byte target) =>
        $"{name(target)} foi ejetado";

    /// <summary>
    /// The pt-BR description of a sabotage starting: "Sabotagem: Reator". Systems too unknown to
    /// name degrade to a bare "Sabotagem" rather than a fabricated label.
    /// </summary>
    internal static string SabotageStart(int systemTypeValue)
    {
        string? system = HighlightSabotage.DisplayNamePtBr(systemTypeValue);
        return system != null ? $"Sabotagem: {system}" : "Sabotagem";
    }

    /// <summary>
    /// The pt-BR description of a sabotage ending: "Reator restaurado". Unknown systems degrade
    /// to "Sabotagem encerrada", mirroring <see cref="SabotageStart"/>.
    /// </summary>
    internal static string SabotageEnd(int systemTypeValue)
    {
        string? system = HighlightSabotage.DisplayNamePtBr(systemTypeValue);
        return system != null ? $"{system} restaurado" : "Sabotagem encerrada";
    }
}
