using HoryTweaks.Core.Video;
using Xunit;

namespace HoryTweaks.Tests.Video;

public class ExportFfmpegArgsTests
{
    [Fact]
    public void OpaqueMp4_uses_bgra_pipe_input_and_x264_veryfast_crf18()
    {
        string args = ExportFfmpegArgs.BuildOpaqueMp4(1920, 1080, 30, "out.mp4");

        Assert.Contains("-f rawvideo -pixel_format bgra -video_size 1920x1080 -framerate 30 -i pipe:0", args);
        Assert.Contains("-c:v libx264 -preset veryfast -crf 18", args);
        Assert.Contains("-pix_fmt yuv420p", args);
        Assert.Contains("-movflags +faststart", args);
        Assert.EndsWith("-f mp4 \"out.mp4\"", args);
        Assert.StartsWith("-y -hide_banner -loglevel error", args);
    }

    [Fact]
    public void OpaqueMp4_without_audio_has_no_audio_flags()
    {
        string args = ExportFfmpegArgs.BuildOpaqueMp4(1280, 720, 60, "out.mp4");

        Assert.DoesNotContain("-c:a", args);
        Assert.DoesNotContain("-shortest", args);
        Assert.Contains("-map 0:v", args);
    }

    [Fact]
    public void OpaqueMp4_with_audio_source_copies_audio_and_caps_length()
    {
        string args = ExportFfmpegArgs.BuildOpaqueMp4(1920, 1080, 30, "out.mp4", @"C:\Videos\obs source.mkv");

        Assert.Contains("-i \"C:\\Videos\\obs source.mkv\"", args);
        Assert.Contains("-map 0:v -map 1:a?", args);
        Assert.Contains("-c:a copy", args);
        Assert.Contains("-shortest", args);
        // The deep muxing queue is load-bearing: the file input races ahead of the render pipe.
        Assert.Contains("-max_muxing_queue_size 9999", args);
    }

    [Fact]
    public void OpaqueMp4_quotes_paths_with_spaces()
    {
        string args = ExportFfmpegArgs.BuildOpaqueMp4(1920, 1080, 30, @"D:\Replays HT\exports\match 1.mp4");

        Assert.EndsWith("\"D:\\Replays HT\\exports\\match 1.mp4\"", args);
    }

    [Fact]
    public void OpaqueMp4_rejects_invalid_geometry_and_paths()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildOpaqueMp4(0, 1080, 30, "o.mp4"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildOpaqueMp4(1920, -1, 30, "o.mp4"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildOpaqueMp4(1920, 1080, 0, "o.mp4"));
        Assert.Throws<ArgumentException>(() => ExportFfmpegArgs.BuildOpaqueMp4(1920, 1080, 30, ""));
    }

    [Fact]
    public void ProRes4444_carries_alpha_pixel_format_and_apple_vendor()
    {
        string args = ExportFfmpegArgs.BuildProRes4444(1920, 1080, 30, "mapa.mov");

        Assert.Contains("-c:v prores_ks -profile:v 4444", args);
        Assert.Contains("-pix_fmt yuva444p10le", args);
        Assert.Contains("-vendor apl0", args);
        Assert.EndsWith("-f mov \"mapa.mov\"", args);
        Assert.Contains("-pixel_format bgra", args);
    }

    [Fact]
    public void Vp9Alpha_disables_auto_alt_ref_and_uses_constant_quality()
    {
        string args = ExportFfmpegArgs.BuildVp9Alpha(1920, 1080, 30, "placar.webm");

        Assert.Contains("-c:v libvpx-vp9", args);
        Assert.Contains("-pix_fmt yuva420p", args);
        Assert.Contains("-b:v 0 -crf 26", args);
        Assert.Contains("-row-mt 1", args);
        Assert.Contains("-deadline good", args);
        Assert.Contains("-cpu-used 5", args);
        // Without this flag libvpx silently drops the alpha plane.
        Assert.Contains("-auto-alt-ref 0", args);
        Assert.EndsWith("-f webm \"placar.webm\"", args);
    }

    [Fact]
    public void ObsOverlay_filtergraph_shifts_overlay_pts_onto_source_timeline()
    {
        string args = ExportFfmpegArgs.BuildObsOverlay(
            @"C:\rec\2026-10-13 02-51-59.mkv", "out.mp4",
            frameWidth: 960, frameHeight: 540, fps: 30,
            offsetSeconds: 41.5, durationSeconds: 600,
            targetWidth: 480);

        Assert.Contains("setpts=PTS-STARTPTS+41.5/TB", args);
        Assert.Contains("enable='between(t,41.5,641.5)'", args);
        Assert.Contains("eof_action=pass", args);
        Assert.Contains("[1:v]scale=480:-2", args);
        Assert.Contains("[0:v][ol]overlay=", args);
        Assert.Contains("-map \"[vout]\"", args);
    }

    [Fact]
    public void ObsOverlay_negative_offset_uses_real_minus_sign()
    {
        string args = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30,
            offsetSeconds: -5.25, durationSeconds: 600,
            targetWidth: 480);

        // ffmpeg's expression parser does not accept a "+-" chain, so the sign must flip the operator.
        Assert.Contains("setpts=PTS-STARTPTS-5.25/TB", args);
        Assert.DoesNotContain("+-", args);
        Assert.Contains("enable='between(t,-5.25,594.75)'", args);
    }

    [Fact]
    public void ObsOverlay_corner_expressions_track_source_resolution()
    {
        string bottomRight = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            ExportOverlayCorner.BottomRight, marginPixels: 24);
        Assert.Contains("x=main_w-overlay_w-24:y=main_h-overlay_h-24", bottomRight);

        string topLeft = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            ExportOverlayCorner.TopLeft, marginPixels: 16);
        Assert.Contains("x=16:y=16", topLeft);

        string topRight = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            ExportOverlayCorner.TopRight, marginPixels: 10);
        Assert.Contains("x=main_w-overlay_w-10:y=10", topRight);

        string bottomLeft = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            ExportOverlayCorner.BottomLeft, marginPixels: 32);
        Assert.Contains("x=32:y=main_h-overlay_h-32", bottomLeft);
    }

    [Fact]
    public void ObsOverlay_audio_modes_switch_codec_flags()
    {
        string copy = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            audioMode: ExportAudioMode.Copy);
        Assert.Contains("-c:a copy", copy);
        Assert.DoesNotContain("-b:a 192k", copy);
        Assert.Contains("-map 0:a?", copy);

        string aac = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            audioMode: ExportAudioMode.Aac);
        Assert.Contains("-c:a aac -b:a 192k", aac);
        Assert.DoesNotContain("-c:a copy", aac);

        string none = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480,
            audioMode: ExportAudioMode.None);
        Assert.Contains("-an", none);
        Assert.DoesNotContain("-map 0:a?", none);
    }

    [Fact]
    public void ObsOverlay_never_shortens_output_to_overlay_length()
    {
        // -shortest would cut the composite at the end of the match window; the whole point
        // of the pass-through design is exporting the full-length source recording.
        string args = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480);
        Assert.DoesNotContain("-shortest", args);
    }

    [Fact]
    public void ObsOverlay_encodes_video_like_the_opaque_export()
    {
        string args = ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480);

        Assert.Contains("-c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p", args);
        Assert.Contains("-movflags +faststart", args);
        Assert.EndsWith("-f mp4 \"out.mp4\"", args);
        Assert.Contains("-i \"src.mkv\" -f rawvideo", args);
    }

    [Fact]
    public void ObsOverlay_validates_arguments()
    {
        Assert.Throws<ArgumentException>(() => ExportFfmpegArgs.BuildObsOverlay(
            "", "out.mp4", 960, 540, 30, 10, 600, 480));
        Assert.Throws<ArgumentException>(() => ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "", 960, 540, 30, 10, 600, 480));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, targetWidth: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, durationSeconds: 0, targetWidth: 480));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExportFfmpegArgs.BuildObsOverlay(
            "src.mkv", "out.mp4", 960, 540, 30, 10, 600, 480, marginPixels: -1));
    }

    [Fact]
    public void ResolveAudioMode_copies_only_mp4_compatible_codecs()
    {
        Assert.Equal(ExportAudioMode.Copy, ExportFfmpegArgs.ResolveAudioMode("aac"));
        Assert.Equal(ExportAudioMode.Copy, ExportFfmpegArgs.ResolveAudioMode("mp3"));
        Assert.Equal(ExportAudioMode.Copy, ExportFfmpegArgs.ResolveAudioMode("ac3"));
        Assert.Equal(ExportAudioMode.Copy, ExportFfmpegArgs.ResolveAudioMode("AAC"));
    }

    [Fact]
    public void ResolveAudioMode_reencodes_what_mp4_cannot_carry()
    {
        // The codecs OBS recordings actually use.
        Assert.Equal(ExportAudioMode.Aac, ExportFfmpegArgs.ResolveAudioMode("opus"));
        Assert.Equal(ExportAudioMode.Aac, ExportFfmpegArgs.ResolveAudioMode("vorbis"));
        Assert.Equal(ExportAudioMode.Aac, ExportFfmpegArgs.ResolveAudioMode("flac"));
        Assert.Equal(ExportAudioMode.Aac, ExportFfmpegArgs.ResolveAudioMode("pcm_s16le"));
    }

    [Fact]
    public void ResolveAudioMode_null_means_no_audio_stream()
    {
        Assert.Equal(ExportAudioMode.None, ExportFfmpegArgs.ResolveAudioMode(null));
        Assert.Equal(ExportAudioMode.None, ExportFfmpegArgs.ResolveAudioMode(""));
    }

    [Fact]
    public void FormatSeconds_is_invariant_fixed_point_millisecond()
    {
        Assert.Equal("41.5", ExportFfmpegArgs.FormatSeconds(41.5));
        Assert.Equal("0", ExportFfmpegArgs.FormatSeconds(0));
        Assert.Equal("641.525", ExportFfmpegArgs.FormatSeconds(641.5246));
        Assert.Equal("-5.25", ExportFfmpegArgs.FormatSeconds(-5.25));
    }
}
