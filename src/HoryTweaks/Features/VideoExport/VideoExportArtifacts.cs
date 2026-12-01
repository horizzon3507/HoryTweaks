using System.Text;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using HoryTweaks.Core.Video;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Writes the editor metadata sidecars of one export. These artifacts are cheap and deterministic;
/// transparent video layers are intentionally a separate renderer feature, but markers, captions and
/// chapters already make the exported MP4 usable in Premiere, Resolve, CapCut and YouTube.
/// </summary>
internal static class VideoExportArtifacts
{
    internal static void Write(MatchRecord record, VideoExportOptions options, string exportFolder, string videoFileName)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(options);

        string videoPath = Path.GetFullPath(Path.Combine(exportFolder, videoFileName));
        int durationMs = Math.Max(1, options.DurationMs);

        var markers = BuildMarkers(record, options.StartMs, options.EndMs);
        string xml = EditorMarkerXml.Build(
            "HoryTweaks replay",
            options.Width,
            options.Height,
            options.Fps,
            durationMs,
            [new EditorLayerFile(videoFileName, videoPath)],
            markers);
        File.WriteAllText(Path.Combine(exportFolder, "marcas.xml"), xml, new UTF8Encoding(false));

        var captions = BuildCaptions(record, options.StartMs, options.EndMs);
        File.WriteAllText(Path.Combine(exportFolder, "legendas.srt"), EditorSrt.Build(captions), new UTF8Encoding(false));

        File.WriteAllText(Path.Combine(exportFolder, "capitulos-youtube.txt"), BuildShiftedChapters(record, options.StartMs, options.EndMs), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(exportFolder, "LEIA-ME.txt"), BuildReadme(videoFileName), new UTF8Encoding(false));
    }

    private static List<EditorMarker> BuildMarkers(MatchRecord record, int startMs, int endMs)
    {
        var name = MarkText.NameResolver(record, anonymize: false);
        var result = new List<EditorMarker>();
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.TimeMs < startMs || matchEvent.TimeMs > endMs)
                continue;

            string? text = matchEvent.Kind switch
            {
                MatchEventKind.Kill => MarkText.Kill(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.BodyReport => MarkText.BodyReport(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.EmergencyMeeting => MarkText.EmergencyMeeting(name, matchEvent.Actor),
                MatchEventKind.Ejected => MarkText.Ejected(name, matchEvent.Target),
                MatchEventKind.SabotageStart => MarkText.SabotageStart(matchEvent.Value),
                MatchEventKind.SabotageEnd => MarkText.SabotageEnd(matchEvent.Value),
                _ => null
            };

            if (text == null)
                continue;

            EditorMarkerColor color = matchEvent.Kind switch
            {
                MatchEventKind.Kill => EditorMarkerColor.RedPreset,
                MatchEventKind.BodyReport => EditorMarkerColor.OrangePreset,
                MatchEventKind.EmergencyMeeting => EditorMarkerColor.YellowPreset,
                MatchEventKind.Ejected => EditorMarkerColor.PurplePreset,
                MatchEventKind.SabotageStart => EditorMarkerColor.CyanPreset,
                _ => EditorMarkerColor.BluePreset
            };

            result.Add(new EditorMarker(Math.Max(0, matchEvent.TimeMs - startMs), text, null, color));
        }

        return result;
    }

    private static List<EditorCaption> BuildCaptions(MatchRecord record, int startMs, int endMs)
    {
        var name = MarkText.NameResolver(record, anonymize: false);
        var result = new List<EditorCaption>();
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.TimeMs < startMs || matchEvent.TimeMs > endMs)
                continue;

            string? text = matchEvent.Kind switch
            {
                MatchEventKind.Kill => MarkText.Kill(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.BodyReport => MarkText.BodyReport(name, matchEvent.Actor, matchEvent.Target),
                MatchEventKind.EmergencyMeeting => MarkText.EmergencyMeeting(name, matchEvent.Actor),
                MatchEventKind.Ejected => MarkText.Ejected(name, matchEvent.Target),
                MatchEventKind.ChatMessage when !string.IsNullOrWhiteSpace(matchEvent.Text) => $"{name(matchEvent.Actor)}: {matchEvent.Text}",
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(text))
            {
                result.Add(new EditorCaption(Math.Max(0, matchEvent.TimeMs - startMs), text));
            }
        }

        return result;
    }

    private static string BuildShiftedChapters(MatchRecord record, int startMs, int endMs)
    {
        var chapters = ChapterAnalysis.Build(record, anonymizeNames: false, out _);
        var shifted = new List<Chapter>();
        foreach (var chapter in chapters)
        {
            if (chapter.StartMs >= startMs && chapter.StartMs <= endMs)
            {
                shifted.Add(new Chapter(Math.Max(0, chapter.StartMs - startMs), chapter.Title));
            }
        }

        return ChapterAnalysis.FormatChapters(shifted);
    }

    private static string BuildReadme(string videoFileName)
    {
        // TODO(integration): localize generated editor-package documentation.
        return "HoryTweaks replay export\n" +
            "\n" +
            $"{videoFileName}: rendered replay video (no audio).\n" +
            "marcas.xml: xmeml sequence with the video and timeline markers for Premiere Pro or DaVinci Resolve.\n" +
            "legendas.srt: event and chat captions in export-relative time.\n" +
            "capitulos-youtube.txt: paste-ready YouTube chapters for the exported time range.\n" +
            "\n" +
            "Transparent overlay layers are not included in this export build.\n";
    }
}
