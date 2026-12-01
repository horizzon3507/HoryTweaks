using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class AlibiAnalysisTests
{
    private static MatchPlayer Player(byte id, bool impostor = false) =>
        new(id, $"P{id}", 0, 0, impostor, false, false, MatchPlayerState.Alive, 0, 0, 0, "", "", "");

    private static MatchPosition Pos(byte id, float x, float y, MatchPositionFlags flags = MatchPositionFlags.None) =>
        new(id, x, y, flags);

    private static MatchEvent Kill(int timeMs, byte killer, byte victim, float x = 0f, float y = 0f) =>
        new(timeMs, MatchEventKind.Kill, killer, victim, 0, x, y);

    private static MatchRecord Rec(
        MatchPlayer[] players,
        MatchEvent[] events,
        MatchFrame[] frames,
        MatchMapData? map = null) =>
        new(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            60_000,
            0,
            1f,
            false,
            false,
            0,
            true,
            players,
            events,
            frames,
            null,
            null,
            map);

    // Room A covers x in (0, 10), y in (0, 10); room B covers x in (20, 30), y in (0, 10).
    private static readonly MatchMapData Map = new(
        [
            new MatchRoomData("roomA", [0f, 0f, 10f, 0f, 10f, 10f, 0f, 10f]),
            new MatchRoomData("roomB", [20f, 0f, 30f, 0f, 30f, 10f, 20f, 10f])
        ],
        []);

    [Fact]
    public void Kill_classifies_same_room_nearby_and_far_players()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4), Player(5)];
        MatchFrame[] frames =
        [
            new(0, [
                Pos(0, 9f, 5f),   // killer, inside room A with the victim
                Pos(1, 8f, 5f),   // victim, inside room A
                Pos(2, 11f, 5f),  // outside room A, distance 3
                Pos(3, 50f, 50f), // far away
                Pos(4, 8f, 6f, MatchPositionFlags.Dead) // already dead, must be ignored
                // player 5 disconnected: absent from every frame
            ]),
            new(1000, [
                Pos(0, 9f, 5f),
                Pos(1, 8f, 5f),
                Pos(2, 11f, 5f),
                Pos(3, 50f, 50f),
                Pos(4, 8f, 6f, MatchPositionFlags.Dead)
            ])
        ];
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Equal(500, report.TimeMs);
        Assert.Equal(1, report.VictimId);
        Assert.Equal(0, report.KillerId);
        Assert.Equal("roomA", report.RoomId);
        Assert.False(string.IsNullOrEmpty(report.RoomName));
        Assert.Equal([0], report.SameRoom);
        Assert.Equal([2], report.Nearby);
        Assert.Equal([3], report.FarAway);
        Assert.False(report.AloneWithVictim);
    }

    [Fact]
    public void Corridor_kill_has_no_room_and_classifies_by_distance_only()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 17f, 5f), Pos(1, 15f, 5f), Pos(2, 15f, -20f)]),
            new(1000, [Pos(0, 17f, 5f), Pos(1, 15f, 5f), Pos(2, 15f, -20f)])
        ];
        // Victim at (15, 5): inside no room. Player 0 at distance 2, player 2 in the same corridor but far.
        var record = Rec(players, [Kill(500, 0, 1, 15f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Null(report.RoomId);
        Assert.Null(report.RoomName);
        Assert.Empty(report.SameRoom);
        Assert.Equal([0], report.Nearby);
        Assert.Equal([2], report.FarAway);
        Assert.True(report.AloneWithVictim);
    }

    [Fact]
    public void Missing_map_data_degrades_to_distance_only()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 50f, 50f)]),
            new(1000, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 50f, 50f)])
        ];
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Null(report.RoomId);
        Assert.Null(report.RoomName);
        Assert.Empty(report.SameRoom);
        Assert.Equal([0], report.Nearby);
        Assert.Equal([2], report.FarAway);
        Assert.True(report.AloneWithVictim);
    }

    [Fact]
    public void Exactly_the_near_distance_is_not_nearby()
    {
        MatchPlayer[] players = [Player(0), Player(1), Player(2), Player(3)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 3f, 4f), Pos(1, 0f, 0f), Pos(2, 2.9f, 4f), Pos(3, 0f, 0f)]),
            new(1000, [Pos(0, 3f, 4f), Pos(1, 0f, 0f), Pos(2, 2.9f, 4f), Pos(3, 0f, 0f)])
        ];
        // Victim 1 at the origin: player 0 sits at distance exactly 5, player 2 at ~4.9, player 3 on top of the victim.
        var record = Rec(players, [Kill(500, 3, 1, 0f, 0f)], frames);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Equal([2, 3], report.Nearby);
        Assert.Equal([0], report.FarAway);
    }

    [Fact]
    public void Interpolated_positions_decide_the_room_at_the_death_instant()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1)];
        MatchFrame[] frames =
        [
            // The killer walks from outside room A into it; the move is short enough to interpolate.
            new(0, [Pos(0, 10.4f, 5f), Pos(1, 8f, 5f)]),
            new(1000, [Pos(0, 8.8f, 5f), Pos(1, 8f, 5f)])
        ];
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        // Halfway through the walk the killer stands at x = 9.6, inside room A.
        Assert.Equal([0], report.SameRoom);
        Assert.Empty(report.Nearby);
    }

    [Fact]
    public void Kill_before_the_first_frame_yields_empty_categories()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1)];
        MatchFrame[] frames = [new(1000, [Pos(0, 9f, 5f), Pos(1, 8f, 5f)])];
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Empty(report.SameRoom);
        Assert.Empty(report.Nearby);
        Assert.Empty(report.FarAway);
        Assert.False(report.AloneWithVictim);
        // The event position still anchors the victim and its room lookup.
        Assert.Equal(8f, report.VictimX);
        Assert.Equal(5f, report.VictimY);
        Assert.Equal("roomA", report.RoomId);
    }

    [Fact]
    public void Victim_missing_from_frames_falls_back_to_the_event_position()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 50f, 50f)]),
            new(1000, [Pos(0, 50f, 50f)])
        ];
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Equal(8f, report.VictimX);
        Assert.Equal(5f, report.VictimY);
        Assert.Equal("roomA", report.RoomId);
        Assert.Equal([0], report.FarAway);
    }

    [Fact]
    public void Each_kill_samples_its_own_instant()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 50f, 50f)]),
            new(2000, [Pos(0, 50f, 50f), Pos(1, 8f, 5f, MatchPositionFlags.Dead), Pos(2, 8f, 5f)])
        ];
        var record = Rec(players, [Kill(0, 0, 1, 8f, 5f), Kill(2000, 0, 2, 8f, 5f)], frames, Map);

        var reports = AlibiAnalysis.Build(record);

        Assert.Equal(2, reports.Count);
        Assert.Equal(0, reports[0].TimeMs);
        Assert.Equal(1, reports[0].VictimId);
        Assert.Equal([0], reports[0].SameRoom);
        Assert.Equal(2000, reports[1].TimeMs);
        Assert.Equal(2, reports[1].VictimId);
        // By the second kill the killer has moved away; only the victim-to-be was in the room.
        Assert.Empty(reports[1].SameRoom);
        Assert.Equal([0], reports[1].FarAway);
    }

    [Fact]
    public void Dead_and_disconnected_players_are_ignored()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 8f, 6f, MatchPositionFlags.Dead)]),
            new(1000, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 8f, 6f, MatchPositionFlags.Dead)])
        ];
        // Player 2 shares the room but is dead; player 3 is disconnected and absent from frames.
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, Map);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Equal([0], report.SameRoom);
        Assert.Empty(report.Nearby);
        Assert.Empty(report.FarAway);
        Assert.True(report.AloneWithVictim);
    }

    [Fact]
    public void Record_without_kills_yields_no_reports()
    {
        MatchPlayer[] players = [Player(0), Player(1)];
        MatchFrame[] frames = [new(0, [Pos(0, 0f, 0f), Pos(1, 1f, 1f)])];
        var record = Rec(players, [], frames, Map);

        Assert.Empty(AlibiAnalysis.Build(record));
    }

    [Fact]
    public void Player_close_but_in_another_room_is_nearby_not_same_room()
    {
        // Two rooms 2 units apart: close enough to be near across the wall, never the same room.
        var adjacent = new MatchMapData(
            [
                new MatchRoomData("roomC", [0f, 0f, 10f, 0f, 10f, 10f, 0f, 10f]),
                new MatchRoomData("roomD", [12f, 0f, 22f, 0f, 22f, 10f, 12f, 10f])
            ],
            []);
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 12.5f, 5f)]),
            new(1000, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 12.5f, 5f)])
        ];
        // Victim in room C; player 2 in room D at distance 4.5 across the wall: nearby, not same room.
        var record = Rec(players, [Kill(500, 0, 1, 8f, 5f)], frames, adjacent);

        var report = Assert.Single(AlibiAnalysis.Build(record));

        Assert.Equal([0], report.SameRoom);
        Assert.Equal([2], report.Nearby);
        Assert.Empty(report.FarAway);
    }
}
