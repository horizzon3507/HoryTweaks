using System.Text;

namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Builds the YouTube chapter list of a recorded match: one chapter per dramatic beat (kills,
/// meetings, ejections, countdown-critical sabotages and the end of the match), merging beats
/// that land less than ten seconds apart because consecutive YouTube chapters any closer would
/// be unclickable anyway. Never throws on malformed input and never drops the list for being
/// short — the caller is told separately whether YouTube's three-chapter minimum is met.
/// </summary>
internal static class ChapterAnalysis
{
    /// <summary>
    /// Gap in milliseconds below which two consecutive beats fuse into the same chapter.
    /// Strictly less: beats exactly ten seconds apart stay separate.
    /// </summary>
    internal const int MergeWindowMs = 10_000;

    /// <summary>Chapter count YouTube requires before it renders chapters at all.</summary>
    internal const int YouTubeMinimumChapters = 3;

    /// <summary>
    /// Builds the chapter list in time order. <paramref name="meetsYouTubeMinimum"/> reports
    /// whether at least <see cref="YouTubeMinimumChapters"/> chapters resulted; shorter lists are
    /// still returned in full, because a two-chapter match paste is still better than none and
    /// the decision to bother is the user's.
    /// </summary>
    internal static IReadOnlyList<Chapter> Build(MatchRecord record, bool anonymizeNames, out bool meetsYouTubeMinimum)
    {
        ArgumentNullException.ThrowIfNull(record);

        var name = MarkText.NameResolver(record, anonymizeNames);

        // Every beat is (time, title) in scan order; the end of the match joins as a final beat
        // even in an eventless recording, because the outcome is the one thing every viewer
        // scrubs for, and the merge pass below absorbs it when the action ran to the wire.
        var beats = new List<(int TimeMs, string Title)>();
        foreach (var matchEvent in record.Events)
        {
            switch (matchEvent.Kind)
            {
                case MatchEventKind.Kill:
                    beats.Add((matchEvent.TimeMs, MarkText.Kill(name, matchEvent.Actor, matchEvent.Target)));
                    break;

                case MatchEventKind.BodyReport:
                    beats.Add((matchEvent.TimeMs, MarkText.BodyReport(name, matchEvent.Actor, matchEvent.Target)));
                    break;

                case MatchEventKind.EmergencyMeeting:
                    beats.Add((matchEvent.TimeMs, MarkText.EmergencyMeeting(name, matchEvent.Actor)));
                    break;

                case MatchEventKind.Ejected:
                    beats.Add((matchEvent.TimeMs, MarkText.Ejected(name, matchEvent.Target)));
                    break;

                case MatchEventKind.SabotageStart:
                    if (HighlightSabotage.IsCritical(matchEvent.Value))
                        beats.Add((matchEvent.TimeMs, MarkText.SabotageStart(matchEvent.Value)));

                    break;
            }
        }

        if (record.DurationMs > 0)
            beats.Add((record.DurationMs, "Fim da partida"));

        // OrderBy is a stable sort: equal-time beats keep scan order, so they read in the order
        // the match produced them. List.Sort would not guarantee it.
        var chapters = new List<Chapter>();
        string? pendingTitle = null;
        int pendingStartMs = 0;
        int previousBeatMs = 0;
        int extraBeats = 0;

        foreach (var beat in beats.OrderBy(static beat => beat.TimeMs))
        {
            // Chained merging: each beat is compared to the one just before it, not to the
            // chapter's first beat, because continuous action is one scene even when it spans
            // several windows end to end.
            if (pendingTitle != null && beat.TimeMs - previousBeatMs < MergeWindowMs)
            {
                extraBeats++;
            }
            else
            {
                FlushChapter(chapters, pendingTitle, pendingStartMs, extraBeats);
                pendingTitle = beat.Title;
                pendingStartMs = beat.TimeMs;
                extraBeats = 0;
            }

            previousBeatMs = beat.TimeMs;
        }

        FlushChapter(chapters, pendingTitle, pendingStartMs, extraBeats);

        meetsYouTubeMinimum = chapters.Count >= YouTubeMinimumChapters;
        return chapters;
    }

    /// <summary>
    /// Formats chapters as paste-ready YouTube description lines, one "mm:ss Título" per line with
    /// no trailing newline. YouTube rejects chapter lists whose first timestamp is not zero, so the
    /// first chapter is always rendered as 00:00 while keeping its real title — the viewer reads
    /// the opening minutes as the first beat's lead-in rather than as a nameless gap. Minutes are
    /// not capped at 59, matching the in-game history clock; matches can run to an hour and
    /// YouTube parses two-component timestamps with large minute values correctly.
    /// </summary>
    internal static string FormatChapters(IReadOnlyList<Chapter> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        var builder = new StringBuilder();
        for (int i = 0; i < chapters.Count; i++)
        {
            if (i > 0)
                builder.Append('\n');

            int timeMs = i == 0 ? 0 : Math.Max(chapters[i].StartMs, 0);
            int seconds = timeMs / 1000;
            builder.Append(seconds / 60);
            builder.Append(':');
            builder.Append((seconds % 60).ToString("D2"));
            builder.Append(' ');
            builder.Append(chapters[i].Title);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Emits one merged chapter. The title stays the first beat's own — it is the moment the scene
    /// starts with — plus a compact "(+N)" when more beats fused in, because a bare first title
    /// would hide a multi-kill or the pile-up the chapter actually covers.
    /// </summary>
    private static void FlushChapter(List<Chapter> chapters, string? pendingTitle, int startMs, int extraBeats)
    {
        if (pendingTitle == null)
            return;

        chapters.Add(new Chapter(startMs, extraBeats > 0 ? $"{pendingTitle} (+{extraBeats})" : pendingTitle));
    }
}
