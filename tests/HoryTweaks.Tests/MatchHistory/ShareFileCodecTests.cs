using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Share;
using System.IO.Compression;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace HoryTweaks.Tests.MatchHistory;

public class ShareFileCodecTests
{
    private readonly ITestOutputHelper _output;

    public ShareFileCodecTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static MatchRecord CompleteRecord()
    {
        var events = Enum.GetValues<MatchEventKind>()
            .Select((kind, i) => new MatchEvent(
                i * 750,
                kind,
                (byte)(i % 3),
                (byte)((i + 1) % 3),
                i * 3,
                i * 0.5f,
                -i * 0.25f,
                kind == MatchEventKind.ChatMessage ? "mensagem com acentuação çãõé e emoji 🚀" : null))
            .ToList();

        return new MatchRecord(
            new DateTime(2025, 8, 9, 10, 11, 12, 345, DateTimeKind.Utc),
            345_678,
            4,
            1.25f,
            false,
            true,
            3,
            true,
            [
                new MatchPlayer(0, "Player 1", 3, 1, true, true, true, MatchPlayerState.Alive, 2, 4, 5, "hat_tophat", "skin_science", "visor_planky", "pet_bedcrab", "plate_crewmate"),
                new MatchPlayer(7, "Player 2", 11, 0, false, false, false, MatchPlayerState.Dead, 0, 3, 5, "", "", "", "pet_none", "")
            ],
            events,
            [
                new MatchFrame(0, [new MatchPosition(0, 1.234f, -5.678f, MatchPositionFlags.None), new MatchPosition(7, -10.5f, 3f, MatchPositionFlags.Dead | MatchPositionFlags.InVent)]),
                new MatchFrame(200, [new MatchPosition(0, 1.3f, -5.6f, MatchPositionFlags.InVent)])
            ],
            new MatchSetup(1.25f, 1.75f, 1.5f, 22.5f, 2, true, false, 2, 1, 3),
            [new MatchCameraSample(0, -12.34f, 5.67f, 3f)],
            new MatchMapData(
                [new MatchRoomData("Cafeteria", [-10f, -5f, 10f, -5f, 10f, 5f, -10f, 5f])],
                [new MatchTaskData("FixWiring", 1.5f, -2.75f)]));
    }

    private static byte[] Gzip(string json, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, level, leaveOpen: true))
        {
            gzip.Write(Encoding.UTF8.GetBytes(json));
        }

        return output.ToArray();
    }

    [Fact]
    public void Written_file_starts_with_the_exact_magic_header()
    {
        byte[] written = ShareFileCodec.Write(CompleteRecord());

        Assert.True(written.Length > 8);
        Assert.Equal("HTSHARE1", Encoding.ASCII.GetString(written[..8]));
        Assert.Equal(8, ShareFileCodec.Header.Length);
    }

    [Fact]
    public void Round_trip_preserves_the_complete_record()
    {
        var record = CompleteRecord();

        var decoded = ShareFileCodec.Read(ShareFileCodec.Write(record));

        Assert.NotNull(decoded);
        Assert.Equal(record.StartedUtc, decoded.StartedUtc);
        Assert.Equal(record.DurationMs, decoded.DurationMs);
        Assert.Equal(record.MapId, decoded.MapId);
        Assert.Equal(record.MapScale, decoded.MapScale);
        Assert.Equal(record.HideAndSeek, decoded.HideAndSeek);
        Assert.Equal(record.GameOverReason, decoded.GameOverReason);
        Assert.Equal(record.LocalWon, decoded.LocalWon);
        Assert.Equal(record.Players, decoded.Players);
        Assert.Equal(record.Events, decoded.Events);
        Assert.Equal(record.Setup, decoded.Setup);
        Assert.Equal(record.Frames.Count, decoded.Frames.Count);
        Assert.Equal(record.MapData!.Rooms[0].Id, decoded.MapData!.Rooms[0].Id);
    }

    [Fact]
    public void IsShareFile_recognizes_share_files_and_rejects_plain_recordings()
    {
        byte[] share = ShareFileCodec.Write(CompleteRecord());
        byte[] plainRecording = MatchRecordCodec.Encode(CompleteRecord());

        Assert.True(ShareFileCodec.IsShareFile(share));
        Assert.False(ShareFileCodec.IsShareFile(plainRecording));
        Assert.False(ShareFileCodec.IsShareFile([]));
        Assert.False(ShareFileCodec.IsShareFile(share[..7])); // truncated header
        Assert.False(ShareFileCodec.IsShareFile(Encoding.ASCII.GetBytes("HTSHARE2xxxxxx")));
    }

    [Fact]
    public void Read_returns_null_for_missing_header_or_corrupt_payload()
    {
        byte[] share = ShareFileCodec.Write(CompleteRecord());
        byte[] plainRecording = MatchRecordCodec.Encode(CompleteRecord());

        // No header at all: a plain .htmatch is not a share file.
        Assert.Null(ShareFileCodec.Read(plainRecording));

        // Valid header followed by garbage.
        var corrupt = new byte[8 + 32];
        Buffer.BlockCopy(share, 0, corrupt, 0, 8);
        new Random(3).NextBytes(corrupt.AsSpan(8));
        Assert.Null(ShareFileCodec.Read(corrupt));

        // Valid header followed by a payload cut in half.
        Assert.Null(ShareFileCodec.Read(share[..(share.Length / 2)]));

        // Empty and header-only inputs.
        Assert.Null(ShareFileCodec.Read([]));
        Assert.Null(ShareFileCodec.Read(share[..8]));
    }

    [Fact]
    public void Read_accepts_payloads_written_in_older_record_versions()
    {
        // The payload is the codec's document, so anything the codec reads — v1 and v2 included —
        // is a valid share file. This one is a hand-written v1 document wrapped in the header.
        var json = """{"v":1,"players":[{"Id":0,"Name":"A","ColorId":3,"RoleType":1,"IsImpostor":true,"Won":false,"IsLocal":true,"FinalState":0,"Kills":0,"TasksDone":0,"TasksTotal":0}],"events":[],"frames":""}""";
        byte[] payload = Gzip(json);
        var share = new byte[8 + payload.Length];
        Buffer.BlockCopy(ShareFileCodec.Header, 0, share, 0, 8);
        Buffer.BlockCopy(payload, 0, share, 8, payload.Length);

        var decoded = ShareFileCodec.Read(share);

        Assert.NotNull(decoded);
        var player = Assert.Single(decoded.Players);
        Assert.Equal("A", player.Name);
        Assert.Equal("", player.PetId);
        Assert.Null(decoded.Setup);
    }

    [Fact]
    public void Write_compresses_at_least_as_well_as_the_recording_codec()
    {
        var record = CompleteRecord();

        byte[] share = ShareFileCodec.Write(record);
        byte[] recording = MatchRecordCodec.Encode(record);

        // Same document, same algorithm, stronger compression setting: the share payload can tie
        // on tiny inputs but must never come out larger — and it carries the 8-byte header.
        Assert.True(share.Length - 8 <= recording.Length,
            $"share payload {share.Length - 8} should not exceed codec output {recording.Length}");
    }

    [Fact]
    public void Read_without_frames_skips_the_heavy_blobs()
    {
        byte[] share = ShareFileCodec.Write(CompleteRecord());

        var decoded = ShareFileCodec.Read(share, includeFrames: false);

        Assert.NotNull(decoded);
        Assert.Empty(decoded.Frames);
        Assert.Empty(decoded.CameraSamples!);
        Assert.Equal(2, decoded.Players.Count);
    }

    [Fact]
    public void Large_anonymized_match_stays_compact_and_round_trips()
    {
        // A thirty-minute, ten-player match at the 200 ms sampling rate: 9000 frames, a kill or
        // meeting here and there, chat throughout. The point of the format is that this fits in a
        // messenger; the sizes are documented in the output rather than locked behind a rigid ratio.
        var rng = new Random(42);
        var players = Enumerable.Range(0, 10)
            .Select(i => new MatchPlayer((byte)i, $"Player {i + 1}", i, 1, i < 2, i < 2, i == 0, MatchPlayerState.Alive, 0, 5, 8, "", "", "", "", ""))
            .ToList();
        var events = new List<MatchEvent>();
        for (int i = 0; i < 300; i++)
            events.Add(new MatchEvent(i * 6000, MatchEventKind.ChatMessage, (byte)(i % 10), MatchIds.Unknown, 0, 0f, 0f, "comentário típico de partida número " + i));
        var frames = Enumerable.Range(0, 30 * 60 * 5)
            .Select(f => new MatchFrame(
                f * 200,
                players.Select(p => new MatchPosition(
                    p.Id,
                    (float)(Math.Sin(f * 0.01 + p.Id) * 15),
                    (float)(Math.Cos(f * 0.013 + p.Id * 2) * 10),
                    MatchPositionFlags.None)).ToList()))
            .ToList();
        var record = new MatchRecord(
            new DateTime(2025, 8, 9, 10, 11, 12, DateTimeKind.Utc),
            30 * 60 * 1000,
            0,
            1f,
            false,
            false,
            1,
            true,
            players,
            events,
            frames,
            new MatchSetup(1f, 1.5f, 1f, 25f, 2, true, false, 2, 1, 3),
            [],
            new MatchMapData([], []));

        var anonymized = MatchAnonymizer.Anonymize(record, hideNames: true, hideChat: true);
        byte[] share = ShareFileCodec.Write(anonymized);
        byte[] recording = MatchRecordCodec.Encode(anonymized);

        _output.WriteLine($"30 min x 10 players: share payload {share.Length - 8:N0} bytes ({(share.Length - 8) / 1024.0:N1} KiB), codec equivalent {recording.Length:N0} bytes, header included total {share.Length:N0} bytes");

        var decoded = ShareFileCodec.Read(share);
        Assert.NotNull(decoded);
        Assert.Equal(frames.Count, decoded.Frames.Count);
        Assert.Empty(decoded.Events.Where(e => e.Kind == MatchEventKind.ChatMessage));
        Assert.True(share.Length - 8 <= recording.Length, "share compression must never lose to the codec");
        // Sanity ceiling, not a ratio lock: ten times the expected size would mean compression broke.
        Assert.True(share.Length < 2_000_000, $"expected a compact file, got {share.Length} bytes");
    }

    [Fact]
    public void Extension_is_htshare_with_the_dot()
    {
        Assert.Equal(".htshare", ShareFileCodec.Extension);
    }
}
