using System.Globalization;
using System.Text;

namespace HoryTweaks.Core.Video;

/// <summary>
/// How the audio of a source recording is carried into an exported composite video.
/// </summary>
internal enum ExportAudioMode
{
    /// <summary>No audio stream in the output (<c>-an</c>).</summary>
    None = 0,

    /// <summary>Stream-copy the source audio unchanged (<c>-c:a copy</c>). Zero cost, zero quality loss.</summary>
    Copy = 1,

    /// <summary>Re-encode the source audio to AAC 192k, the safest codec/container pairing for MP4.</summary>
    Aac = 2
}

/// <summary>
/// Corner of the frame where the replay overlay is composited over an external recording.
/// Bottom-left is intentionally <em>not</em> the default anywhere: creators keep their facecam there.
/// </summary>
internal enum ExportOverlayCorner
{
    TopLeft = 0,
    TopRight = 1,
    BottomLeft = 2,
    BottomRight = 3
}

/// <summary>
/// Builds ffmpeg command lines for the replay studio's export paths. Every export is fed raw BGRA
/// frames through stdin (<c>pipe:0</c>) because the offscreen Unity renderer produces exactly that;
/// the frames carry no timestamps, so the constant <c>-framerate</c> input is what defines timing.
/// Returned strings are argument lists for direct process spawning (no shell), so paths are wrapped
/// in double quotes — the only grouping both .NET process argument splitting and ffmpeg understand.
/// </summary>
internal static class ExportFfmpegArgs
{
    /// <summary>
    /// Opaque H.264 MP4 export of the rendered replay: veryfast/crf 18 is the size/quality point
    /// already proven acceptable for 2D game art, yuv420p is required for player compatibility
    /// (bgra sources would otherwise produce yuv444 output many players refuse), and faststart
    /// moves the moov box up front so the file can be shared and streamed before it is fully copied.
    /// When <paramref name="audioSourcePath"/> is given, its audio is stream-copied in (the overlay
    /// scenario, where the OBS recording carries the voice comms). <c>-shortest</c> then caps the
    /// output at the rendered length: a copied audio stream is cut at packet boundaries and would
    /// otherwise outlive the video, extending the file with a frozen last frame.
    /// </summary>
    internal static string BuildOpaqueMp4(int width, int height, int fps, string outputPath, string? audioSourcePath = null)
    {
        ValidateGeometry(width, height, fps);
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is required.", nameof(outputPath));

        var sb = new StringBuilder(256);
        sb.Append("-y -hide_banner -loglevel error ");
        AppendRawVideoInput(sb, width, height, fps);

        bool withAudio = !string.IsNullOrWhiteSpace(audioSourcePath);
        if (withAudio)
        {
            sb.Append(" -i ");
            AppendQuoted(sb, audioSourcePath!);
        }

        sb.Append(" -map 0:v");
        if (withAudio)
            sb.Append(" -map 1:a?");

        sb.Append(" -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p");
        if (withAudio)
        {
            // The audio file input races far ahead of the slow render-fed pipe; without a deep
            // muxing queue ffmpeg aborts with "Too many packets buffered for output stream".
            sb.Append(" -c:a copy -shortest -max_muxing_queue_size 9999");
        }

        sb.Append(" -movflags +faststart -f mp4 ");
        AppendQuoted(sb, outputPath);
        return sb.ToString();
    }

    /// <summary>
    /// Transparent ProRes 4444 layer (.mov) for editor compositing. <c>prores_ks</c> is the only
    /// ffmpeg ProRes encoder that writes the alpha channel; <c>-vendor apl0</c> makes DaVinci
    /// Resolve and Premiere treat the file as a genuine Apple export instead of rejecting it as
    /// third-party. The 10-bit alpha pixel format preserves semi-transparent HUD soft edges.
    /// </summary>
    internal static string BuildProRes4444(int width, int height, int fps, string outputPath)
    {
        ValidateGeometry(width, height, fps);
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is required.", nameof(outputPath));

        var sb = new StringBuilder(256);
        sb.Append("-y -hide_banner -loglevel error ");
        AppendRawVideoInput(sb, width, height, fps);
        sb.Append(" -map 0:v -c:v prores_ks -profile:v 4444 -pix_fmt yuva444p10le -vendor apl0 -f mov ");
        AppendQuoted(sb, outputPath);
        return sb.ToString();
    }

    /// <summary>
    /// Transparent VP9 layer (.webm) as the open alternative to ProRes. <c>-b:v 0 -crf 26</c> is
    /// constant-quality mode; <c>-auto-alt-ref 0</c> is not optional: libvpx silently drops the
    /// alpha plane when alt-ref frames are enabled. <c>-row-mt 1 -cpu-used 5</c> keeps export time
    /// tolerable on the machines players actually have.
    /// </summary>
    internal static string BuildVp9Alpha(int width, int height, int fps, string outputPath)
    {
        ValidateGeometry(width, height, fps);
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is required.", nameof(outputPath));

        var sb = new StringBuilder(256);
        sb.Append("-y -hide_banner -loglevel error ");
        AppendRawVideoInput(sb, width, height, fps);
        sb.Append(" -map 0:v -c:v libvpx-vp9 -pix_fmt yuva420p -b:v 0 -crf 26 -row-mt 1 -deadline good -cpu-used 5 -auto-alt-ref 0 -f webm ");
        AppendQuoted(sb, outputPath);
        return sb.ToString();
    }

    /// <summary>
    /// Composites the rendered replay (stdin, input 1) over an external OBS recording (input 0) and
    /// produces a full-length MP4: outside the match window the source video passes through untouched.
    /// The filter graph is the heart of the alignment:
    /// <code>[1:v]scale=W:-2,setpts=PTS-STARTPTS±off/TB[ol];[0:v][ol]overlay=x:y:eof_action=pass:enable='between(t,start,end)'[vout]</code>
    /// <list type="bullet">
    /// <item><c>setpts</c> shifts the overlay frames onto the source timeline: raw pipe frames start at
    /// PTS 0 but the match begins <paramref name="offsetSeconds"/> into the recording. Negative offsets
    /// (recording started after the match) are written with a real minus sign because ffmpeg's
    /// expression parser does not reliably accept a unary plus-minus chain.</item>
    /// <item><c>enable='between(t,...)'</c> is the primary gate: before the window the overlay filter is
    /// disabled and passes main frames through without consuming overlay input, so no frame is ever
    /// composited outside the match even at fractional-frame boundaries.</item>
    /// <item><c>eof_action=pass</c> is the safety net for the tail: when the pipe closes, the overlay
    /// input hits EOF and the source continues clean, even if the enable window slightly overruns the
    /// rendered frame count due to rounding.</item>
    /// </list>
    /// Overlay position uses filter expressions (<c>main_w-overlay_w-margin</c>) rather than baked
    /// numbers so the graph stays correct for any source resolution. Output video settings mirror
    /// <see cref="BuildOpaqueMp4"/> on purpose: one quality bar for everything the studio emits.
    /// </summary>
    internal static string BuildObsOverlay(
        string sourceVideoPath,
        string outputPath,
        int frameWidth,
        int frameHeight,
        int fps,
        double offsetSeconds,
        double durationSeconds,
        int targetWidth,
        ExportOverlayCorner corner = ExportOverlayCorner.BottomRight,
        int marginPixels = 24,
        ExportAudioMode audioMode = ExportAudioMode.Copy)
    {
        ValidateGeometry(frameWidth, frameHeight, fps);
        if (string.IsNullOrWhiteSpace(sourceVideoPath))
            throw new ArgumentException("Source video path is required.", nameof(sourceVideoPath));
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is required.", nameof(outputPath));
        if (targetWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetWidth), "Overlay target width must be positive.");
        if (durationSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Overlay duration must be positive.");
        if (marginPixels < 0)
            throw new ArgumentOutOfRangeException(nameof(marginPixels), "Margin cannot be negative.");

        string x = corner is ExportOverlayCorner.TopRight or ExportOverlayCorner.BottomRight
            ? string.Create(CultureInfo.InvariantCulture, $"main_w-overlay_w-{marginPixels}")
            : marginPixels.ToString(CultureInfo.InvariantCulture);
        string y = corner is ExportOverlayCorner.BottomLeft or ExportOverlayCorner.BottomRight
            ? string.Create(CultureInfo.InvariantCulture, $"main_h-overlay_h-{marginPixels}")
            : marginPixels.ToString(CultureInfo.InvariantCulture);

        string start = FormatSeconds(offsetSeconds);
        string end = FormatSeconds(offsetSeconds + durationSeconds);
        string setpts = offsetSeconds >= 0
            ? string.Create(CultureInfo.InvariantCulture, $"setpts=PTS-STARTPTS+{start}/TB")
            : string.Create(CultureInfo.InvariantCulture, $"setpts=PTS-STARTPTS-{FormatSeconds(-offsetSeconds)}/TB");

        var sb = new StringBuilder(512);
        sb.Append("-y -hide_banner -loglevel error -i ");
        AppendQuoted(sb, sourceVideoPath);
        sb.Append(' ');
        AppendRawVideoInput(sb, frameWidth, frameHeight, fps);

        sb.Append(" -filter_complex \"[1:v]scale=");
        sb.Append(targetWidth.ToString(CultureInfo.InvariantCulture));
        sb.Append(":-2,");
        sb.Append(setpts);
        sb.Append("[ol];[0:v][ol]overlay=x=");
        sb.Append(x);
        sb.Append(":y=");
        sb.Append(y);
        sb.Append(":eof_action=pass:enable='between(t,");
        sb.Append(start);
        sb.Append(',');
        sb.Append(end);
        sb.Append(")'[vout]\"");

        sb.Append(" -map \"[vout]\"");
        if (audioMode != ExportAudioMode.None)
            sb.Append(" -map 0:a?");

        sb.Append(" -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p");
        switch (audioMode)
        {
            case ExportAudioMode.Copy:
                sb.Append(" -c:a copy");
                break;
            case ExportAudioMode.Aac:
                sb.Append(" -c:a aac -b:a 192k");
                break;
            default:
                sb.Append(" -an");
                break;
        }

        // The fast file input races ahead of the render-fed pipe; see BuildOpaqueMp4.
        sb.Append(" -max_muxing_queue_size 9999 -movflags +faststart -f mp4 ");
        AppendQuoted(sb, outputPath);
        return sb.ToString();
    }

    /// <summary>
    /// Decides how source audio may reach an MP4 output. Stream copy is only possible for codecs the
    /// MP4 muxer and mainstream players both accept; everything else (opus, vorbis, flac, pcm — the
    /// codecs OBS recordings actually use) must be re-encoded to AAC or the export either fails
    /// outright or produces a file players open in silence.
    /// </summary>
    internal static ExportAudioMode ResolveAudioMode(string? sourceAudioCodecName)
    {
        if (string.IsNullOrWhiteSpace(sourceAudioCodecName))
            return ExportAudioMode.None;

        return sourceAudioCodecName.Trim().ToLowerInvariant() switch
        {
            "aac" or "mp3" or "ac3" or "eac3" or "alac" => ExportAudioMode.Copy,
            _ => ExportAudioMode.Aac
        };
    }

    /// <summary>
    /// Seconds formatting for filter expressions: fixed-point invariant with millisecond resolution.
    /// A 60 fps frame is ~16.7 ms, so sub-millisecond precision cannot affect any composited frame,
    /// and fixed-point notation keeps the values readable in logs (scientific notation would also be
    /// rejected by ffmpeg's expression parser).
    /// </summary>
    internal static string FormatSeconds(double seconds)
    {
        return seconds.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static void AppendRawVideoInput(StringBuilder sb, int width, int height, int fps)
    {
        sb.Append(string.Create(CultureInfo.InvariantCulture,
            $"-f rawvideo -pixel_format bgra -video_size {width}x{height} -framerate {fps} -i pipe:0"));
    }

    /// <summary>
    /// Quotes a path for direct process spawning. Double quotes are the only grouping that survives
    /// both .NET's argument splitting on Unix and CommandLineToArgvW on Windows; embedded quotes are
    /// backslash-escaped, matching the existing <c>FfmpegLocator</c> convention.
    /// </summary>
    private static void AppendQuoted(StringBuilder sb, string path)
    {
        sb.Append('"');
        sb.Append(path.Replace("\"", "\\\""));
        sb.Append('"');
    }

    private static void ValidateGeometry(int width, int height, int fps)
    {
        if (width <= 0 || height <= 0 || fps <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Video dimensions and FPS must be positive.");
    }
}
