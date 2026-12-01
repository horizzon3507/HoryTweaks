using HoryTweaks.Core.Video;
using Xunit;

namespace HoryTweaks.Tests.Video;

public class ExportFfprobeTests
{
    private const string ObsMkvSample = """
    {
        "streams": [
            {
                "codec_name": "h264",
                "codec_type": "video",
                "width": 2560,
                "height": 1440,
                "r_frame_rate": "60/1"
            },
            {
                "codec_name": "aac",
                "codec_type": "audio"
            }
        ],
        "format": {
            "duration": "612.500000"
        }
    }
    """;

    private const string Mp4WithCreationTimeSample = """
    {
        "streams": [
            {
                "codec_name": "hevc",
                "codec_type": "video",
                "width": 1920,
                "height": 1080,
                "r_frame_rate": "30000/1001"
            }
        ],
        "format": {
            "duration": "95.033000",
            "tags": {
                "creation_time": "2026-10-13T02:51:59.000000Z",
                "encoder": "obs-x264"
            }
        }
    }
    """;

    [Fact]
    public void Parses_typical_obs_mkv_probe()
    {
        bool ok = ExportFfprobe.TryParse(ObsMkvSample, out ExportVideoInfo info);

        Assert.True(ok);
        Assert.True(info.HasVideo);
        Assert.Equal(2560, info.Width);
        Assert.Equal(1440, info.Height);
        Assert.Equal(new ExportFrameRate(60, 1), info.FrameRate);
        Assert.Equal(60.0, info.FrameRate.ToDouble(), 6);
        Assert.Equal(TimeSpan.FromSeconds(612.5), info.Duration);
        // Matroska usually carries no creation_time — the file-name fallback exists for this.
        Assert.Null(info.CreationTimeUtc);
    }

    [Fact]
    public void Parses_creation_time_as_utc()
    {
        bool ok = ExportFfprobe.TryParse(Mp4WithCreationTimeSample, out ExportVideoInfo info);

        Assert.True(ok);
        Assert.NotNull(info.CreationTimeUtc);
        Assert.Equal(DateTimeKind.Utc, info.CreationTimeUtc!.Value.Kind);
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), info.CreationTimeUtc.Value);
        Assert.Equal(new ExportFrameRate(30000, 1001), info.FrameRate);
        Assert.Equal(29.97, info.FrameRate.ToDouble(), 2);
    }

    [Fact]
    public void Capitalized_tag_key_is_still_found()
    {
        const string json = """
        {
            "format": {
                "duration": "10.0",
                "tags": { "Creation_Time": "2026-10-13T02:51:59Z" }
            }
        }
        """;

        Assert.True(ExportFfprobe.TryParse(json, out ExportVideoInfo info));
        Assert.NotNull(info.CreationTimeUtc);
    }

    [Fact]
    public void Creation_time_without_zone_is_assumed_utc()
    {
        const string json = """
        {
            "format": {
                "duration": "10.0",
                "tags": { "creation_time": "2026-10-13T02:51:59" }
            }
        }
        """;

        Assert.True(ExportFfprobe.TryParse(json, out ExportVideoInfo info));
        Assert.Equal(DateTimeKind.Utc, info.CreationTimeUtc!.Value.Kind);
        Assert.Equal(new DateTime(2026, 10, 13, 2, 51, 59, DateTimeKind.Utc), info.CreationTimeUtc.Value);
    }

    [Fact]
    public void Audio_only_file_reports_no_video_and_zero_geometry()
    {
        const string json = """
        {
            "streams": [
                { "codec_name": "aac", "codec_type": "audio" }
            ],
            "format": { "duration": "30.0" }
        }
        """;

        Assert.True(ExportFfprobe.TryParse(json, out ExportVideoInfo info));
        Assert.False(info.HasVideo);
        Assert.Equal(0, info.Width);
        Assert.Equal(0, info.Height);
        Assert.False(info.FrameRate.IsPositive);
    }

    [Fact]
    public void Missing_or_na_duration_degrades_to_zero()
    {
        const string missing = """{ "streams": [] }""";
        Assert.True(ExportFfprobe.TryParse(missing, out ExportVideoInfo info));
        Assert.Equal(TimeSpan.Zero, info.Duration);

        const string na = """{ "format": { "duration": "N/A" } }""";
        Assert.True(ExportFfprobe.TryParse(na, out ExportVideoInfo info2));
        Assert.Equal(TimeSpan.Zero, info2.Duration);
    }

    [Fact]
    public void Unknown_frame_rate_zero_over_zero_is_not_positive()
    {
        const string json = """
        {
            "streams": [
                { "codec_type": "video", "width": 100, "height": 100, "r_frame_rate": "0/0" }
            ]
        }
        """;

        Assert.True(ExportFfprobe.TryParse(json, out ExportVideoInfo info));
        Assert.True(info.HasVideo);
        Assert.False(info.FrameRate.IsPositive);
        Assert.Equal(0.0, info.FrameRate.ToDouble());
    }

    [Fact]
    public void Malformed_json_returns_false_with_neutral_info()
    {
        Assert.False(ExportFfprobe.TryParse("not json at all", out ExportVideoInfo info));
        Assert.False(info.HasVideo);
        Assert.Equal(TimeSpan.Zero, info.Duration);

        Assert.False(ExportFfprobe.TryParse(null, out _));
        Assert.False(ExportFfprobe.TryParse("", out _));
        Assert.False(ExportFfprobe.TryParse("[1,2,3]", out _));
    }

    [Fact]
    public void First_video_stream_wins_over_audio()
    {
        const string json = """
        {
            "streams": [
                { "codec_name": "aac", "codec_type": "audio" },
                { "codec_type": "video", "width": 640, "height": 360, "r_frame_rate": "30/1" }
            ]
        }
        """;

        Assert.True(ExportFfprobe.TryParse(json, out ExportVideoInfo info));
        Assert.True(info.HasVideo);
        Assert.Equal(640, info.Width);
    }

    [Fact]
    public void BuildArguments_requests_exactly_the_fields_the_parser_reads()
    {
        string args = ExportFfprobe.BuildArguments(@"C:\Videos\obs 1.mkv");

        Assert.Contains("-v error", args);
        Assert.Contains("-show_entries format=duration:format_tags=creation_time:stream=codec_type,codec_name,width,height,r_frame_rate", args);
        Assert.Contains("-of json", args);
        Assert.EndsWith("\"C:\\Videos\\obs 1.mkv\"", args);
    }

    [Fact]
    public void FrameRate_fraction_formats_as_probe_does()
    {
        Assert.Equal("30000/1001", new ExportFrameRate(30000, 1001).ToString());
    }
}
