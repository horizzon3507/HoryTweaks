using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchScenePresetsTests
{
    private static MatchPlayer Player(byte id, bool impostor = false, MatchPlayerState state = MatchPlayerState.Alive, int kills = 0) =>
        new(id, $"P{id}", 0, 0, impostor, false, false, state, kills, 0, 0, "", "", "");

    private static MatchPosition Pos(byte id, float x, float y, MatchPositionFlags flags = MatchPositionFlags.None) =>
        new(id, x, y, flags);

    private static MatchEvent Kill(int timeMs, byte killer, byte victim, float x = 0f, float y = 0f) =>
        new(timeMs, MatchEventKind.Kill, killer, victim, 0, x, y);

    private static MatchRecord Rec(
        MatchPlayer[] players,
        MatchEvent[] events,
        MatchFrame[] frames,
        int durationMs = 300_000) =>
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
            frames);

    // The standard cast: killer 0 at (9, 5), victim 1 at (8, 5), witness 2 at (10, 5) and the
    // far-away player 3 at (50, 50), frozen the whole match so every sampled time reads the same.
    private static MatchFrame[] StaticFrames() =>
        [new(0, [Pos(0, 9f, 5f), Pos(1, 8f, 5f), Pos(2, 10f, 5f), Pos(3, 50f, 50f)])];

    private static MatchPlayer[] Cast() =>
        [Player(0, impostor: true), Player(1), Player(2), Player(3)];

    [Fact]
    public void Death_short_is_null_without_kills()
    {
        var record = Rec(Cast(), [], StaticFrames());

        Assert.Null(MatchScenePresets.BuildDeathShort(record));
    }

    [Fact]
    public void Death_short_follows_the_killer_through_a_slow_motion_impact()
    {
        var record = Rec(Cast(), [Kill(20_000, 0, 1, 8f, 5f)], StaticFrames());

        var scene = MatchScenePresets.BuildDeathShort(record);

        Assert.NotNull(scene);
        Assert.Equal(4, scene.Points.Count);

        var leadIn = scene.Points[0];
        Assert.Equal(15_000, leadIn.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, leadIn.Kind);
        Assert.Equal(8f, leadIn.X);
        Assert.Equal(5f, leadIn.Y);
        Assert.Equal(1.5f, leadIn.Zoom);
        Assert.Equal(1f, leadIn.Speed);

        var impact = scene.Points[1];
        Assert.Equal(20_000, impact.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, impact.Kind);
        Assert.Equal(0, impact.FollowPlayerId);
        Assert.Equal(2.5f, impact.Zoom);
        Assert.Equal(0.5f, impact.Speed);
        Assert.Equal(SceneEasing.Smooth, impact.Easing);
        // The follow point is baked at the killer's position, not the victim's.
        Assert.Equal(9f, impact.X);
        Assert.Equal(5f, impact.Y);

        var release = scene.Points[2];
        Assert.Equal(23_000, release.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, release.Kind);
        Assert.Equal(2.5f, release.Zoom);
        Assert.Equal(1f, release.Speed);

        var wide = scene.Points[3];
        Assert.Equal(25_000, wide.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, wide.Kind);
        Assert.Equal(8f, wide.X);
        Assert.Equal(5f, wide.Y);
        Assert.Equal(1f, wide.Zoom);
        Assert.Equal(1f, wide.Speed);

        Assert.All(scene.Points, point => Assert.False(point.Auto));
    }

    [Fact]
    public void Death_short_leads_in_negative_when_the_kill_is_early()
    {
        var record = Rec(Cast(), [Kill(2_000, 0, 1, 8f, 5f)], StaticFrames());

        var scene = MatchScenePresets.BuildDeathShort(record);

        Assert.NotNull(scene);
        Assert.Equal(-3_000, scene.Points[0].TimeMs);
    }

    [Fact]
    public void Death_short_holds_a_fixed_camera_when_the_killer_is_unknown()
    {
        var record = Rec(Cast(), [Kill(20_000, MatchIds.Unknown, 1, 8f, 5f)], StaticFrames());

        var scene = MatchScenePresets.BuildDeathShort(record);

        Assert.NotNull(scene);
        Assert.Equal(ScenePointKind.CameraPosition, scene.Points[1].Kind);
        Assert.Equal(ScenePointKind.CameraPosition, scene.Points[2].Kind);
    }

    [Fact]
    public void Death_short_picks_the_kill_with_the_most_witnesses_not_the_first()
    {
        // The first kill happens in isolation at (50, 50); the second in the crowded spot.
        // Positions are static, so witness counts come purely from who stands where.
        var record = Rec(
            Cast(),
            [Kill(10_000, 0, 3, 50f, 50f), Kill(20_000, 0, 1, 8f, 5f)],
            StaticFrames());

        var scene = MatchScenePresets.BuildDeathShort(record);

        Assert.NotNull(scene);
        // The crowded kill at t = 20000 is the interesting one: victim 1 had players 0 and 2 nearby,
        // while victim 3 died with everyone far away.
        Assert.Equal(15_000, scene.Points[0].TimeMs);
        Assert.Equal(20_000, scene.Points[1].TimeMs);
    }

    [Fact]
    public void Death_short_breaks_witness_ties_towards_the_earlier_kill()
    {
        // Both victims die in the same crowded spot, so both kills tie at the same witness count.
        var record = Rec(
            Cast(),
            [Kill(10_000, 0, 1, 8f, 5f), Kill(20_000, 0, 2, 8f, 5f)],
            StaticFrames());

        var scene = MatchScenePresets.BuildDeathShort(record);

        Assert.NotNull(scene);
        Assert.Equal(10_000, scene.Points[1].TimeMs);
    }

    [Fact]
    public void Report_reaction_is_null_without_a_body_report()
    {
        var record = Rec(Cast(), [new MatchEvent(10_000, MatchEventKind.EmergencyMeeting, 2, MatchIds.Unknown, 0, 0f, 0f)], StaticFrames());

        Assert.Null(MatchScenePresets.BuildReportReaction(record));
    }

    [Fact]
    public void Report_reaction_pushes_in_on_the_reporter_then_releases()
    {
        var report = new MatchEvent(20_000, MatchEventKind.BodyReport, 2, 1, 0, 0f, 0f);
        var record = Rec(Cast(), [Kill(15_000, 0, 1, 8f, 5f), report], StaticFrames());

        var scene = MatchScenePresets.BuildReportReaction(record);

        Assert.NotNull(scene);
        Assert.Equal(3, scene.Points.Count);

        var open = scene.Points[0];
        Assert.Equal(15_000, open.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, open.Kind);
        Assert.Equal(2, open.FollowPlayerId);
        Assert.Equal(1.5f, open.Zoom);
        Assert.Equal(SceneEasing.Linear, open.Easing);

        var pushIn = scene.Points[1];
        Assert.Equal(20_000, pushIn.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, pushIn.Kind);
        Assert.Equal(2, pushIn.FollowPlayerId);
        Assert.Equal(2f, pushIn.Zoom);
        Assert.Equal(SceneEasing.Smooth, pushIn.Easing);
        // The reporter stands at (10, 5) in every frame.
        Assert.Equal(10f, pushIn.X);
        Assert.Equal(5f, pushIn.Y);

        var release = scene.Points[2];
        Assert.Equal(25_000, release.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, release.Kind);
        Assert.Equal(1f, release.Zoom);
    }

    [Fact]
    public void Report_reaction_uses_the_first_report_only()
    {
        var first = new MatchEvent(20_000, MatchEventKind.BodyReport, 2, 1, 0, 0f, 0f);
        var second = new MatchEvent(40_000, MatchEventKind.BodyReport, 3, 1, 0, 0f, 0f);
        var record = Rec(Cast(), [first, second], StaticFrames());

        var scene = MatchScenePresets.BuildReportReaction(record);

        Assert.NotNull(scene);
        Assert.Equal(15_000, scene.Points[0].TimeMs);
    }

    [Fact]
    public void Final_stretch_is_null_for_matches_under_a_minute()
    {
        var record = Rec(Cast(), [Kill(10_000, 0, 1)], StaticFrames(), durationMs: 59_999);

        Assert.Null(MatchScenePresets.BuildFinalStretch(record));
    }

    [Fact]
    public void Final_stretch_is_null_without_anyone_worth_following()
    {
        // No living impostor (the only impostor was ejected) and no kill ever recorded.
        MatchPlayer[] players = [Player(0, impostor: true, state: MatchPlayerState.Dead), Player(1), Player(2)];
        var record = Rec(players, [], StaticFrames());

        Assert.Null(MatchScenePresets.BuildFinalStretch(record));
    }

    [Fact]
    public void Final_stretch_caps_at_sixty_seconds_for_long_matches()
    {
        var record = Rec(Cast(), [], StaticFrames(), durationMs: 600_000);

        var scene = MatchScenePresets.BuildFinalStretch(record);

        Assert.NotNull(scene);
        var point = Assert.Single(scene.Points);
        Assert.Equal(540_000, point.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, point.Kind);
        Assert.Equal(0, point.FollowPlayerId);
        Assert.Equal(1.5f, point.Zoom);
        Assert.Equal(1f, point.Speed);
    }

    [Fact]
    public void Final_stretch_takes_the_last_fifth_when_that_is_shorter()
    {
        var record = Rec(Cast(), [], StaticFrames(), durationMs: 120_000);

        var scene = MatchScenePresets.BuildFinalStretch(record);

        Assert.NotNull(scene);
        var point = Assert.Single(scene.Points);
        // min(60000, 120000 / 5) = 24000, so the stretch starts at 96000.
        Assert.Equal(96_000, point.TimeMs);
    }

    [Fact]
    public void Final_stretch_prefers_the_living_impostor_with_the_most_kills()
    {
        MatchPlayer[] players =
        [
            Player(0, impostor: true, kills: 1),
            Player(4, impostor: true, kills: 3),
            Player(1),
            Player(2)
        ];
        var record = Rec(players, [], StaticFrames());

        var scene = MatchScenePresets.BuildFinalStretch(record);

        Assert.NotNull(scene);
        Assert.Equal(4, scene.Points[0].FollowPlayerId);
    }

    [Fact]
    public void Final_stretch_falls_back_to_the_last_killer_when_no_impostor_survives()
    {
        MatchPlayer[] players =
        [
            Player(0, impostor: true, state: MatchPlayerState.Dead),
            Player(4, impostor: true, state: MatchPlayerState.Disconnected),
            Player(1),
            Player(2)
        ];
        var record = Rec(players, [Kill(10_000, 4, 1), Kill(20_000, 0, 2)], StaticFrames());

        var scene = MatchScenePresets.BuildFinalStretch(record);

        Assert.NotNull(scene);
        Assert.Equal(0, scene.Points[0].FollowPlayerId);
    }

    [Fact]
    public void Final_stretch_ignores_dead_impostors_even_with_more_kills()
    {
        MatchPlayer[] players =
        [
            Player(0, impostor: true, state: MatchPlayerState.Dead, kills: 5),
            Player(4, impostor: true, kills: 1),
            Player(1)
        ];
        var record = Rec(players, [], StaticFrames());

        var scene = MatchScenePresets.BuildFinalStretch(record);

        Assert.NotNull(scene);
        Assert.Equal(4, scene.Points[0].FollowPlayerId);
    }
}
