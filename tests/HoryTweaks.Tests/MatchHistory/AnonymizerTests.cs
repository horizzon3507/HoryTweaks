using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Share;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

/// <summary>
/// Privacy tests for <see cref="MatchAnonymizer"/>. Several of them sweep the fully serialized
/// output rather than individual fields because a share file leaks wherever it leaks — the only
/// question that matters is whether the real name appears anywhere in the bytes that leave the machine.
/// </summary>
public class AnonymizerTests
{
    private static MatchPlayer Player(byte id, string name, string namePlate = "plate_x") =>
        new(id, name, 3, 1, false, false, false, MatchPlayerState.Alive, 0, 0, 0, "hat_a", "skin_b", "visor_c", "pet_d", namePlate);

    private static MatchEvent Chat(int timeMs, byte actor, string text) =>
        new(timeMs, MatchEventKind.ChatMessage, actor, MatchIds.Unknown, 0, 0f, 0f, text);

    private static MatchRecord Rec(MatchPlayer[] players, MatchEvent[] events) =>
        new(
            new DateTime(2025, 5, 6, 7, 8, 9, DateTimeKind.Utc),
            120_000,
            0,
            1f,
            false,
            false,
            1,
            true,
            players,
            events,
            [new MatchFrame(0, [new MatchPosition(0, 1f, 2f, MatchPositionFlags.None)])],
            new MatchSetup(1f, 1.5f, 1f, 25f, 2, true, false, 2, 1, 3),
            [new MatchCameraSample(0, 0f, 0f, 3f)],
            new MatchMapData([new MatchRoomData("Cafeteria", [0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f])], [new MatchTaskData("FixWiring", 1f, 1f)]));

    private static readonly JsonSerializerOptions InspectionSerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string SerializeForInspection(MatchRecord record)
    {
        // The same bytes a share file carries: codec output, decompressed so the sweep reads
        // every JSON string exactly as it will be persisted. JSON may represent non-ASCII text as
        // \uXXXX escapes without changing the string, so normalize through a parse/reserialize
        // round trip; privacy is a property of the decoded content, not of one valid JSON encoding.
        byte[] encoded = MatchRecordCodec.Encode(record);
        using var input = new MemoryStream(encoded, writable: false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var document = JsonDocument.Parse(gzip);
        return JsonSerializer.Serialize(document.RootElement, InspectionSerializerOptions);
    }

    private static void AssertNameAbsent(string serialized, string name)
    {
        Assert.False(serialized.Contains(name, StringComparison.Ordinal), $"expected no trace of '{name}' in the serialized output");
    }

    [Fact]
    public void Nothing_hidden_returns_the_original_instance()
    {
        var record = Rec([Player(0, "Zuleica")], []);

        var result = MatchAnonymizer.Anonymize(record, hideNames: false, hideChat: false);

        Assert.Same(record, result);
    }

    [Fact]
    public void Hide_names_numbers_players_in_player_id_order_not_list_order()
    {
        var record = Rec(
            [Player(7, "Waldemar"), Player(0, "Zuleica"), Player(3, "Xavierino")],
            []);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        // List order is preserved; only the numbering follows the ids.
        Assert.Equal([7, 0, 3], result.Players.Select(p => p.Id).ToArray());
        Assert.Equal("Player 3", result.Players[0].Name); // id 7
        Assert.Equal("Player 1", result.Players[1].Name); // id 0
        Assert.Equal("Player 2", result.Players[2].Name); // id 3
    }

    [Fact]
    public void Hide_names_strips_nameplates_but_keeps_the_other_cosmetics()
    {
        var record = Rec([Player(2, "Zuleica", "plate_rare")], []);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("", result.Players[0].NamePlateId);
        Assert.Equal("hat_a", result.Players[0].HatId);
        Assert.Equal("skin_b", result.Players[0].SkinId);
        Assert.Equal("visor_c", result.Players[0].VisorId);
        Assert.Equal("pet_d", result.Players[0].PetId);
    }

    [Fact]
    public void Hide_names_keeps_nameplates_when_not_requested()
    {
        var record = Rec([Player(2, "Zuleica", "plate_rare")], [Chat(100, 2, "oi")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: false, hideChat: true);

        Assert.Equal("plate_rare", result.Players[0].NamePlateId);
        Assert.Equal("Zuleica", result.Players[0].Name);
    }

    [Fact]
    public void Anonymize_never_mutates_the_original_record()
    {
        var record = Rec(
            [Player(0, "Zuleica", "plate_rare")],
            [Chat(100, 0, "Zuleica viu tudo")]);

        MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: true);

        Assert.Equal("Zuleica", record.Players[0].Name);
        Assert.Equal("plate_rare", record.Players[0].NamePlateId);
        var originalEvent = Assert.Single(record.Events);
        Assert.Equal("Zuleica viu tudo", originalEvent.Text);
    }

    [Fact]
    public void Hide_names_replaces_exact_mentions_in_chat_text()
    {
        var record = Rec(
            [Player(0, "Zuleica"), Player(1, "Waldemar")],
            [Chat(100, 1, "Zuleica viu o Waldemar na elétrica, juro que foi a Zuleica")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1 viu o Player 2 na elétrica, juro que foi a Player 1", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_prefers_the_longest_name_when_one_contains_the_other()
    {
        // "Ana" is a prefix of "Anabela": a naive shorter-first replacement would turn
        // "Anabela viu" into "Player 2bela viu", corrupting the message and leaking the tail.
        var record = Rec(
            [Player(0, "Anabela"), Player(4, "Ana")],
            [Chat(100, 0, "Anabela viu Ana sair do duto"), Chat(200, 1, "Ana e Anabela estavam juntas")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1 viu Player 2 sair do duto", result.Events[0].Text);
        Assert.Equal("Player 2 e Player 1 estavam juntas", result.Events[1].Text);
    }

    [Fact]
    public void Hide_names_respects_word_boundaries()
    {
        var record = Rec(
            [Player(0, "Ana")],
            [Chat(100, 0, "AnaBela e Ananás não são menções; mas Ana, sim! E (Ana) e Ana7 e _Ana e Ana_ e viAna")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        // AnaBela/Ananás: longer words, not mentions. Ana7/_Ana/Ana_/viAna: alphanumeric or
        // underscore on one side, still not mentions. The rest are surrounded by punctuation
        // or whitespace.
        Assert.Equal("AnaBela e Ananás não são menções; mas Player 1, sim! E (Player 1) e Ana7 e _Ana e Ana_ e viAna", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_is_case_sensitive()
    {
        var record = Rec(
            [Player(0, "Zuleica")],
            [Chat(100, 0, "zuleica minúscula não é menção, Zuleica é")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("zuleica minúscula não é menção, Player 1 é", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_handles_regex_metacharacters_in_names_literally()
    {
        var record = Rec(
            [Player(0, "+Ana*"), Player(1, "Waldemar")],
            [Chat(100, 0, "+Ana* matou na frente de todo mundo")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1 matou na frente de todo mundo", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_handles_accented_and_emoji_names()
    {
        var record = Rec(
            [Player(0, "Jogador Áçúcar 🚀")],
            [Chat(100, 0, "Jogador Áçúcar 🚀 viu o corpo")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1 viu o corpo", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_replaces_mentions_in_text_of_any_event_kind_not_only_chat()
    {
        // Text payloads beyond chat do not exist today, but if a future event kind carries one,
        // the replacement must already cover it — privacy cannot wait for the kind to ship.
        var record = Rec(
            [Player(0, "Zuleica")],
            [new MatchEvent(100, MatchEventKind.Kill, 0, 1, 0, 0f, 0f, "Zuleica atacou aqui")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1 atacou aqui", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_collapses_duplicate_names_to_the_lowest_id_replacement()
    {
        var record = Rec(
            [Player(2, "Zuleica"), Player(5, "Zuleica")],
            [Chat(100, 2, "Zuleica falou")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        // id 2 sorts before id 5, so id 2 is Player 1 and wins the ambiguous mention.
        Assert.Equal("Player 1", result.Players[0].Name);
        Assert.Equal("Player 2", result.Players[1].Name);
        Assert.Equal("Player 1 falou", result.Events[0].Text);
    }

    [Fact]
    public void Hide_names_tolerates_empty_player_names()
    {
        var record = Rec(
            [Player(0, ""), Player(1, "Zuleica")],
            [Chat(100, 1, "Zuleica ao lado de ninguém")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        // id 0 sorts before id 1, so the empty-named player is Player 1 and Zuleica is Player 2.
        Assert.Equal("Player 2 ao lado de ninguém", result.Events[0].Text);
        Assert.Equal("Player 1", result.Players[0].Name);
        Assert.Equal("Player 2", result.Players[1].Name);
    }

    [Fact]
    public void Hide_chat_removes_every_chat_event_and_keeps_the_rest()
    {
        var record = Rec(
            [Player(0, "Zuleica")],
            [
                new MatchEvent(50, MatchEventKind.MatchStart, MatchIds.Unknown, MatchIds.Unknown, 0, 0f, 0f),
                Chat(100, 0, "segredo de quem joga"),
                new MatchEvent(150, MatchEventKind.Kill, 0, 1, 0, 1f, 2f),
                Chat(200, 0, "outra mensagem"),
                new MatchEvent(250, MatchEventKind.VentEnter, 0, MatchIds.Unknown, 0, 0f, 0f)
            ]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: false, hideChat: true);

        Assert.Equal(3, result.Events.Count);
        Assert.DoesNotContain(result.Events, matchEvent => matchEvent.Kind == MatchEventKind.ChatMessage);
        Assert.Equal(MatchEventKind.MatchStart, result.Events[0].Kind);
        Assert.Equal(MatchEventKind.Kill, result.Events[1].Kind);
        Assert.Equal(MatchEventKind.VentEnter, result.Events[2].Kind);
    }

    [Fact]
    public void Hide_chat_with_hide_names_leaks_neither_names_nor_chat_text()
    {
        var record = Rec(
            [Player(0, "Zuleica"), Player(1, "Waldemar")],
            [
                Chat(100, 0, "Waldemar é suspeito, disse Zuleica"),
                Chat(200, 1, "frase marcante: o impostor sou eu, Waldemar"),
                new MatchEvent(150, MatchEventKind.Kill, 1, 0, 0, 0f, 0f)
            ]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: true);
        string serialized = SerializeForInspection(result);

        AssertNameAbsent(serialized, "Zuleica");
        AssertNameAbsent(serialized, "Waldemar");
        AssertNameAbsent(serialized, "suspeito");
        AssertNameAbsent(serialized, "frase marcante");
        Assert.Empty(result.Events.Where(e => e.Kind == MatchEventKind.ChatMessage));
    }

    [Fact]
    public void Hide_names_without_hiding_chat_leaks_no_name_anywhere_in_the_serialized_output()
    {
        var record = Rec(
            [Player(0, "Zuleica"), Player(1, "Waldemar"), Player(2, "Xavierino")],
            [
                Chat(100, 0, "Waldemar saiu da elétrica e Xavierino viu"),
                Chat(200, 1, "Zuleica, Waldemar e Xavierino votaram juntos"),
                new MatchEvent(300, MatchEventKind.Kill, 2, 0, 0, 0f, 0f, "Xavierino atacou Zuleica aqui")
            ]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);
        string serialized = SerializeForInspection(result);

        AssertNameAbsent(serialized, "Zuleica");
        AssertNameAbsent(serialized, "Waldemar");
        AssertNameAbsent(serialized, "Xavierino");
        Assert.Contains("Player", serialized);
        // The chat itself survives: only the names inside it are gone.
        Assert.Contains("saiu da elétrica", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void Hide_names_sweeps_a_full_length_record_with_no_leak()
    {
        // Ten players, heavy chat cross-referencing every name: the sweep scans the complete
        // serialized document, because a leak hiding in any single field still counts.
        string[] names = ["Zuleica", "Waldemar", "Xavierino", "Yolanda", "Quintino", "Zoroastro", "Ursulina", "Tibúrcio", "Sebastiana", "Rosalva"];
        var players = names.Select((name, i) => Player((byte)i, name)).ToArray();
        var rng = new Random(7);
        var events = new List<MatchEvent>();
        for (int i = 0; i < 200; i++)
        {
            string a = names[rng.Next(names.Length)];
            string b = names[rng.Next(names.Length)];
            events.Add(Chat(i * 500, (byte)rng.Next(10), $"{a} disse que viu {b} perto de {a}"));
        }

        var frames = Enumerable.Range(0, 100)
            .Select(f => new MatchFrame(f * 200, players.Select(p => new MatchPosition(p.Id, f * 0.01f + p.Id, -p.Id, MatchPositionFlags.None)).ToList()))
            .ToList();
        var record = new MatchRecord(
            new DateTime(2025, 5, 6, 7, 8, 9, DateTimeKind.Utc),
            120_000,
            4,
            1f,
            false,
            false,
            1,
            true,
            players,
            events,
            frames,
            new MatchSetup(1f, 1.5f, 1f, 25f, 2, true, false, 2, 1, 3),
            [new MatchCameraSample(0, 0f, 0f, 3f)],
            new MatchMapData([], []));

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);
        string serialized = SerializeForInspection(result);

        foreach (string name in names)
            AssertNameAbsent(serialized, name);

        // Sanity: the replacements really are there, ten of them.
        for (int i = 1; i <= 10; i++)
            Assert.Contains($"Player {i}", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void Numbering_is_deterministic_across_independent_invocations()
    {
        var record = Rec(
            [Player(9, "Zuleica"), Player(1, "Waldemar")],
            [Chat(100, 0, "Waldemar e Zuleica")]);

        var first = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);
        var second = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal(first.Players.Select(p => p.Name), second.Players.Select(p => p.Name));
        Assert.Equal(first.Events[0].Text, second.Events[0].Text);
        // id 1 < id 9, so Waldemar is Player 1 and Zuleica is Player 2.
        Assert.Equal("Player 1 e Player 2", first.Events[0].Text);
    }

    [Fact]
    public void Mention_at_the_very_start_and_end_of_text_is_replaced()
    {
        var record = Rec(
            [Player(0, "Zuleica")],
            [Chat(100, 0, "Zuleica"), Chat(200, 0, "foi Zuleica")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Equal("Player 1", result.Events[0].Text);
        Assert.Equal("foi Player 1", result.Events[1].Text);
    }

    [Fact]
    public void Null_and_empty_texts_pass_through_untouched()
    {
        var record = Rec(
            [Player(0, "Zuleica")],
            [
                new MatchEvent(100, MatchEventKind.Kill, 0, 1, 0, 0f, 0f),
                new MatchEvent(200, MatchEventKind.Kill, 0, 1, 0, 0f, 0f, "")
            ]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: false);

        Assert.Null(result.Events[0].Text);
        Assert.Equal("", result.Events[1].Text);
    }

    [Fact]
    public void ReplaceMentions_standalone_covers_overlapping_candidates()
    {
        // Order of the input list must not matter: the longest match wins either way.
        var entries = new List<(string, string)> { ("Ana", "P1"), ("Anabela", "P2") };
        var reversed = new List<(string, string)> { ("Anabela", "P2"), ("Ana", "P1") };

        Assert.Equal("P2 e P1", MatchAnonymizer.ReplaceMentions("Anabela e Ana", entries));
        Assert.Equal("P2 e P1", MatchAnonymizer.ReplaceMentions("Anabela e Ana", reversed));
    }

    [Fact]
    public void Hide_chat_returns_record_with_same_players_when_names_not_hidden()
    {
        var record = Rec([Player(0, "Zuleica")], [Chat(100, 0, "oi")]);

        var result = MatchAnonymizer.Anonymize(record, hideNames: false, hideChat: true);

        Assert.Equal(record.Players, result.Players);
        Assert.Empty(result.Events);
        // Metadata flows through untouched.
        Assert.Equal(record.StartedUtc, result.StartedUtc);
        Assert.Equal(record.DurationMs, result.DurationMs);
        Assert.Equal(record.Setup, result.Setup);
        Assert.Equal(record.MapData, result.MapData);
        Assert.Equal(record.Frames, result.Frames);
    }
}
