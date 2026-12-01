using System.Globalization;
using System.Text.Json;

namespace HoryTweaks.Core.Video;

/// <summary>
/// Rational frame rate as ffprobe reports it (e.g. <c>30000/1001</c> for 29.97). Kept as a fraction
/// because overlay alignment math multiplies frame indices by it, and doing that in floating point
/// accumulates visible drift over a 20-minute recording.
/// </summary>
internal readonly record struct ExportFrameRate(int Numerator, int Denominator)
{
    /// <summary>True when both parts are positive; ffprobe writes <c>0/0</c> for unknown rates.</summary>
    internal bool IsPositive => Numerator > 0 && Denominator > 0;

    internal double ToDouble()
    {
        return Denominator == 0 ? 0.0 : (double)Numerator / Denominator;
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{Numerator}/{Denominator}");
    }
}

/// <summary>
/// Probe result for one external recording. <see cref="Duration"/> is zero when the container does
/// not report one; <see cref="CreationTimeUtc"/> is null when the muxer wrote no creation_time tag
/// (Matroska often omits it), which is the signal to fall back to the OBS file-name timestamp.
/// </summary>
internal sealed record ExportVideoInfo(
    TimeSpan Duration,
    int Width,
    int Height,
    ExportFrameRate FrameRate,
    bool HasVideo,
    DateTime? CreationTimeUtc);

/// <summary>
/// Parses the JSON output of <c>ffprobe</c> for external recordings picked as overlay backdrops.
/// The probe is read-only detection, so every missing or malformed field degrades to a neutral
/// default instead of failing the export: a partial answer (duration but no creation time) is still
/// useful for alignment.
/// </summary>
internal static class ExportFfprobe
{
    /// <summary>
    /// The exact show_entries selector the parser understands. Kept in one place because the two
    /// must evolve together: adding a field to the probe without parsing it is dead weight, and
    /// parsing a field the probe does not request is a silent null.
    /// </summary>
    private const string ShowEntries =
        "format=duration:format_tags=creation_time:stream=codec_type,codec_name,width,height,r_frame_rate";

    /// <summary>
    /// Builds the ffprobe argument list for inspecting <paramref name="videoPath"/>.
    /// </summary>
    internal static string BuildArguments(string videoPath)
    {
        if (string.IsNullOrWhiteSpace(videoPath))
            throw new ArgumentException("Video path is required.", nameof(videoPath));

        return "-v error -show_entries " + ShowEntries + " -of json \"" + videoPath.Replace("\"", "\\\"") + "\"";
    }

    /// <summary>
    /// Parses ffprobe's JSON. Returns false only when the payload is not a JSON object at all
    /// (ffprobe crashed, wrote an error to stdout, or the output was truncated beyond repair).
    /// </summary>
    internal static bool TryParse(string? json, out ExportVideoInfo info)
    {
        info = new ExportVideoInfo(TimeSpan.Zero, 0, 0, new ExportFrameRate(0, 0), false, null);
        if (string.IsNullOrWhiteSpace(json))
            return false;

        JsonDocument? doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return false;
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            int width = 0;
            int height = 0;
            var frameRate = new ExportFrameRate(0, 0);
            bool hasVideo = false;

            if (doc.RootElement.TryGetProperty("streams", out JsonElement streams) &&
                streams.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement stream in streams.EnumerateArray())
                {
                    if (stream.ValueKind != JsonValueKind.Object)
                        continue;
                    if (!stream.TryGetProperty("codec_type", out JsonElement codecType) ||
                        codecType.ValueKind != JsonValueKind.String ||
                        !string.Equals(codecType.GetString(), "video", StringComparison.Ordinal))
                        continue;

                    // First video stream wins. Cover-art attachments also report codec_type video,
                    // but they virtually never appear in OBS-style gameplay recordings, and
                    // -show_entries does not request the disposition flags needed to detect them.
                    hasVideo = true;
                    width = GetInt(stream, "width");
                    height = GetInt(stream, "height");
                    if (stream.TryGetProperty("r_frame_rate", out JsonElement rate) &&
                        rate.ValueKind == JsonValueKind.String)
                    {
                        frameRate = ParseFrameRate(rate.GetString());
                    }
                    break;
                }
            }

            TimeSpan duration = TimeSpan.Zero;
            DateTime? creationTimeUtc = null;

            if (doc.RootElement.TryGetProperty("format", out JsonElement format) &&
                format.ValueKind == JsonValueKind.Object)
            {
                if (format.TryGetProperty("duration", out JsonElement durationEl) &&
                    durationEl.ValueKind == JsonValueKind.String &&
                    double.TryParse(durationEl.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) &&
                    seconds > 0)
                {
                    duration = TimeSpan.FromSeconds(seconds);
                }

                if (format.TryGetProperty("tags", out JsonElement tags) &&
                    tags.ValueKind == JsonValueKind.Object)
                {
                    creationTimeUtc = FindCreationTime(tags);
                }
            }

            info = new ExportVideoInfo(duration, width, height, frameRate, hasVideo, creationTimeUtc);
            return true;
        }
    }

    /// <summary>
    /// Tags are case-insensitive in practice: QuickTime writes <c>creation_time</c>, but some
    /// muxers capitalize or use alternate spellings, and ffprobe passes keys through verbatim.
    /// ISO 8601 without an offset is treated as UTC because the creation_time spec defines it as
    /// UTC even when the writer omits the trailing Z.
    /// </summary>
    private static DateTime? FindCreationTime(JsonElement tags)
    {
        foreach (JsonProperty tag in tags.EnumerateObject())
        {
            if (!string.Equals(tag.Name, "creation_time", StringComparison.OrdinalIgnoreCase))
                continue;
            if (tag.Value.ValueKind != JsonValueKind.String)
                continue;

            string? raw = tag.Value.GetString();
            // AdjustToUniversal guarantees Kind=Utc in the result, with or without a trailing Z.
            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static int GetInt(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement el))
            return 0;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int value))
            return value;
        return 0;
    }

    private static ExportFrameRate ParseFrameRate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new ExportFrameRate(0, 0);

        string[] parts = raw.Split('/');
        if (parts.Length != 2)
            return new ExportFrameRate(0, 0);
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int den))
            return new ExportFrameRate(0, 0);

        return new ExportFrameRate(num, den);
    }
}
