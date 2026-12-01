using System.Xml.Linq;
using HoryTweaks.Core.Video;
using Xunit;

namespace HoryTweaks.Tests.Video;

public class EditorMarkerXmlTests
{
    private static readonly EditorLayerFile[] Layers =
    [
        new EditorLayerFile("mapa.mov", @"C:\ReplaysHT\exports\pacote\mapa.mov"),
        new EditorLayerFile("killfeed.mov", @"C:\ReplaysHT\exports\pacote\killfeed.mov"),
        new EditorLayerFile("placar.mov", @"C:\ReplaysHT\exports\pacote\placar.mov")
    ];

    private static readonly EditorMarker[] Markers =
    [
        new EditorMarker(0, "Partida começou", "início da gravação do replay", EditorMarkerColor.GreenPreset),
        new EditorMarker(90_000, "Kill: Vermelho", "Vermelho matou Azul em Elétrica", EditorMarkerColor.RedPreset),
        new EditorMarker(150_500, "Reunião de emergência", null, EditorMarkerColor.YellowPreset)
    ];

    private static string BuildSample()
    {
        return EditorMarkerXml.Build(
            "HoryTweaks Replay 2026-10-13",
            width: 1920, height: 1080, fps: 30,
            durationMs: 600_000,
            Layers, Markers);
    }

    [Fact]
    public void Output_is_well_formed_xml_parseable_by_xdocument()
    {
        string xml = BuildSample();

        // Parse must not throw — this is the well-formedness gate.
        XDocument doc = XDocument.Parse(xml);
        Assert.Equal("xmeml", doc.Root!.Name.LocalName);
        Assert.Equal("4", doc.Root.Attribute("version")!.Value);
    }

    [Fact]
    public void Output_carries_declaration_and_doctype()
    {
        string xml = BuildSample();

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", xml);
        Assert.Contains("<!DOCTYPE xmeml>", xml);
    }

    [Fact]
    public void Sequence_declares_rate_timecode_and_format_ntsc_false()
    {
        XElement root = XDocument.Parse(BuildSample()).Root!;
        XElement sequence = root.Element("sequence")!;

        Assert.Equal("HoryTweaks Replay 2026-10-13", sequence.Element("name")!.Value);
        Assert.Equal("18000", sequence.Element("duration")!.Value); // 600 s * 30 fps
        Assert.Equal("30", sequence.Element("rate")!.Element("timebase")!.Value);
        Assert.Equal("FALSE", sequence.Element("rate")!.Element("ntsc")!.Value);

        XElement timecode = sequence.Element("timecode")!;
        Assert.Equal("00:00:00:00", timecode.Element("string")!.Value);
        Assert.Equal("0", timecode.Element("frame")!.Value);
        Assert.Equal("NDF", timecode.Element("displayformat")!.Value);
        // NTSC must never be TRUE for integer fps: it would reinterpret every frame number as drop-frame time.
        Assert.Equal("FALSE", timecode.Element("rate")!.Element("ntsc")!.Value);

        XElement format = sequence.Element("media")!.Element("video")!.Element("format")!;
        Assert.Equal("1920", format.Element("samplecharacteristics")!.Element("width")!.Value);
        Assert.Equal("1080", format.Element("samplecharacteristics")!.Element("height")!.Value);
    }

    [Fact]
    public void Three_layer_tracks_reference_the_mov_files_by_file_url()
    {
        XElement root = XDocument.Parse(BuildSample()).Root!;
        var tracks = root.Element("sequence")!.Element("media")!.Element("video")!
            .Elements("track").ToList();

        Assert.Equal(3, tracks.Count);

        string[] expectedNames = ["mapa.mov", "killfeed.mov", "placar.mov"];
        for (int i = 0; i < 3; i++)
        {
            XElement clipitem = tracks[i].Element("clipitem")!;
            Assert.Equal(expectedNames[i], clipitem.Element("name")!.Value);
            Assert.Equal("0", clipitem.Element("start")!.Value);
            Assert.Equal("18000", clipitem.Element("end")!.Value);
            Assert.Equal("0", clipitem.Element("in")!.Value);
            Assert.Equal("18000", clipitem.Element("out")!.Value);

            XElement file = clipitem.Element("file")!;
            string pathurl = file.Element("pathurl")!.Value;
            Assert.StartsWith("file:///", pathurl);
            Assert.EndsWith("pacote/" + expectedNames[i], pathurl);
        }
    }

    [Fact]
    public void Markers_are_sequence_children_sorted_with_frames_comment_and_color()
    {
        XElement root = XDocument.Parse(BuildSample()).Root!;
        var markers = root.Element("sequence")!.Elements("marker").ToList();

        Assert.Equal(3, markers.Count);

        // Input was already sorted; shuffle coverage lives in the ordering test below.
        Assert.Equal("Partida começou", markers[0].Element("name")!.Value);
        Assert.Equal("0", markers[0].Element("in")!.Value);
        Assert.Equal("-1", markers[0].Element("out")!.Value); // point marker sentinel

        Assert.Equal("Kill: Vermelho", markers[1].Element("name")!.Value);
        Assert.Equal("2700", markers[1].Element("in")!.Value); // 90 s * 30 fps
        Assert.Equal("Vermelho matou Azul em Elétrica", markers[1].Element("comment")!.Value);
        Assert.Equal("255", markers[1].Element("color")!.Element("red")!.Value);
        Assert.Equal("0", markers[1].Element("color")!.Element("green")!.Value);
        Assert.Equal("255", markers[1].Element("color")!.Element("alpha")!.Value);

        // 150.5 s * 30 fps = 4515 frames exactly.
        Assert.Equal("4515", markers[2].Element("in")!.Value);
        // Null comment degrades to empty element, not a missing one — importers key on position.
        Assert.Equal(string.Empty, markers[2].Element("comment")!.Value);
    }

    [Fact]
    public void Markers_input_out_of_order_still_emit_chronologically()
    {
        string xml = EditorMarkerXml.Build(
            "ordem", 1920, 1080, 30, 600_000, Layers,
            [Markers[2], Markers[0], Markers[1]]);

        var names = XDocument.Parse(xml).Root!.Element("sequence")!.Elements("marker")
            .Select(m => m.Element("name")!.Value).ToList();

        Assert.Equal(["Partida começou", "Kill: Vermelho", "Reunião de emergência"], names);
    }

    [Fact]
    public void Special_characters_in_names_and_comments_are_xml_escaped()
    {
        string xml = EditorMarkerXml.Build(
            "Sala <beta> & \"teste\"", 1920, 1080, 30, 60_000, Layers,
            [new EditorMarker(1000, "Kill <A&B> \"aspas\"", "comentário & <tags>", EditorMarkerColor.WhitePreset)]);

        // Must still parse — escaping is what XDocument is for.
        XElement root = XDocument.Parse(xml).Root!;
        Assert.Equal("Sala <beta> & \"teste\"", root.Element("sequence")!.Element("name")!.Value);

        XElement marker = root.Element("sequence")!.Element("marker")!;
        Assert.Equal("Kill <A&B> \"aspas\"", marker.Element("name")!.Value);
        Assert.Equal("comentário & <tags>", marker.Element("comment")!.Value);

        // And the raw text must show escaping, or downstream editors would break the same way.
        Assert.Contains("&lt;A&amp;B&gt;", xml);
    }

    [Fact]
    public void Pathurl_percent_encodes_spaces_and_non_ascii()
    {
        string url = EditorMarkerXml.ToFileUrl(@"C:\Users\Gabriel Araújo\Videos\match 1.mov");

        Assert.Equal("file:///C:/Users/Gabriel%20Ara%C3%BAjo/Videos/match%201.mov", url);
    }

    [Fact]
    public void Pathurl_handles_linux_absolute_paths()
    {
        Assert.Equal("file:///home/gabr/x.mov", EditorMarkerXml.ToFileUrl("/home/gabr/x.mov"));
    }

    [Fact]
    public void Validation_rejects_empty_layers_and_bad_geometry()
    {
        Assert.Throws<ArgumentException>(() => EditorMarkerXml.Build(
            "x", 1920, 1080, 30, 60_000, [], Markers));
        Assert.Throws<ArgumentOutOfRangeException>(() => EditorMarkerXml.Build(
            "x", 0, 1080, 30, 60_000, Layers, Markers));
        Assert.Throws<ArgumentOutOfRangeException>(() => EditorMarkerXml.Build(
            "x", 1920, 1080, 30, 0, Layers, Markers));
        Assert.Throws<ArgumentException>(() => EditorMarkerXml.Build(
            "", 1920, 1080, 30, 60_000, Layers, Markers));
    }

    [Fact]
    public void No_markers_produces_valid_sequence_without_marker_elements()
    {
        string xml = EditorMarkerXml.Build("limpo", 1920, 1080, 30, 60_000, Layers, []);

        XElement root = XDocument.Parse(xml).Root!;
        Assert.Empty(root.Element("sequence")!.Elements("marker"));
        Assert.Equal(3, root.Element("sequence")!.Element("media")!.Element("video")!.Elements("track").Count());
    }
}
