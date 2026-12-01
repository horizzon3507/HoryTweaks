using System.Globalization;
using System.Text;

namespace HoryTweaks.Core.Video;

/// <summary>
/// One caption source line: an event or chat message at <see cref="TimeMs"/> (relative to the
/// replay timeline start) whose text should be readable while the corresponding frames play.
/// </summary>
internal sealed record EditorCaption(int TimeMs, string Text);

/// <summary>
/// Generates <c>legendas.srt</c> for the editor package. SRT has no styling, no overlapping cues
/// in practice (players and CapCut render later cues on top of earlier ones, producing flicker),
/// and no native duration — so this writer enforces three rules:
/// <list type="bullet">
/// <item>Cues are sorted by time and numbered sequentially from 1, whatever order the event log
/// arrived in.</item>
/// <item>Each cue displays for a fixed 3 seconds, except that it must end where the next cue
/// begins — never overlapping it.</item>
/// <item>Events sharing the exact same timestamp merge into one multi-line cue. Without merging,
/// the first of the pair would shorten to a zero-length cue: invisible in every player, rejected
/// by strict parsers, and silently losing whichever event text came first.</item>
/// </list>
/// Line endings are CRLF because the target audience imports these files into Windows editors,
/// and CRLF is the one choice every parser in that world accepts without debate.
/// </summary>
internal static class EditorSrt
{
    /// <summary>Default per-cue display time — long enough to read a chat line, short enough to not pile up.</summary>
    internal const int DefaultDurationMs = 3000;

    /// <summary>
    /// Builds the SRT document for the given captions. Blank or whitespace-only texts are dropped:
    /// an empty cue renders as a flash of nothing and only exists to confuse the numbering.
    /// Negative times clamp to zero — events before the export window start still carry information
    /// worth showing in its first frames.
    /// </summary>
    internal static string Build(IEnumerable<EditorCaption> captions, int durationMs = DefaultDurationMs)
    {
        if (captions == null)
            throw new ArgumentNullException(nameof(captions));
        if (durationMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(durationMs), "Caption duration must be positive.");

        var sorted = captions
            .Where(c => c != null && !string.IsNullOrWhiteSpace(c.Text))
            .Select(c => new EditorCaption(Math.Max(0, c.TimeMs), c.Text.Replace("\r", "").TrimEnd()))
            .OrderBy(c => c.TimeMs) // OrderBy is stable: same-timestamp events keep log order.
            .ToList();

        // Distinct cue start times, each holding one or more text lines.
        var cueStarts = new List<int>();
        var cueLines = new List<List<string>>();
        foreach (EditorCaption caption in sorted)
        {
            if (cueStarts.Count > 0 && cueStarts[^1] == caption.TimeMs)
            {
                cueLines[^1].Add(caption.Text);
            }
            else
            {
                cueStarts.Add(caption.TimeMs);
                cueLines.Add(new List<string> { caption.Text });
            }
        }

        var sb = new StringBuilder();
        for (int i = 0; i < cueStarts.Count; i++)
        {
            int start = cueStarts[i];
            int end = start + durationMs;
            if (i + 1 < cueStarts.Count && cueStarts[i + 1] < end)
                end = cueStarts[i + 1];

            sb.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append(FormatTimestamp(start)).Append(" --> ").Append(FormatTimestamp(end)).Append("\r\n");
            foreach (string line in cueLines[i])
                sb.Append(line).Append("\r\n");
            sb.Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>
    /// <c>HH:MM:SS,mmm</c> with the comma decimal separator the SRT format mandates (a period is
    /// the most common hand-rolled-SRT bug and makes strict parsers drop the cue). Hours may grow
    /// past 99 for very long timelines; players accept that, while wrapping at 100 would corrupt
    /// the timeline outright.
    /// </summary>
    internal static string FormatTimestamp(int totalMs)
    {
        int hours = totalMs / 3_600_000;
        int minutes = totalMs / 60_000 % 60;
        int seconds = totalMs / 1000 % 60;
        int millis = totalMs % 1000;
        return string.Create(CultureInfo.InvariantCulture,
            $"{hours:00}:{minutes:00}:{seconds:00},{millis:000}");
    }
}
