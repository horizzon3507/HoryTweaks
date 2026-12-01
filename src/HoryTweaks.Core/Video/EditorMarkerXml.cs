using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace HoryTweaks.Core.Video;

/// <summary>
/// One transparent layer video referenced by the editor package sequence: map, killfeed or
/// scoreboard. <see cref="AbsolutePath"/> must be absolute because xmeml references media by URL —
/// a relative path would resolve against whatever directory the editor happens to open the XML from.
/// </summary>
internal sealed record EditorLayerFile(string Name, string AbsolutePath);

/// <summary>
/// Marker color in the xmeml RGBA convention (0-255 per channel, alpha 255 opaque). The presets
/// mirror the palette video editors display, so an event kind maps to a color the user can
/// actually find again in Premiere or Resolve's marker list.
/// </summary>
internal readonly record struct EditorMarkerColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    internal static EditorMarkerColor RedPreset => new(255, 0, 0);
    internal static EditorMarkerColor OrangePreset => new(255, 128, 0);
    internal static EditorMarkerColor YellowPreset => new(255, 200, 0);
    internal static EditorMarkerColor GreenPreset => new(0, 200, 0);
    internal static EditorMarkerColor CyanPreset => new(0, 200, 220);
    internal static EditorMarkerColor BluePreset => new(64, 128, 255);
    internal static EditorMarkerColor PurplePreset => new(180, 0, 220);
    internal static EditorMarkerColor WhitePreset => new(255, 255, 255);
}

/// <summary>
/// One timeline event marker. <see cref="TimeMs"/> is relative to the start of the replay timeline,
/// the same clock the exported layer videos follow, so a kill at 90 seconds lands exactly on the
/// killfeed frame that shows it.
/// </summary>
internal sealed record EditorMarker(int TimeMs, string Name, string? Comment, EditorMarkerColor Color);

/// <summary>
/// Generates <c>marcas.xml</c>: an xmeml version 4 (Final Cut Pro 7 dialect) sequence document.
/// Version 4 rather than 5 is deliberate — it is the dialect Premiere Pro imports natively, and
/// DaVinci Resolve accepts it as well; nothing in version 5 is needed for static tracks and point
/// markers. Timeline markers are direct children of the sequence element, which is where every
/// importer looks for them (clipitem-level markers would travel with the media instead).
/// </summary>
internal static class EditorMarkerXml
{
    /// <summary>
    /// Builds the full document: XML declaration, <c>&lt;!DOCTYPE xmeml&gt;</c> and indented content.
    /// The sequence carries one video track per layer file, in the order given, all starting at
    /// frame zero — the three layers were rendered on the same timeline and must not be offset
    /// relative to each other. Markers are sorted by time so the editor's marker panel reads in
    /// chronological order regardless of how the event log was assembled.
    /// </summary>
    internal static string Build(
        string sequenceName,
        int width,
        int height,
        int fps,
        long durationMs,
        IReadOnlyList<EditorLayerFile> layers,
        IReadOnlyList<EditorMarker> markers)
    {
        if (string.IsNullOrWhiteSpace(sequenceName))
            throw new ArgumentException("Sequence name is required.", nameof(sequenceName));
        if (width <= 0 || height <= 0 || fps <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Video dimensions and FPS must be positive.");
        if (durationMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(durationMs), "Duration must be positive.");
        if (layers == null || layers.Count == 0)
            throw new ArgumentException("At least one layer file is required.", nameof(layers));
        foreach (EditorLayerFile layer in layers)
        {
            if (layer == null || string.IsNullOrWhiteSpace(layer.AbsolutePath))
                throw new ArgumentException("Every layer needs an absolute path.", nameof(layers));
        }

        long totalFrames = Math.Max(1, MillisecondsToFrames(durationMs, fps));

        var trackElements = new List<XElement>();
        for (int i = 0; i < layers.Count; i++)
        {
            trackElements.Add(BuildClipItem(layers[i], i + 1, totalFrames, width, height, fps));
        }

        var sequence = new XElement("sequence",
            new XAttribute("id", "sequence-1"),
            new XElement("name", sequenceName),
            new XElement("duration", totalFrames.ToString(CultureInfo.InvariantCulture)),
            RateElement(fps),
            new XElement("timecode",
                RateElement(fps),
                new XElement("string", "00:00:00:00"),
                new XElement("frame", "0"),
                new XElement("displayformat", "NDF")),
            new XElement("media",
                new XElement("video",
                    new XElement("format",
                        new XElement("samplecharacteristics",
                            RateElement(fps),
                            new XElement("width", width.ToString(CultureInfo.InvariantCulture)),
                            new XElement("height", height.ToString(CultureInfo.InvariantCulture)))),
                    trackElements)));

        if (markers != null)
        {
            foreach (EditorMarker marker in markers.Where(m => m != null).OrderBy(m => m.TimeMs))
            {
                sequence.Add(BuildMarker(marker, fps));
            }
        }

        var root = new XElement("xmeml", new XAttribute("version", "4"), sequence);

        // XDocument.Save cannot be used because StringWriter reports utf-16 in the declaration;
        // the file is always written as UTF-8, so the declaration is composed by hand.
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<!DOCTYPE xmeml>\n");
        sb.Append(root.ToString());
        sb.Append('\n');
        return sb.ToString();
    }

    /// <summary>
    /// Percent-encodes an absolute file system path into a <c>file:///</c> URL. Written by hand
    /// rather than delegated to <see cref="System.Uri"/> because Uri's treatment of DOS paths is
    /// platform-dependent, while the export must produce identical XML on every OS the studio
    /// tooling runs on. Everything outside the unreserved set (plus the path separators and the
    /// drive-letter colon) becomes UTF-8 percent-escapes, which is what Premiere itself writes.
    /// </summary>
    internal static string ToFileUrl(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath))
            throw new ArgumentException("Path is required.", nameof(absolutePath));

        string p = absolutePath.Replace('\\', '/');
        if (!p.StartsWith('/'))
            p = "/" + p;

        // Byte-level encoding over the UTF-8 representation: every URL-safe character is ASCII and
        // therefore encodes to itself, while every multi-byte sequence (including surrogate pairs,
        // which a char-by-char loop would tear apart) is uniformly percent-encoded.
        var sb = new StringBuilder("file://", p.Length + 16);
        foreach (byte b in Encoding.UTF8.GetBytes(p))
        {
            if (b < 0x80 && IsUrlSafe((char)b))
            {
                sb.Append((char)b);
                continue;
            }

            sb.Append('%');
            sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    private static bool IsUrlSafe(char c)
    {
        return c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')
            or '-' or '.' or '_' or '~' or '/' or ':';
    }

    private static XElement BuildClipItem(EditorLayerFile layer, int index, long totalFrames, int width, int height, int fps)
    {
        string frames = totalFrames.ToString(CultureInfo.InvariantCulture);
        return new XElement("track",
            new XElement("clipitem",
                new XAttribute("id", "clipitem-" + index.ToString(CultureInfo.InvariantCulture)),
                new XElement("name", layer.Name),
                new XElement("enabled", "TRUE"),
                new XElement("duration", frames),
                RateElement(fps),
                new XElement("start", "0"),
                new XElement("end", frames),
                new XElement("in", "0"),
                new XElement("out", frames),
                new XElement("file",
                    new XAttribute("id", "file-" + index.ToString(CultureInfo.InvariantCulture)),
                    new XElement("name", layer.Name),
                    new XElement("pathurl", ToFileUrl(layer.AbsolutePath)),
                    new XElement("duration", frames),
                    RateElement(fps),
                    new XElement("media",
                        new XElement("video",
                            new XElement("samplecharacteristics",
                                RateElement(fps),
                                new XElement("width", width.ToString(CultureInfo.InvariantCulture)),
                                new XElement("height", height.ToString(CultureInfo.InvariantCulture))))))));
    }

    /// <summary>
    /// Point marker: <c>out</c> is -1, the interchange format's sentinel for a single-frame marker
    /// (an out equal to in would be a zero-length range some importers clamp away entirely).
    /// Color travels as the marker/child color element with 0-255 RGBA channels, the encoding
    /// Final Cut Pro 7 introduced and both Premiere- and Resolve-oriented readers understand.
    /// </summary>
    private static XElement BuildMarker(EditorMarker marker, int fps)
    {
        long frame = MillisecondsToFrames(marker.TimeMs, fps);
        return new XElement("marker",
            new XElement("name", marker.Name ?? string.Empty),
            new XElement("comment", marker.Comment ?? string.Empty),
            new XElement("in", frame.ToString(CultureInfo.InvariantCulture)),
            new XElement("out", "-1"),
            new XElement("color",
                new XElement("red", marker.Color.Red.ToString(CultureInfo.InvariantCulture)),
                new XElement("green", marker.Color.Green.ToString(CultureInfo.InvariantCulture)),
                new XElement("blue", marker.Color.Blue.ToString(CultureInfo.InvariantCulture)),
                new XElement("alpha", marker.Color.Alpha.ToString(CultureInfo.InvariantCulture))));
    }

    private static XElement RateElement(int fps)
    {
        // ntsc FALSE is not cosmetic: TRUE would tell importers the timebase is drop-frame
        // 29.97-style timing, and every marker frame number would silently land early.
        return new XElement("rate",
            new XElement("timebase", fps.ToString(CultureInfo.InvariantCulture)),
            new XElement("ntsc", "FALSE"));
    }

    private static long MillisecondsToFrames(long ms, int fps)
    {
        // Round-half-away-from-zero would need Math.Floor(x+0.5) care with negatives; marker times
        // are never negative on a replay timeline, and nearest-frame rounding is what keeps a
        // marker visually glued to the frame the event was rendered on.
        return (long)Math.Floor((ms * (double)fps / 1000.0) + 0.5);
    }
}
