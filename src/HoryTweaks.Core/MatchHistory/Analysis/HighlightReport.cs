namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// The editorial verdict on whether a recorded match is worth publishing as video.
/// </summary>
internal enum HighlightVerdict
{
    /// <summary>Too little happened; not worth editing at all.</summary>
    NothingWorth,

    /// <summary>There is at least one clip-worthy moment, but the match as a whole drags. Cut a short.</summary>
    ShortClip,

    /// <summary>Sustained action throughout, worth publishing full-length, but no single peak moment for a short.</summary>
    LongVideo,

    /// <summary>Both a full-length video and at least one strong short come out of this match.</summary>
    BothGood
}

/// <summary>
/// One video-worthy stretch of the match: a window around one or more clustered highlight moments,
/// clamped to the match duration. Windows never overlap — colliding windows are merged during
/// construction and their scores added.
/// </summary>
/// <param name="StartMs">Window start relative to the start of recording, never negative.</param>
/// <param name="EndMs">Window end relative to the start of recording, never past the match duration.</param>
/// <param name="Label">
/// Machine-friendly English classification of the dominant content:
/// <c>"death-short"</c> (kill-driven), <c>"report-reaction"</c> (report/meeting-driven),
/// <c>"final-stretch"</c> (a kill in the last 20% of the match), <c>"ejection"</c> or
/// <c>"critical-sabotage"</c>.
/// </param>
/// <param name="Score">Sum of the weights of every highlight moment inside the window, before the match-score cap.</param>
internal sealed record HighlightSegment(int StartMs, int EndMs, string Label, double Score);

/// <summary>
/// The editorial summary of one recorded match.
/// </summary>
/// <param name="Score">Overall highlight score from 0 to 10 with one decimal place. Linear in the
/// underlying drama points and capped, so a 10 is an exceptional match rather than a merely good one.</param>
/// <param name="Verdict">What the match is worth as video, derived from <see cref="Score"/> and the best segment.</param>
/// <param name="BestSegments">Strongest windows of the match, best first (ties broken by earlier start). At most
/// <see cref="HighlightAnalysis.MaxSegments"/> entries; empty when nothing scored.</param>
internal sealed record HighlightReport(double Score, HighlightVerdict Verdict, IReadOnlyList<HighlightSegment> BestSegments);
