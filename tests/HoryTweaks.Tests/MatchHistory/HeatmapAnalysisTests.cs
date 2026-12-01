using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class HeatmapAnalysisTests
{
    private static MatchPlayer Player(byte id, bool impostor = false) =>
        new(id, $"P{id}", 0, 0, impostor, false, false, MatchPlayerState.Alive, 0, 0, 0, "", "", "");

    private static MatchPosition Pos(byte id, float x, float y, MatchPositionFlags flags = MatchPositionFlags.None) =>
        new(id, x, y, flags);

    private static MatchEvent Ev(int timeMs, MatchEventKind kind, byte actor, byte target, int value = 0, float x = 0f, float y = 0f) =>
        new(timeMs, kind, actor, target, value, x, y);

    private static MatchRecord Rec(
        MatchPlayer[] players,
        MatchEvent[] events,
        MatchFrame[] frames,
        int durationMs = 60_000) =>
        new(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            durationMs,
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
            null);

    // Frames spanning x and y in [0, 10]: grid cell math below truncates cleanly at one cell per unit.
    private static MatchFrame[] FootprintFrames() =>
        [
            new(0, [Pos(0, 0f, 0f), Pos(1, 10f, 10f)]),
            new(1000, [Pos(0, 0f, 0f), Pos(1, 10f, 10f)])
        ];

    [Fact]
    public void Deaths_bin_kill_positions_and_track_the_maximum()
    {
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.Kill, 0, 1, x: 1.5f, y: 1.5f),
            Ev(200, MatchEventKind.Kill, 0, 2, x: 1.5f, y: 1.5f),
            Ev(300, MatchEventKind.Kill, 0, 3, x: 8.5f, y: 8.5f)
        ];
        var record = Rec([Player(0, impostor: true), Player(1)], events, FootprintFrames());

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 10, 10);

        Assert.Equal(10, grid.Cols);
        Assert.Equal(10, grid.Rows);
        Assert.Equal(100, grid.Cells.Length);
        Assert.Equal(0f, grid.MinX);
        Assert.Equal(0f, grid.MinY);
        Assert.Equal(10f, grid.MaxX);
        Assert.Equal(10f, grid.MaxY);
        // Two kills on the same cell stack; the third sits alone across the map.
        Assert.Equal(2, grid.CountAt(1.5f, 1.5f));
        Assert.Equal(1, grid.CountAt(8.5f, 8.5f));
        Assert.Equal(2, grid.Max);
        // Row-major with row 0 at the bottom: cell (col 1, row 1) is index 11.
        Assert.Equal(2, grid.Cells[1 * grid.Cols + 1]);
    }

    [Fact]
    public void Bounds_come_from_frame_positions_not_from_events()
    {
        // The kill lands east and south of the frame footprint: clamped onto the nearest edge
        // cell (east column, bottom row), and the bounds stay the footprint's own so kinds remain comparable.
        MatchEvent[] events = [Ev(100, MatchEventKind.Kill, 0, 1, x: 100f, y: -100f)];
        var record = Rec([Player(0), Player(1)], events, FootprintFrames());

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 10, 10);

        Assert.Equal(0f, grid.MinX);
        Assert.Equal(10f, grid.MaxX);
        Assert.Equal(0f, grid.MinY);
        Assert.Equal(10f, grid.MaxY);
        Assert.Equal(1, grid.Cells[9]);
        Assert.Equal(1, grid.Max);
    }

    [Fact]
    public void Record_without_frames_derives_bounds_from_the_event_positions()
    {
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.Kill, 0, 1, x: 0f, y: 0f),
            Ev(200, MatchEventKind.Kill, 0, 2, x: 10f, y: 10f)
        ];
        var record = Rec([Player(0), Player(1)], events, []);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 2, 2);

        Assert.Equal(0f, grid.MinX);
        Assert.Equal(10f, grid.MaxX);
        Assert.Equal(1, grid.Cells[0]);
        Assert.Equal(1, grid.Cells[3]);
    }

    [Fact]
    public void Record_without_any_positional_data_yields_a_zeroed_grid()
    {
        var record = Rec([Player(0), Player(1)], [], []);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 4, 3);

        Assert.Equal(4, grid.Cols);
        Assert.Equal(3, grid.Rows);
        Assert.Equal(12, grid.Cells.Length);
        Assert.All(grid.Cells, cell => Assert.Equal(0, cell));
        Assert.Equal(0, grid.Max);
        Assert.Equal(0f, grid.MinX);
        Assert.Equal(0f, grid.MaxX);
    }

    [Fact]
    public void TaskWork_bins_task_completion_positions()
    {
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.TaskComplete, 1, MatchIds.Unknown, x: 2.5f, y: 2.5f),
            Ev(200, MatchEventKind.TaskComplete, 1, MatchIds.Unknown, x: 2.5f, y: 2.5f),
            // A kill must not leak into the task heatmap.
            Ev(300, MatchEventKind.Kill, 0, 1, x: 9f, y: 9f)
        ];
        var record = Rec([Player(0), Player(1)], events, FootprintFrames());

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.TaskWork, 10, 10);

        Assert.Equal(2, grid.CountAt(2.5f, 2.5f));
        Assert.Equal(0, grid.CountAt(9f, 9f));
        Assert.Equal(2, grid.Max);
    }

    [Fact]
    public void MeetingCalls_resolve_the_caller_position_from_the_frames()
    {
        MatchPlayer[] players = [Player(0), Player(1), Player(2), Player(3)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 0f, 0f), Pos(1, 10f, 10f), Pos(2, 5.5f, 5.5f), Pos(3, 1f, 1f)]),
            new(1000, [Pos(0, 0f, 0f), Pos(1, 10f, 10f), Pos(2, 5.5f, 5.5f), Pos(3, 1f, 1f)])
        ];
        MatchEvent[] events =
        [
            // Positionless event: the recorder never writes one, so the caller's sampled spot wins.
            Ev(500, MatchEventKind.EmergencyMeeting, 2, MatchIds.Unknown),
            // Position-bearing event: the recorded position is authoritative over the sample.
            Ev(600, MatchEventKind.BodyReport, 3, 1, x: 8.5f, y: 8.5f),
            // Player 9 is in no frame and carries no position: dropped rather than misplotted.
            Ev(700, MatchEventKind.BodyReport, 9, 1)
        ];
        var record = Rec(players, events, frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.MeetingCalls, 10, 10);

        Assert.Equal(1, grid.CountAt(5.5f, 5.5f));
        Assert.Equal(1, grid.CountAt(8.5f, 8.5f));
        Assert.Equal(0, grid.CountAt(1f, 1f));
        // Max is the peak density of one cell, not the number of meetings; the two calls are in different cells.
        Assert.Equal(1, grid.Max);
    }

    [Fact]
    public void MeetingCalls_without_frames_fall_back_to_event_positions_for_bounds()
    {
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.EmergencyMeeting, 0, MatchIds.Unknown, x: 4f, y: 4f),
            Ev(200, MatchEventKind.BodyReport, 1, 2, x: 8f, y: 8f)
        ];
        var record = Rec([Player(0), Player(1)], events, []);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.MeetingCalls, 2, 2);

        Assert.Equal(4f, grid.MinX);
        Assert.Equal(8f, grid.MaxX);
        // Each call falls into a different quarter of the 2×2 grid, so the peak cell density is 1.
        Assert.Equal(1, grid.Max);
    }

    [Fact]
    public void Idle_counts_only_players_standing_still()
    {
        MatchPlayer[] players = [Player(0), Player(1), Player(2)];
        Pos(0, 0f, 0f);
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 2f, 2f), Pos(1, 5f, 5f), Pos(2, 10f, 10f)]),
            // Player 0 stands still, player 1 walks, player 2 teleports.
            new(200, [Pos(0, 2.05f, 2f), Pos(1, 6f, 5f), Pos(2, 0f, 10f)]),
            // Player 0 still idle: second count. Player 1 stops but moved into this frame, so no count yet.
            new(400, [Pos(0, 2.1f, 2f), Pos(1, 6f, 5f), Pos(2, 0f, 10f)]),
            new(600, [Pos(0, 2.1f, 2f), Pos(1, 6f, 5f), Pos(2, 0f, 10f)])
        ];
        var record = Rec(players, [], frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Idle, 10, 10);

        // Player 0 idles through all three pairs. Displacements of 0.05 and 0.1 stay under 0.15.
        Assert.Equal(3, grid.CountAt(2.05f, 2f));
        // Player 1 stands still only across the last pair.
        Assert.Equal(1, grid.CountAt(6f, 5f));
        // Player 2 teleporting far never counts as idle even when stationary afterwards... except
        // the final pair, where they genuinely stood still.
        Assert.Equal(1, grid.CountAt(0f, 10f));
    }

    [Fact]
    public void Idle_ignores_dead_vented_and_vanishing_players()
    {
        MatchPlayer[] players = [Player(0), Player(1), Player(2), Player(3)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 2f, 2f), Pos(1, 4f, 4f, MatchPositionFlags.Dead), Pos(2, 6f, 6f, MatchPositionFlags.InVent), Pos(3, 8f, 8f)]),
            new(200, [Pos(0, 2f, 2f), Pos(1, 4f, 4f, MatchPositionFlags.Dead), Pos(2, 6f, 6f, MatchPositionFlags.InVent), Pos(3, 8f, 8f)]),
            // Player 0 dies between frames: the pair must not count. Player 3 vanishes (disconnect).
            new(400, [Pos(0, 2f, 2f, MatchPositionFlags.Dead), Pos(1, 4f, 4f, MatchPositionFlags.Dead), Pos(2, 6f, 6f, MatchPositionFlags.InVent)])
        ];
        var record = Rec(players, [], frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Idle, 10, 10);

        // Only player 0's first pair counts: alive in both frames and stationary.
        Assert.Equal(1, grid.Max);
        Assert.Equal(0, grid.CountAt(4f, 4f));
        Assert.Equal(0, grid.CountAt(6f, 6f));
        Assert.Equal(0, grid.CountAt(8f, 8f));
    }

    [Fact]
    public void Idle_skips_frame_pairs_inside_meetings()
    {
        MatchPlayer[] players = [Player(0), Player(1)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 2f, 2f), Pos(1, 10f, 10f)]),
            new(200, [Pos(0, 2f, 2f), Pos(1, 10f, 10f)]),
            // Meeting runs from 300 to 900: pairs overlapping it must not count.
            new(400, [Pos(0, 5f, 5f), Pos(1, 5.5f, 5f)]),
            new(600, [Pos(0, 5f, 5f), Pos(1, 5.5f, 5f)]),
            new(800, [Pos(0, 5f, 5f), Pos(1, 5.5f, 5f)]),
            new(1000, [Pos(0, 2f, 2f), Pos(1, 10f, 10f)]),
            new(1200, [Pos(0, 2f, 2f), Pos(1, 10f, 10f)])
        ];
        MatchEvent[] events =
        [
            Ev(300, MatchEventKind.EmergencyMeeting, 0, MatchIds.Unknown),
            Ev(900, MatchEventKind.MeetingEnd, MatchIds.Unknown, MatchIds.Unknown)
        ];
        var record = Rec(players, events, frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Idle, 10, 10);

        // The meeting table never heats up: zero counts where everyone stood during the meeting.
        Assert.Equal(0, grid.CountAt(5f, 5f));
        Assert.Equal(0, grid.CountAt(5.5f, 5f));
        // Before the meeting one pair counts; the pairs straddling it are dropped, and the last
        // post-meeting pair counts again.
        Assert.True(grid.CountAt(2f, 2f) >= 1);
        foreach (var count in grid.Cells)
            Assert.True(count == 0 || grid.CountAt(2f, 2f) == count || grid.CountAt(10f, 10f) == count);
    }

    [Fact]
    public void Exactly_the_idle_displacement_is_not_idle()
    {
        MatchPlayer[] players = [Player(0), Player(1)];
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 2f, 2f), Pos(1, 4f, 4f)]),
            new(200, [Pos(0, 2f + HeatmapAnalysis.IdleDisplacement, 2f), Pos(1, 4f, 4f)])
        ];
        var record = Rec(players, [], frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Idle, 10, 10);

        // Player 0 moved exactly 0.15 units: strictly-less comparison, no count. Player 1 idles.
        Assert.Equal(1, grid.Max);
        Assert.Equal(1, grid.CountAt(4f, 4f));
    }

    [Fact]
    public void Degenerate_bounds_do_not_throw_and_bin_everything_into_index_zero_axes()
    {
        // Every sample shares the same x: zero width. Points must still land somewhere deterministic.
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 5f, 0f), Pos(1, 5f, 10f)]),
            new(1000, [Pos(0, 5f, 0f), Pos(1, 5f, 10f)])
        ];
        MatchEvent[] events = [Ev(100, MatchEventKind.Kill, 0, 1, x: 5f, y: 5f)];
        var record = Rec([Player(0), Player(1)], events, frames);

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 4, 4);

        Assert.Equal(5f, grid.MinX);
        Assert.Equal(5f, grid.MaxX);
        Assert.Equal(1, grid.Max);
        Assert.Equal(1, grid.CountAt(5f, 5f));
    }

    [Fact]
    public void Grid_dimensions_below_one_throw()
    {
        var record = Rec([Player(0)], [], []);

        Assert.Throws<ArgumentOutOfRangeException>(() => HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 0, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 4, 0));
    }

    [Fact]
    public void Positions_outside_the_footprint_clamp_onto_edge_cells()
    {
        var grid = HeatmapAnalysis.Build(
            Rec([Player(0), Player(1)], [Ev(100, MatchEventKind.Kill, 0, 1, x: -50f, y: 50f)], FootprintFrames()),
            HeatmapKind.Deaths,
            10,
            10);

        // West-north outside the footprint: clamped to column 0, top row.
        Assert.Equal(1, grid.Cells[9 * grid.Cols + 0]);
        Assert.Equal(1, grid.Max);
    }

    [Fact]
    public void Non_finite_positions_are_dropped_not_binned()
    {
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.Kill, 0, 1, x: float.NaN, y: 5f),
            Ev(200, MatchEventKind.Kill, 0, 1, x: 5f, y: 5f)
        ];
        var record = Rec([Player(0), Player(1)], events, FootprintFrames());

        var grid = HeatmapAnalysis.Build(record, HeatmapKind.Deaths, 10, 10);

        Assert.Equal(1, grid.Max);
        Assert.Equal(1, grid.CountAt(5f, 5f));
    }
}
