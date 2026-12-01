using System.Text.RegularExpressions;

namespace HoryTweaks.Core.Video;

/// <summary>
/// Verdict of the clock alignment between an external recording and the recorded match.
/// </summary>
internal enum ObsAlignmentStatus
{
    /// <summary>The recording covers the whole match window within tolerance; overlay export can proceed.</summary>
    Aligned = 0,

    /// <summary>Recording and match do not overlap at all — compositing would produce a video with no overlay at all.</summary>
    NoOverlap = 1,

    /// <summary>
    /// The recording intersects the match but starts too late or ends too early. Export is possible
    /// with manual confirmation, but part of the match will be missing from the overlay.
    /// </summary>
    PartialCoverage = 2
}

/// <summary>
/// Result of aligning a match against an external recording.
/// <see cref="OffsetSeconds"/> is where the match starts on the recording's timeline: positive when
/// the recording started first (the normal case — the creator hits record, then the lobby fills),
/// negative when the beginning of the match is missing. It feeds the ffmpeg overlay filter directly.
/// <see cref="CoverageFraction"/> is the fraction of the match the recording intersects at all,
/// exposed so callers can apply stricter policies than the default tolerance.
/// </summary>
internal sealed record ObsAlignment(
    double OffsetSeconds,
    double CoverageFraction,
    ObsAlignmentStatus Status)
{
    internal bool IsAligned => Status == ObsAlignmentStatus.Aligned;
}

/// <summary>
/// Clock alignment between a recorded match (<c>.htmatch</c> carries <c>startedUtc</c>) and an
/// external gameplay recording, plus extraction of the recording start time from OBS file names.
/// OBS names files with wall-clock time because that is what a human scanning a folder needs;
/// the cost is that the zone is implicit, so the conversion has to assume the recording machine's
/// local timezone — correct in the overwhelmingly common case where the user overlays a video
/// they recorded themselves on the same PC.
/// </summary>
internal static class ObsAligner
{
    /// <summary>
    /// Coverage slack at each end of the match. The rule is: the recording covers the match when
    /// <c>videoStart &lt;= matchStart + 10s</c> AND <c>videoEnd &gt;= matchEnd - 10s</c>.
    /// Ten seconds absorbs clock skew between the game clock and the muxer's creation_time, the
    /// pre-game lobby moments a creator may legitimately trim, and ffprobe duration rounding —
    /// without ever masking a genuinely wrong file pick, because a wrong video is typically off
    /// by minutes or hours, not seconds.
    /// </summary>
    internal const double CoverageToleranceSeconds = 10.0;

    // Default OBS format "%CCYY-%MM-%DD %hh-%mm-%ss" → "2026-10-13 02-51-59.mkv".
    // Users can prefix/suffix the pattern in OBS settings, so the regex is intentionally unanchored.
    private static readonly Regex ObsNamePattern = new(
        @"(\d{4})-(\d{2})-(\d{2})[ _](\d{2})-(\d{2})-(\d{2})",
        RegexOptions.Compiled);

    /// <summary>
    /// Aligns the match window against the recording window. Both inputs must be UTC; the method
    /// compares raw ticks, so a local-time input silently shifts the offset by the zone difference —
    /// use <see cref="TryParseObsFileName(string, out DateTime)"/> or ffprobe's creation_time,
    /// both of which already produce UTC.
    /// </summary>
    internal static ObsAlignment Compute(
        DateTime matchStartUtc,
        DateTime videoStartUtc,
        double videoDurationSeconds,
        long matchDurationMs)
    {
        if (videoDurationSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(videoDurationSeconds), "Video duration must be positive.");
        if (matchDurationMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(matchDurationMs), "Match duration must be positive.");

        DateTime videoEndUtc = videoStartUtc.AddSeconds(videoDurationSeconds);
        DateTime matchEndUtc = matchStartUtc.AddMilliseconds(matchDurationMs);

        double offsetSeconds = (matchStartUtc - videoStartUtc).TotalSeconds;

        DateTime intersectionStart = videoStartUtc > matchStartUtc ? videoStartUtc : matchStartUtc;
        DateTime intersectionEnd = videoEndUtc < matchEndUtc ? videoEndUtc : matchEndUtc;
        double intersectionMs = Math.Max(0.0, (intersectionEnd - intersectionStart).TotalMilliseconds);
        double coverageFraction = intersectionMs / matchDurationMs;

        bool covers =
            videoStartUtc <= matchStartUtc.AddSeconds(CoverageToleranceSeconds) &&
            videoEndUtc >= matchEndUtc.AddSeconds(-CoverageToleranceSeconds);

        ObsAlignmentStatus status =
            intersectionMs <= 0.0 ? ObsAlignmentStatus.NoOverlap :
            covers ? ObsAlignmentStatus.Aligned :
            ObsAlignmentStatus.PartialCoverage;

        return new ObsAlignment(offsetSeconds, coverageFraction, status);
    }

    /// <summary>
    /// Extracts the recording start timestamp from an OBS-style file name such as
    /// <c>2026-10-13 02-51-59.mkv</c>, interpreted in the machine's local timezone. This is the
    /// fallback for when ffprobe reports no creation_time (Matroska usually has none); the file
    /// name clock and the muxer clock are the same clock on the recording machine, so both paths
    /// land on the same timeline.
    /// </summary>
    internal static bool TryParseObsFileName(string? fileName, out DateTime timestampUtc)
    {
        return TryParseObsFileName(fileName, TimeZoneInfo.Local, out timestampUtc);
    }

    /// <summary>
    /// Zone-explicit overload, primarily so tests and unusual deployments (video recorded on another
    /// PC) can state exactly which wall clock the file name refers to. Ambiguous or impossible local
    /// times (DST transitions) resolve to the zone's standard time — a one-hour error at worst, twice
    /// a year, in a file the user can correct with the manual fine-tuning adjustment.
    /// </summary>
    internal static bool TryParseObsFileName(string? fileName, TimeZoneInfo zone, out DateTime timestampUtc)
    {
        if (zone == null)
            throw new ArgumentNullException(nameof(zone));

        timestampUtc = default;
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        // The name may arrive as a full path; the regex is unanchored either way, because a
        // directory named "2025-01-01 00-00-00" is far less likely than a user-configured
        // OBS prefix/suffix, and either way the file's own name is the better timestamp source.
        string nameOnly = fileName;
        int lastSlash = Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf('\\'));
        if (lastSlash >= 0 && lastSlash + 1 < fileName.Length)
            nameOnly = fileName[(lastSlash + 1)..];

        Match match = ObsNamePattern.Match(nameOnly);
        if (!match.Success)
            return false;

        // The DateTime constructor is the validation: it rejects month 13, day 32, hour 25,
        // February 30th and friends without a hand-rolled range table.
        DateTime wallClock;
        try
        {
            wallClock = new DateTime(
                int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups[5].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups[6].Value, System.Globalization.CultureInfo.InvariantCulture),
                DateTimeKind.Unspecified);
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }

        timestampUtc = TimeZoneInfo.ConvertTimeToUtc(wallClock, zone);
        return true;
    }
}
