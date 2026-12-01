using System.Globalization;
using System.Text;

namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Extracts the editor mark list of a recorded match: one line per main event — kills, body
/// reports, emergency meetings, ejections and sabotage starts and fixes — each pinned to both the
/// match clock and the real-world clock. Pasting the list next to a video timeline is how the
/// editor finds every dramatic beat without scrubbing. Venting, voting, chat and the rest of the
/// mechanical noise are deliberately absent: marks exist to locate scenes, not to reconstruct
/// the match.
/// </summary>
internal static class MarkAnalysis
{
    /// <summary>
    /// Builds the mark list in event order. Names are the recorded ones — marks are a personal
    /// editing aid and never leave the machine on their own; anonymized output is the chapter
    /// list's job. Events of kinds outside the editorial set are skipped, and the match end is
    /// not a mark: the format pins events, not durations.
    /// </summary>
    internal static IReadOnlyList<Mark> Build(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var name = MarkText.NameResolver(record, anonymize: false);

        var marks = new List<Mark>();
        foreach (var matchEvent in record.Events)
        {
            string? text = matchEvent.Kind switch
            {
                MatchEventKind.Kill => MarkText.Kill(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.BodyReport => MarkText.BodyReport(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.EmergencyMeeting => MarkText.EmergencyMeeting(name, matchEvent.Actor),
                MatchEventKind.Ejected => MarkText.Ejected(name, matchEvent.Target),
                MatchEventKind.SabotageStart => MarkText.SabotageStart(matchEvent.Value),
                MatchEventKind.SabotageEnd => MarkText.SabotageEnd(matchEvent.Value),
                _ => null
            };

            if (text == null)
                continue;

            marks.Add(new Mark(matchEvent.TimeMs, record.StartedUtc.AddMilliseconds(matchEvent.TimeMs), text));
        }

        return marks;
    }

    /// <summary>
    /// Formats marks as paste-ready lines: "mm:ss · HH:mm:ss · texto", one per line with no
    /// trailing newline. The match clock follows the same uncapped-minutes convention as the
    /// chapter list. The wall clock renders whatever time the mark carries — marks built by
    /// <see cref="Build"/> are in UTC, so callers targeting an editor whose recordings stamp
    /// local time (OBS file names do) should convert with <c>ToLocalTime</c> before formatting;
    /// baking either choice into the format would be wrong for half its users.
    /// </summary>
    internal static string FormatMarks(IReadOnlyList<Mark> marks)
    {
        ArgumentNullException.ThrowIfNull(marks);

        var builder = new StringBuilder();
        for (int i = 0; i < marks.Count; i++)
        {
            if (i > 0)
                builder.Append('\n');

            var mark = marks[i];
            int seconds = Math.Max(mark.TimeMs, 0) / 1000;
            builder.Append(seconds / 60);
            builder.Append(':');
            builder.Append((seconds % 60).ToString("D2"));
            builder.Append(" · ");
            // Invariant culture: in a plain custom format string the colon is the culture's time
            // separator, and a pasteable artifact must not depend on the user's locale.
            builder.Append(mark.WallClockUtc.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            builder.Append(" · ");
            builder.Append(mark.Text);
        }

        return builder.ToString();
    }
}
