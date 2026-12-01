using System.Text;

namespace HoryTweaks.Core.MatchHistory.Share;

/// <summary>
/// Produces privacy-filtered copies of a recorded match for sharing. The input record is never
/// mutated: every output is either the original immutable instance (nothing requested) or a new
/// record built with <c>with</c> expressions, so the studio can keep showing the original while a
/// share file is written from the filtered copy.
/// </summary>
internal static class MatchAnonymizer
{
    /// <summary>
    /// Returns a copy of <paramref name="record"/> filtered according to the privacy options.
    /// When <paramref name="hideNames"/> is set, player names become "Player N" numbered in ascending
    /// <see cref="MatchPlayer.Id"/> order — deterministic so two shares of the same match agree with
    /// each other —, mentions of the exact names inside event text are rewritten to the same labels,
    /// and nameplates are stripped because a rare plate identifies a player as surely as their name.
    /// When <paramref name="hideChat"/> is set, every chat message event is removed; a message with
    /// names already inside it is beyond repair, so the only safe chat is no chat.
    /// When neither option is set the original instance is returned unchanged; records are immutable,
    /// so sharing the reference carries no aliasing risk.
    /// </summary>
    internal static MatchRecord Anonymize(MatchRecord record, bool hideNames, bool hideChat)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (!hideNames && !hideChat)
            return record;

        IReadOnlyList<MatchPlayer> players = record.Players;
        List<(string Name, string Replacement)>? mentions = null;

        if (hideNames)
        {
            // Numbering is assigned in ascending id order, never in list order: the same match
            // must anonymize identically no matter how the player list happens to be sorted.
            var ordered = record.Players.OrderBy(player => player.Id).ToList();
            var replacementById = new Dictionary<byte, string>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
                replacementById[ordered[i].Id] = "Player " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

            players = [.. record.Players.Select(player => player with
            {
                Name = replacementById[player.Id],
                NamePlateId = ""
            })];

            // Duplicate names collapse to the lowest-id replacement because a mention cannot
            // tell the two players apart anyway. Matching order does not matter here:
            // ReplaceMentions always prefers the longest match at each position.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            mentions = [];
            foreach (var player in ordered)
            {
                if (player.Name.Length == 0 || !seen.Add(player.Name))
                    continue;

                mentions.Add((player.Name, replacementById[player.Id]));
            }
        }

        var events = new List<MatchEvent>(record.Events.Count);
        foreach (var matchEvent in record.Events)
        {
            if (hideChat && matchEvent.Kind == MatchEventKind.ChatMessage)
                continue;

            // Text payloads other than chat do not exist today, but the replacement runs on any
            // text-bearing event so a future text kind cannot leak names by accident.
            if (mentions != null && matchEvent.Text != null)
            {
                string replaced = ReplaceMentions(matchEvent.Text, mentions);
                events.Add(replaced == matchEvent.Text ? matchEvent : matchEvent with { Text = replaced });
            }
            else
            {
                events.Add(matchEvent);
            }
        }

        return record with { Players = players, Events = events };
    }

    /// <summary>
    /// Replaces exact whole-word mentions of player names in free text. A mention only counts at a
    /// word boundary — a letter, digit or underscore on either side means the name merely overlaps a
    /// longer word ("Ana" inside "Anabela" is not a mention of Ana) — because chat is full of
    /// accidental substrings and a partial replacement both corrupts the message and leaks the rest
    /// of the name. Matching is ordinal and case-sensitive: lowercasing a mention is how a writer
    /// talks about a person, but it is also how unrelated common nouns would get rewritten.
    /// Implemented as a single left-to-right scan rather than regex so names containing regex
    /// metacharacters need no escaping and replacement output is never rescanned.
    /// </summary>
    internal static string ReplaceMentions(string text, IReadOnlyList<(string Name, string Replacement)> entries)
    {
        if (text.Length == 0 || entries.Count == 0)
            return text;

        StringBuilder? builder = null;
        int copied = 0;
        int i = 0;
        while (i < text.Length)
        {
            bool boundaryBefore = i == 0 || !IsWordChar(text[i - 1]);
            int matchedLength = 0;
            string? replacement = null;

            if (boundaryBefore)
            {
                // Every entry is tried and the longest match wins, so the result does not depend
                // on the ordering of the input list: when "Ana" and "Anabela" both match at the
                // same position, only the longest one can be the real mention.
                foreach (var (name, entryReplacement) in entries)
                {
                    if (name.Length <= matchedLength || i + name.Length > text.Length)
                        continue;

                    if (!text.AsSpan(i, name.Length).Equals(name, StringComparison.Ordinal))
                        continue;

                    int end = i + name.Length;
                    if (end < text.Length && IsWordChar(text[end]))
                        continue;

                    matchedLength = name.Length;
                    replacement = entryReplacement;
                }
            }

            if (replacement == null)
            {
                i++;
                continue;
            }

            builder ??= new StringBuilder(text.Length);
            builder.Append(text, copied, i - copied);
            builder.Append(replacement);
            i += matchedLength;
            copied = i;
        }

        if (builder == null)
            return text;

        builder.Append(text, copied, text.Length - copied);
        return builder.ToString();
    }

    /// <summary>
    /// Word characters as regular expressions define them: letters, digits and underscore.
    /// Unicode-aware because both names and chat in this game are routinely accented.
    /// </summary>
    private static bool IsWordChar(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }
}
