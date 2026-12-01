namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Answers "does this match make a video?": scores the drama of a recorded match on a 0-10 scale,
/// classifies it as short-worthy and/or long-worthy, and extracts the strongest time windows as
/// navigable best segments. The heuristic is additive and deliberately transparent — every point
/// traces back to one recorded event, so a surprising score can be explained rather than trusted.
/// Malformed input never throws: unordered or out-of-range events simply score where they land.
/// </summary>
internal static class HighlightAnalysis
{
    /// <summary>Gap in milliseconds below which two consecutive kills chain into the same cluster.</summary>
    internal const int KillClusterWindowMs = 20_000;

    /// <summary>Share of the match after which action counts as the final stretch.</summary>
    internal const double FinalStretchRatio = 0.8;

    /// <summary>Points for one isolated kill.</summary>
    internal const double KillWeight = 0.4;

    /// <summary>
    /// Extra points per kill that belongs to a cluster of two or more. Clustered kills score 0.9
    /// each — a multi-kill is the single most clip-worthy moment a match produces, worth more
    /// than twice two independent deaths.
    /// </summary>
    internal const double KillClusterBonus = 0.5;

    /// <summary>Extra points per kill in the final stretch, on top of everything else: late deaths decide matches.</summary>
    internal const double FinalStretchKillBonus = 0.5;

    /// <summary>Points for one body report — the moment the table turns.</summary>
    internal const double ReportWeight = 0.3;

    /// <summary>Points for one emergency call. Buttons are cheap drama compared to a discovered body.</summary>
    internal const double EmergencyWeight = 0.15;

    /// <summary>Points for ejecting an innocent: the deception climax of a match.</summary>
    internal const double InnocentEjectionWeight = 0.8;

    /// <summary>Points for ejecting an impostor: justice is closure, not drama.</summary>
    internal const double ImpostorEjectionWeight = 0.3;

    /// <summary>Points for an ejection whose target's role cannot be confirmed (truncated or corrupt roster).</summary>
    internal const double UnknownEjectionWeight = 0.5;

    /// <summary>Points for starting a countdown-critical sabotage (reactor, O2 and kin).</summary>
    internal const double CriticalSabotageWeight = 0.5;

    /// <summary>Half-width of a segment window around a minor moment.</summary>
    internal const int SegmentHalfWidthShortMs = 15_000;

    /// <summary>Half-width of a segment window around a major moment, giving it room to breathe.</summary>
    internal const int SegmentHalfWidthLongMs = 30_000;

    /// <summary>Moment weight at or above which the window widens from short to long.</summary>
    internal const double LongWindowMinWeight = 0.8;

    /// <summary>Cap on returned segments; a highlight reel needs a handful of peaks, not a timeline dump.</summary>
    internal const int MaxSegments = 5;

    /// <summary>Match score below which nothing is worth editing.</summary>
    internal const double NothingWorthBelowScore = 2.0;

    /// <summary>Best-segment score at or above which a short can be cut around that peak.</summary>
    internal const double ShortWorthySegmentScore = 2.0;

    /// <summary>Match score at or above which the whole match sustains a full-length video.</summary>
    internal const double LongWorthyScore = 5.0;

    private enum MomentKind
    {
        Kill,
        Report,
        Emergency,
        Ejection,
        Sabotage
    }

    private readonly struct Moment(int timeMs, double weight, MomentKind kind)
    {
        internal int TimeMs { get; } = timeMs;

        internal double Weight { get; } = weight;

        internal MomentKind Kind { get; } = kind;
    }

    /// <summary>
    /// Scores the match and extracts its best segments.
    /// </summary>
    internal static HighlightReport Build(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var moments = CollectMoments(record);
        double raw = 0;
        foreach (var moment in moments)
            raw += moment.Weight;

        // Cap before rounding: a raw 9.97 rounds to the same 10.0 as a raw 12 either way.
        double score = Math.Round(Math.Min(10.0, raw), 1, MidpointRounding.AwayFromZero);

        var segments = BuildSegments(record, moments);
        var verdict = Classify(score, segments);
        return new HighlightReport(score, verdict, segments);
    }

    private static List<Moment> CollectMoments(MatchRecord record)
    {
        var moments = new List<Moment>();

        var impostorById = new Dictionary<byte, bool>(record.Players.Count);
        foreach (var player in record.Players)
            impostorById[player.Id] = player.IsImpostor;

        bool hasFinalStretch = record.DurationMs > 0;
        double finalStretchStart = record.DurationMs * FinalStretchRatio;

        // Kills cluster by chaining: consecutive deaths less than the cluster window apart share
        // one momentum even when the first and last exceed it, because a triple kill is one scene.
        var killTimes = new List<int>();
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind == MatchEventKind.Kill)
                killTimes.Add(matchEvent.TimeMs);
        }

        killTimes.Sort();
        for (int i = 0; i < killTimes.Count; i++)
        {
            int clusterSize = 1;
            while (i + clusterSize < killTimes.Count && killTimes[i + clusterSize] - killTimes[i + clusterSize - 1] <= KillClusterWindowMs)
                clusterSize++;

            bool clustered = clusterSize > 1;
            for (int j = i; j < i + clusterSize; j++)
            {
                double weight = KillWeight + (clustered ? KillClusterBonus : 0);
                if (hasFinalStretch && killTimes[j] >= finalStretchStart)
                    weight += FinalStretchKillBonus;

                moments.Add(new Moment(killTimes[j], weight, MomentKind.Kill));
            }

            i += clusterSize - 1;
        }

        foreach (var matchEvent in record.Events)
        {
            switch (matchEvent.Kind)
            {
                case MatchEventKind.BodyReport:
                    moments.Add(new Moment(matchEvent.TimeMs, ReportWeight, MomentKind.Report));
                    break;

                case MatchEventKind.EmergencyMeeting:
                    moments.Add(new Moment(matchEvent.TimeMs, EmergencyWeight, MomentKind.Emergency));
                    break;

                case MatchEventKind.Ejected:
                    double weight = UnknownEjectionWeight;
                    if (impostorById.TryGetValue(matchEvent.Target, out bool isImpostor))
                        weight = isImpostor ? ImpostorEjectionWeight : InnocentEjectionWeight;

                    moments.Add(new Moment(matchEvent.TimeMs, weight, MomentKind.Ejection));
                    break;

                case MatchEventKind.SabotageStart:
                    if (HighlightSabotage.IsCritical(matchEvent.Value))
                        moments.Add(new Moment(matchEvent.TimeMs, CriticalSabotageWeight, MomentKind.Sabotage));

                    break;
            }
        }

        return moments;
    }

    /// <summary>
    /// Turns moments into non-overlapping windows. Each moment seeds a window of ±15 s, widening
    /// to ±30 s when the moment is heavy enough to carry context; windows are clamped to the match
    /// and overlapping or touching pairs are merged, adding their scores. The result is sorted
    /// best-first because consumers navigate highlights by impact, not by clock.
    /// </summary>
    private static IReadOnlyList<HighlightSegment> BuildSegments(MatchRecord record, List<Moment> moments)
    {
        if (moments.Count == 0)
            return [];

        int duration = Math.Max(record.DurationMs, 0);

        var sorted = new List<Moment>(moments);
        sorted.Sort(static (a, b) => a.TimeMs.CompareTo(b.TimeMs));

        var windows = new List<Window>(sorted.Count);
        foreach (var moment in sorted)
        {
            int half = moment.Weight >= LongWindowMinWeight ? SegmentHalfWidthLongMs : SegmentHalfWidthShortMs;
            int start = Math.Clamp(moment.TimeMs - half, 0, duration);
            int end = Math.Clamp(moment.TimeMs + half, 0, duration);
            if (end <= start)
                continue;

            windows.Add(new Window(start, end));
        }

        if (windows.Count == 0)
            return [];

        windows.Sort(static (a, b) => a.StartMs.CompareTo(b.StartMs));

        var merged = new List<Window>(windows.Count);
        var current = windows[0];
        for (int i = 1; i < windows.Count; i++)
        {
            // Touching counts as colliding: two windows sharing an edge describe one continuous
            // stretch of action, and splitting it would produce two useless slivers.
            if (windows[i].StartMs <= current.EndMs)
            {
                current.EndMs = Math.Max(current.EndMs, windows[i].EndMs);
            }
            else
            {
                merged.Add(current);
                current = windows[i];
            }
        }

        merged.Add(current);

        var segments = new List<HighlightSegment>(merged.Count);
        foreach (var window in merged)
        {
            double windowScore = 0;
            bool finalStretchKill = false;
            var weights = new double[5];
            foreach (var moment in sorted)
            {
                if (moment.TimeMs < window.StartMs || moment.TimeMs > window.EndMs)
                    continue;

                windowScore += moment.Weight;
                weights[(int)moment.Kind] += moment.Weight;
                if (moment.Kind == MomentKind.Kill && record.DurationMs > 0 && moment.TimeMs >= record.DurationMs * FinalStretchRatio)
                    finalStretchKill = true;
            }

            segments.Add(new HighlightSegment(window.StartMs, window.EndMs, LabelOf(weights, finalStretchKill), windowScore));
        }

        segments.Sort(static (a, b) =>
        {
            int byScore = b.Score.CompareTo(a.Score);
            return byScore != 0 ? byScore : a.StartMs.CompareTo(b.StartMs);
        });

        if (segments.Count > MaxSegments)
            segments.RemoveRange(MaxSegments, segments.Count - MaxSegments);

        return segments;
    }

    /// <summary>
    /// Picks the machine-friendly label of a window. A final-stretch kill overrides everything —
    /// the endgame is what viewers scrub for — otherwise the heaviest category wins, with ties
    /// broken in editorial order: deaths, reports, ejections, emergencies, sabotage.
    /// </summary>
    private static string LabelOf(double[] weights, bool finalStretchKill)
    {
        if (finalStretchKill)
            return "final-stretch";

        int best = 0;
        for (int i = 1; i < weights.Length; i++)
        {
            if (weights[i] > weights[best])
                best = i;
        }

        return (MomentKind)best switch
        {
            MomentKind.Kill => "death-short",
            MomentKind.Report or MomentKind.Emergency => "report-reaction",
            MomentKind.Ejection => "ejection",
            _ => "critical-sabotage"
        };
    }

    private static HighlightVerdict Classify(double score, IReadOnlyList<HighlightSegment> segments)
    {
        if (segments.Count == 0 || score < NothingWorthBelowScore)
            return HighlightVerdict.NothingWorth;

        // Segments arrive best-first, so the head of the list is the peak of the match.
        bool shortWorthy = segments[0].Score >= ShortWorthySegmentScore;
        bool longWorthy = score >= LongWorthyScore;

        if (shortWorthy && longWorthy)
            return HighlightVerdict.BothGood;

        if (longWorthy)
            return HighlightVerdict.LongVideo;

        // A match that cleared the noise floor but peaked nowhere still compresses into a
        // compilation short; it is never full-length material below the long threshold.
        return HighlightVerdict.ShortClip;
    }

    /// <summary>Mutable window while merging; endpoints inclusive because moments are point events.</summary>
    private sealed class Window
    {
        internal Window(int startMs, int endMs)
        {
            StartMs = startMs;
            EndMs = endMs;
        }

        internal int StartMs { get; }

        internal int EndMs { get; set; }
    }
}
