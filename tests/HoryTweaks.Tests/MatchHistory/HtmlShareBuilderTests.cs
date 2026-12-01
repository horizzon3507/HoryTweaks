using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Share;
using System.Text.Json;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class HtmlShareBuilderTests
{
    private static MatchPlayer Player(byte id, string name, int colorId) =>
        new(id, name, colorId, 1, false, false, false, MatchPlayerState.Alive, 0, 0, 0, "", "", "", "", "plate_x");

    private static MatchEvent Chat(int timeMs, byte actor, string text) =>
        new(timeMs, MatchEventKind.ChatMessage, actor, MatchIds.Unknown, 0, 0f, 0f, text);

    /// <summary>
    /// A small three-player match with one of the most common event kinds and chat that mentions
    /// names, so both the description writer and the anonymizer have something to bite into.
    /// </summary>
    private static MatchRecord SampleRecord() =>
        new(
            new DateTime(2025, 5, 6, 7, 8, 9, DateTimeKind.Utc),
            123_456,
            0,
            1f,
            false,
            false,
            1,
            true,
            [
                Player(0, "Zuleica", 0),
                Player(1, "Waldemar", 11),
                Player(2, "Xavierino", 17)
            ],
            [
                new MatchEvent(100, MatchEventKind.MatchStart, MatchIds.Unknown, MatchIds.Unknown, 0, 0f, 0f),
                new MatchEvent(1000, MatchEventKind.Kill, 0, 1, 0, 1.5f, -2.25f),
                new MatchEvent(2000, MatchEventKind.BodyReport, 2, 1, 0, 0f, 0f),
                new MatchEvent(2500, MatchEventKind.Vote, 0, MatchIds.Skipped, 0, 0f, 0f),
                new MatchEvent(2600, MatchEventKind.Vote, 2, 0, 0, 0f, 0f),
                new MatchEvent(3000, MatchEventKind.VentEnter, 0, MatchIds.Unknown, 0, 0f, 0f),
                Chat(3500, 1, "vi a Zuleica perto do Xavierino"),
                new MatchEvent(4000, MatchEventKind.Ejected, MatchIds.Unknown, 2, 0, 0f, 0f)
            ],
            [
                new MatchFrame(0, [new MatchPosition(0, 1.234f, -5.678f, MatchPositionFlags.None), new MatchPosition(1, -10.5f, 3f, MatchPositionFlags.Dead), new MatchPosition(2, 0f, 0f, MatchPositionFlags.Dead | MatchPositionFlags.InVent)]),
                new MatchFrame(200, [new MatchPosition(0, 1.3f, -5.6f, MatchPositionFlags.InVent), new MatchPosition(1, -10.4f, 3.1f, MatchPositionFlags.None)])
            ],
            new MatchSetup(1f, 1.5f, 1f, 25f, 2, true, false, 2, 1, 3),
            [new MatchCameraSample(0, 0f, 0f, 3f)],
            new MatchMapData([], []));

    private static string ExtractJson(string html)
    {
        const string marker = "const DATA = ";
        int start = html.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, "the data marker is missing from the generated page");
        start += marker.Length;
        int end = html.IndexOf('\n', start);
        Assert.True(end > start, "the data payload must fit in a single line");
        string line = html[start..end].TrimEnd('\r');
        Assert.EndsWith(";", line);
        return line[..^1];
    }

    private static JsonDocument ExtractData(string html)
    {
        return JsonDocument.Parse(ExtractJson(html));
    }

    [Fact]
    public void Output_is_a_complete_self_contained_html_document()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("lang=\"pt-BR\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"viewport\"", html, StringComparison.Ordinal);
        Assert.Contains("<canvas", html, StringComparison.Ordinal);
        Assert.EndsWith("</html>\n", html);

        // Not a single external reference: the page must render offline, straight out of a
        // messenger download, with nothing to phone home to.
        Assert.DoesNotContain("<script src", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("src=\"http", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"http", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@import", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("url(", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Embedded_json_parses_and_carries_the_match_metadata()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        using var data = ExtractData(html);
        var root = data.RootElement;

        Assert.Equal("Partida — The Skeld", root.GetProperty("title").GetString());
        Assert.Equal(123_456, root.GetProperty("durationMs").GetInt32());
        Assert.Equal(0, root.GetProperty("mapId").GetByte());
        Assert.Equal("The Skeld", root.GetProperty("mapName").GetString());
        Assert.False(root.GetProperty("flipX").GetBoolean());
        Assert.False(root.GetProperty("seek").GetBoolean());
        Assert.Equal(3, root.GetProperty("players").GetArrayLength());
        Assert.Equal(8, root.GetProperty("events").GetArrayLength());
        Assert.Equal(2, root.GetProperty("frames").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("mapImage").ValueKind);
    }

    [Fact]
    public void Player_entries_carry_id_name_and_official_hex_color()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        using var data = ExtractData(html);
        var players = data.RootElement.GetProperty("players");

        var first = players[0];
        Assert.Equal(0, first.GetProperty("id").GetByte());
        Assert.Equal("Zuleica", first.GetProperty("n").GetString());
        Assert.Equal("#C61111", first.GetProperty("c").GetString()); // Red

        Assert.Equal("#50F039", players[1].GetProperty("c").GetString()); // Lime
        Assert.Equal("#D76464", players[2].GetProperty("c").GetString()); // Coral
    }

    [Fact]
    public void Color_ids_outside_the_official_table_fall_back_to_a_neutral_color()
    {
        var record = SampleRecord() with
        {
            Players = [Player(0, "Zuleica", 99), Player(1, "Waldemar", -1)]
        };

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));
        var players = data.RootElement.GetProperty("players");

        Assert.Equal("#8E9AAF", players[0].GetProperty("c").GetString());
        Assert.Equal("#8E9AAF", players[1].GetProperty("c").GetString());
    }

    [Fact]
    public void Frames_are_flat_arrays_with_time_then_four_integers_per_player()
    {
        using var data = ExtractData(HtmlShareBuilder.Build(SampleRecord(), null, false, false));
        var frames = data.RootElement.GetProperty("frames");

        var frame0 = frames[0].EnumerateArray().Select(v => v.GetInt32()).ToArray();
        Assert.Equal(1 + 3 * 4, frame0.Length); // time plus three players
        Assert.Equal(0, frame0[0]);
        // Player 0 at (1.234, -5.678) alive: id, x*100 rounded, y*100 rounded, bits 0.
        Assert.Equal([0, 123, -568, 0], frame0[1..5]);
        // Player 1 dead: bit 1. Player 2 dead in vent: bits 1+2 = 3.
        Assert.Equal([1, -1050, 300, 1], frame0[5..9]);
        Assert.Equal([2, 0, 0, 3], frame0[9..13]);

        var frame1 = frames[1].EnumerateArray().Select(v => v.GetInt32()).ToArray();
        Assert.Equal(200, frame1[0]);
        Assert.Equal(2, frame1[4]); // player 0 in vent: bit 2
    }

    [Fact]
    public void Event_descriptions_are_written_in_pt_br()
    {
        using var data = ExtractData(HtmlShareBuilder.Build(SampleRecord(), null, false, false));
        var texts = data.RootElement.GetProperty("events").EnumerateArray()
            .Select(e => (T: e.GetProperty("t").GetInt32(), X: e.GetProperty("x").GetString()!))
            .ToList();

        Assert.Equal((100, "A partida começou"), texts[0]);
        Assert.Equal((1000, "Zuleica matou Waldemar"), texts[1]);
        Assert.Equal((2000, "Xavierino reportou o corpo de Waldemar"), texts[2]);
        Assert.Equal((2500, "Zuleica pulou o voto"), texts[3]);
        Assert.Equal((2600, "Xavierino votou em Zuleica"), texts[4]);
        Assert.Equal((3000, "Zuleica entrou em um duto"), texts[5]);
        Assert.Equal((3500, "Waldemar: vi a Zuleica perto do Xavierino"), texts[6]);
        Assert.Equal((4000, "Xavierino foi ejetado"), texts[7]);
    }

    [Fact]
    public void Every_event_kind_gets_a_real_description()
    {
        var events = Enum.GetValues<MatchEventKind>()
            .Select((kind, i) => new MatchEvent(i * 100, kind, 0, 1, (int)MatchSystemKind.SecurityCameras, 0f, 0f, kind == MatchEventKind.ChatMessage ? "oi" : null))
            .ToArray();
        var record = SampleRecord() with { Events = events };

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));
        var texts = data.RootElement.GetProperty("events").EnumerateArray()
            .Select(e => e.GetProperty("x").GetString()!)
            .ToList();

        Assert.Equal(events.Length, texts.Count);
        Assert.DoesNotContain("Algo aconteceu", texts);
        Assert.All(texts, text => Assert.False(string.IsNullOrWhiteSpace(text)));
    }

    [Fact]
    public void Hide_names_leaks_no_real_name_anywhere_in_the_final_html()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, hideNames: true, hideChat: false);

        Assert.DoesNotContain("Zuleica", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Waldemar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Xavierino", html, StringComparison.Ordinal);
        Assert.Contains("Player 1", html, StringComparison.Ordinal);

        // Not even inside the JSON payload, checked field by field after parsing.
        using var data = ExtractData(html);
        foreach (var player in data.RootElement.GetProperty("players").EnumerateArray())
            Assert.StartsWith("Player ", player.GetProperty("n").GetString()!);
        foreach (var matchEvent in data.RootElement.GetProperty("events").EnumerateArray())
        {
            string text = matchEvent.GetProperty("x").GetString()!;
            Assert.DoesNotContain("Zuleica", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Waldemar", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Xavierino", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Hide_names_rewrites_mentions_inside_chat_and_descriptions()
    {
        using var data = ExtractData(HtmlShareBuilder.Build(SampleRecord(), null, hideNames: true, hideChat: false));
        var texts = data.RootElement.GetProperty("events").EnumerateArray()
            .Select(e => e.GetProperty("x").GetString()!)
            .ToList();

        // ids 0, 1, 2 sort into Player 1, 2, 3 — so Zuleica is Player 1, Waldemar Player 2,
        // Xavierino Player 3, in descriptions and inside the chat message itself alike.
        Assert.Contains("Player 1 matou Player 2", texts);
        Assert.Contains("Player 2: vi a Player 1 perto do Player 3", texts);
        Assert.Contains("Player 3 foi ejetado", texts);
    }

    [Fact]
    public void Hide_chat_removes_chat_events_and_their_content_completely()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, hideNames: false, hideChat: true);

        Assert.DoesNotContain("vi a Zuleica perto do Xavierino", html, StringComparison.Ordinal);

        using var data = ExtractData(html);
        var texts = data.RootElement.GetProperty("events").EnumerateArray()
            .Select(e => e.GetProperty("x").GetString()!)
            .ToList();
        Assert.Equal(7, texts.Count); // eight events minus the chat message
        Assert.DoesNotContain(texts, text => text.StartsWith("Waldemar:", StringComparison.Ordinal));
        // Names elsewhere survive: only the conversation is gone.
        Assert.Contains("Zuleica matou Waldemar", texts);
    }

    [Fact]
    public void Names_and_chat_survive_intact_when_nothing_is_hidden()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        Assert.Contains("Zuleica", html, StringComparison.Ordinal);
        Assert.Contains("vi a Zuleica perto do Xavierino", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Nasty_strings_cannot_break_out_of_the_script_element()
    {
        const string nasty = "</script><script>alert('xss')</script><img src=x onerror=alert(1)> \"aspas\" \n quebra\nlinha 🚀 çãõ";
        var record = SampleRecord() with
        {
            Players = [Player(0, "Zuleica", 0), Player(1, nasty, 1)],
            Events = [Chat(100, 0, nasty)]
        };

        string html = HtmlShareBuilder.Build(record, null, false, false);
        string json = ExtractJson(html);

        // The escaping rule is absolute: no '<' of any kind survives inside the payload, so the
        // HTML parser can never see a closing tag born from user content.
        Assert.DoesNotContain("<", json, StringComparison.Ordinal);

        // The document still parses as JSON and the payload round-trips byte for byte.
        using var data = JsonDocument.Parse(json);
        Assert.Equal(nasty, data.RootElement.GetProperty("players")[1].GetProperty("n").GetString());
        Assert.Equal("Zuleica: " + nasty, data.RootElement.GetProperty("events")[0].GetProperty("x").GetString());

        // One script element in the template, one closing tag: nothing added by the content.
        Assert.Equal(1, CountOccurrences(html, "</script"));
        Assert.Equal(1, CountOccurrences(html, "<script>"));
    }

    [Fact]
    public void Transport_controls_are_present_in_pt_br()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        Assert.Contains("id=\"play\"", html, StringComparison.Ordinal);
        Assert.Contains("Reproduzir ou pausar", html, StringComparison.Ordinal);
        Assert.Contains(">1×<", html, StringComparison.Ordinal);
        Assert.Contains(">2×<", html, StringComparison.Ordinal);
        Assert.Contains(">4×<", html, StringComparison.Ordinal);
        Assert.Contains("type=\"range\"", html, StringComparison.Ordinal);
        Assert.Contains("Barra de tempo", html, StringComparison.Ordinal);
        Assert.Contains("id=\"clock\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"evento\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Playback_rules_match_the_reference_player()
    {
        string html = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        // Interpolation mirrors MatchPlayback: snap (no slide) beyond 2.5 world units — 250 in the
        // centi-units the payload travels in — and whenever the flag bits change.
        Assert.Contains("250 * 250", html, StringComparison.Ordinal);
        Assert.Contains("b[j + 3] === bits", html, StringComparison.Ordinal);
        // Dead bit 1 crossed out, in-vent bit 2 not drawn, three-second event box.
        Assert.Contains("p.bits & 2", html, StringComparison.Ordinal);
        Assert.Contains("p.bits & 1", html, StringComparison.Ordinal);
        Assert.Contains("EVBOX = 3000", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Map_image_is_embedded_as_a_data_uri_when_provided()
    {
        string withImage = HtmlShareBuilder.Build(SampleRecord(), "iVBORw0KGgoAAAA", false, false);
        string without = HtmlShareBuilder.Build(SampleRecord(), null, false, false);

        Assert.Contains("data:image/png;base64,iVBORw0KGgoAAAA", withImage, StringComparison.Ordinal);
        Assert.DoesNotContain("data:image", without, StringComparison.Ordinal);
    }

    [Fact]
    public void Hide_and_seek_matches_get_their_own_title()
    {
        var seek0 = SampleRecord() with { HideAndSeek = true };

        using var data = ExtractData(HtmlShareBuilder.Build(seek0, null, false, false));

        Assert.Equal("Esconde-esconde — The Skeld", data.RootElement.GetProperty("title").GetString());
        Assert.True(data.RootElement.GetProperty("seek").GetBoolean());
    }

    [Fact]
    public void Unknown_map_ids_degrade_to_a_numbered_label()
    {
        var record = SampleRecord() with { MapId = 42 };

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));

        Assert.Equal("Mapa 42", data.RootElement.GetProperty("mapName").GetString());
    }

    [Fact]
    public void Tolerates_pre_v3_records_without_setup_camera_or_map_data()
    {
        var record = new MatchRecord(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            60_000,
            2,
            1f,
            false,
            false,
            1,
            true,
            [Player(0, "Zuleica", 0)],
            [new MatchEvent(100, MatchEventKind.Kill, 0, 1, 0, 0f, 0f)],
            []);

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));

        Assert.Equal("Polus", data.RootElement.GetProperty("mapName").GetString());
        Assert.Empty(data.RootElement.GetProperty("frames").EnumerateArray());
        Assert.Single(data.RootElement.GetProperty("events").EnumerateArray());
    }

    [Fact]
    public void Empty_match_with_no_events_or_players_still_builds()
    {
        var record = new MatchRecord(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            0,
            0,
            1f,
            false,
            false,
            0,
            false,
            [],
            [],
            []);

        string html = HtmlShareBuilder.Build(record, null, false, false);

        using var data = ExtractData(html);
        Assert.Empty(data.RootElement.GetProperty("players").EnumerateArray());
        Assert.Empty(data.RootElement.GetProperty("events").EnumerateArray());
    }

    [Fact]
    public void Chat_message_with_null_text_does_not_break_the_description()
    {
        var record = SampleRecord() with
        {
            Events = [new MatchEvent(100, MatchEventKind.ChatMessage, 0, MatchIds.Unknown, 0, 0f, 0f, null)]
        };

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));

        Assert.Equal("Zuleica: ", data.RootElement.GetProperty("events")[0].GetProperty("x").GetString());
    }

    [Fact]
    public void System_use_events_name_the_system_in_pt_br()
    {
        var record = SampleRecord() with
        {
            Events =
            [
                new MatchEvent(100, MatchEventKind.SystemUseStart, 0, MatchIds.Unknown, (int)MatchSystemKind.SecurityCameras, 0f, 0f),
                new MatchEvent(200, MatchEventKind.SystemUseEnd, 0, MatchIds.Unknown, (int)MatchSystemKind.Vitals, 0f, 0f),
                new MatchEvent(300, MatchEventKind.Protect, 1, 2, 0, 0f, 0f),
                new MatchEvent(400, MatchEventKind.Shapeshift, 0, 2, 0, 0f, 0f),
                new MatchEvent(500, MatchEventKind.Disconnect, 1, MatchIds.Unknown, 0, 0f, 0f),
                new MatchEvent(600, MatchEventKind.EmergencyMeeting, 2, MatchIds.Unknown, 0, 0f, 0f)
            ]
        };

        using var data = ExtractData(HtmlShareBuilder.Build(record, null, false, false));
        var texts = data.RootElement.GetProperty("events").EnumerateArray()
            .Select(e => e.GetProperty("x").GetString()!)
            .ToList();

        Assert.Equal("Zuleica começou a usar as câmeras de segurança", texts[0]);
        Assert.Equal("Zuleica parou de usar o painel de vitais", texts[1]);
        Assert.Equal("Waldemar protegeu Xavierino", texts[2]);
        Assert.Equal("Zuleica se transformou em Xavierino", texts[3]);
        Assert.Equal("Waldemar desconectou", texts[4]);
        Assert.Equal("Xavierino convocou uma reunião de emergência", texts[5]);
    }

    [Fact]
    public void Started_date_is_serialized_for_the_browser_to_localize()
    {
        using var data = ExtractData(HtmlShareBuilder.Build(SampleRecord(), null, false, false));

        string started = data.RootElement.GetProperty("started").GetString()!;
        Assert.True(DateTime.TryParse(started, out _), $"expected a parseable date, got '{started}'");
        Assert.StartsWith("2025-05-06", started, StringComparison.Ordinal);
    }

    [Fact]
    public void Building_twice_produces_byte_identical_output()
    {
        // Share files get compared and deduplicated by their bytes; the builder must be a pure
        // function of the record, with no timestamps or random ordering of its own.
        string first = HtmlShareBuilder.Build(SampleRecord(), null, true, true);
        string second = HtmlShareBuilder.Build(SampleRecord(), null, true, true);

        Assert.Equal(first, second);
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        int count = 0;
        int index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }
}
