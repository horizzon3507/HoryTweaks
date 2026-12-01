using HoryTweaks.Core.Video;
using Xunit;

namespace HoryTweaks.Tests.Video;

public class ObsAlignerTests
{
    private static readonly DateTime VideoStart = new(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc);

    [Fact]
    public void Recording_started_before_match_aligns_with_positive_offset()
    {
        // OBS starts recording in the lobby; the match begins 41.5 s into the video.
        DateTime matchStart = VideoStart.AddSeconds(41.5);

        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 720, matchDurationMs: 600_000);

        Assert.True(result.IsAligned);
        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);
        Assert.Equal(41.5, result.OffsetSeconds, 6);
        Assert.Equal(1.0, result.CoverageFraction, 6);
    }

    [Fact]
    public void Video_starting_and_ending_exactly_at_match_bounds_aligns()
    {
        DateTime matchStart = VideoStart.AddSeconds(60);

        // Video covers exactly the match window: still within tolerance.
        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 660, matchDurationMs: 600_000);

        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);
    }

    [Fact]
    public void Tolerance_accepts_video_starting_up_to_ten_seconds_into_the_match()
    {
        DateTime matchStart = VideoStart.AddSeconds(-9.9); // video started 9.9 s after the match

        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 700, matchDurationMs: 600_000);

        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);
        Assert.Equal(-9.9, result.OffsetSeconds, 6);
    }

    [Fact]
    public void Tolerance_accepts_video_ending_up_to_ten_seconds_before_match_end()
    {
        DateTime matchStart = VideoStart.AddSeconds(30);
        // Match ends at video time 630; video ends at 620.5 — 9.5 s short, within tolerance.
        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 620.5, matchDurationMs: 600_000);

        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);
    }

    [Fact]
    public void Video_starting_well_into_the_match_is_partial_coverage()
    {
        DateTime matchStart = VideoStart.AddSeconds(-30); // video misses the first 30 s

        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 700, matchDurationMs: 600_000);

        Assert.Equal(ObsAlignmentStatus.PartialCoverage, result.Status);
        Assert.False(result.IsAligned);
        Assert.Equal(-30, result.OffsetSeconds, 6);
        // Still intersects 570 of the 600 match seconds.
        Assert.Equal(570.0 / 600.0, result.CoverageFraction, 3);
    }

    [Fact]
    public void Video_ending_early_is_partial_coverage()
    {
        DateTime matchStart = VideoStart.AddSeconds(30);
        // Video ends at 300 s but the match needs coverage until 630 s.
        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 300, matchDurationMs: 600_000);

        Assert.Equal(ObsAlignmentStatus.PartialCoverage, result.Status);
        Assert.Equal(270.0 / 600.0, result.CoverageFraction, 3);
    }

    [Fact]
    public void Disjoint_windows_report_no_overlap_with_zero_coverage()
    {
        // Video entirely before the match.
        DateTime matchStart = VideoStart.AddSeconds(1000);
        ObsAlignment before = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 600, matchDurationMs: 600_000);
        Assert.Equal(ObsAlignmentStatus.NoOverlap, before.Status);
        Assert.Equal(0.0, before.CoverageFraction);

        // Video entirely after the match.
        matchStart = VideoStart.AddSeconds(-700);
        ObsAlignment after = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 600, matchDurationMs: 600_000);
        Assert.Equal(ObsAlignmentStatus.NoOverlap, after.Status);
        Assert.Equal(0.0, after.CoverageFraction);
    }

    [Fact]
    public void Boundary_exactly_at_tolerance_edge_is_aligned()
    {
        // Exactly +10 s late start: the rule is inclusive (<=).
        DateTime matchStart = VideoStart.AddSeconds(-10);
        ObsAlignment result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 700, matchDurationMs: 600_000);
        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);

        // Exactly -10 s early end: inclusive too.
        matchStart = VideoStart.AddSeconds(30);
        result = ObsAligner.Compute(matchStart, VideoStart, videoDurationSeconds: 620, matchDurationMs: 600_000);
        Assert.Equal(ObsAlignmentStatus.Aligned, result.Status);
    }

    [Fact]
    public void Invalid_durations_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ObsAligner.Compute(VideoStart, VideoStart, 0, 600_000));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ObsAligner.Compute(VideoStart, VideoStart, -5, 600_000));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ObsAligner.Compute(VideoStart, VideoStart, 600, 0));
    }

    [Fact]
    public void Obs_file_name_parses_in_utc_zone_verbatim()
    {
        bool ok = ObsAligner.TryParseObsFileName("2026-10-13 02-51-59.mkv", TimeZoneInfo.Utc, out DateTime utc);

        Assert.True(ok);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), utc);
    }

    [Fact]
    public void Obs_file_name_accepts_underscore_separator_prefixes_and_paths()
    {
        Assert.True(ObsAligner.TryParseObsFileName("2026-10-13_02-51-59.mkv", TimeZoneInfo.Utc, out DateTime utc));
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), utc);

        // Users can configure prefixes in OBS; the timestamp is still in the name.
        Assert.True(ObsAligner.TryParseObsFileName("ranked-2026-10-13 02-51-59-final.mp4", TimeZoneInfo.Utc, out utc));
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), utc);

        // Full paths resolve by the file name, not by directories that happen to look like dates.
        Assert.True(ObsAligner.TryParseObsFileName(@"C:\Users\gabr\Videos\2026-10-13 02-51-59.mkv", TimeZoneInfo.Utc, out utc));
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), utc);
        Assert.True(ObsAligner.TryParseObsFileName("/home/gabr/Videos/2026-10-13 02-51-59.mkv", TimeZoneInfo.Utc, out utc));
    }

    [Fact]
    public void Obs_file_name_without_timestamp_fails()
    {
        Assert.False(ObsAligner.TryParseObsFileName("gameplay.mkv", TimeZoneInfo.Utc, out _));
        Assert.False(ObsAligner.TryParseObsFileName("", TimeZoneInfo.Utc, out _));
        Assert.False(ObsAligner.TryParseObsFileName(null, TimeZoneInfo.Utc, out _));
        // Colon-separated times are not the OBS pattern.
        Assert.False(ObsAligner.TryParseObsFileName("2026-10-13 02:51:59.mkv", TimeZoneInfo.Utc, out _));
    }

    [Fact]
    public void Obs_file_name_rejects_impossible_dates()
    {
        Assert.False(ObsAligner.TryParseObsFileName("2026-13-13 02-51-59.mkv", TimeZoneInfo.Utc, out _)); // month 13
        Assert.False(ObsAligner.TryParseObsFileName("2026-10-13 25-51-59.mkv", TimeZoneInfo.Utc, out _)); // hour 25
        Assert.False(ObsAligner.TryParseObsFileName("2026-10-13 02-61-59.mkv", TimeZoneInfo.Utc, out _)); // minute 61
        Assert.False(ObsAligner.TryParseObsFileName("2026-02-30 02-51-59.mkv", TimeZoneInfo.Utc, out _)); // feb 30
    }

    [Fact]
    public void Obs_file_name_zone_conversion_shifts_wall_clock_to_utc()
    {
        // UTC+2 with no daylight-saving rules: the 02:51 wall clock was 00:51 in UTC.
        TimeZoneInfo plusTwo = TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "t", "t");

        Assert.True(ObsAligner.TryParseObsFileName("2026-10-13 02-51-59.mkv", plusTwo, out DateTime utc));
        Assert.Equal(new DateTime(2026, 10, 13, 0, 51, 59, DateTimeKind.Utc), utc);
    }

    [Fact]
    public void Obs_file_name_default_overload_uses_local_zone()
    {
        // Cannot assert an exact instant (depends on the machine zone), but it must round-trip
        // through the local zone: parsing then converting back must reproduce the wall clock.
        Assert.True(ObsAligner.TryParseObsFileName("2026-10-13 02-51-59.mkv", out DateTime utc));
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        DateTime backToLocal = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local);
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59), backToLocal);
    }
}
