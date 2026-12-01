using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchSceneAutoTests
{
    private static MatchPlayer Player(byte id, bool impostor = false) =>
        new(id, $"P{id}", 0, 0, impostor, false, false, MatchPlayerState.Alive, 0, 0, 0, "", "", "");

    private static MatchPosition Pos(byte id, float x, float y) =>
        new(id, x, y, MatchPositionFlags.None);

    private static MatchEvent Kill(int timeMs, byte killer, byte victim, float x = 0f, float y = 0f) =>
        new(timeMs, MatchEventKind.Kill, killer, victim, 0, x, y);

    private static MatchRecord Rec(
        MatchEvent[] events,
        MatchFrame[] frames,
        int durationMs = 120_000,
        MatchPlayer[]? players = null) =>
        new(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            durationMs,
            0,
            1f,
            false,
            false,
            0,
            true,
            players ?? [Player(0, impostor: true), Player(1), Player(2), Player(3)],
            events,
            frames);

    // Killer 0 at (10, 0), victim 1 at (8, 0), reporter 2 at (20, 0), far player 3 at (-30, 0).
    // Frozen in a single frame, so every sampled time reads the same positions.
    private static MatchFrame[] StaticFrames() =>
        [new(0, [Pos(0, 10f, 0f), Pos(1, 8f, 0f), Pos(2, 20f, 0f), Pos(3, -30f, 0f)])];

    [Fact]
    public void Two_spaced_kills_produce_the_full_opening_closeup_release_structure()
    {
        var record = Rec([Kill(10_000, 0, 1, 8f, 0f), Kill(40_000, 0, 2, 20f, 0f)], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        Assert.Equal(5, scene.Points.Count);
        Assert.All(scene.Points, point => Assert.True(point.Auto));

        var opening = scene.Points[0];
        Assert.Equal(0, opening.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, opening.Kind);
        Assert.Equal(1f, opening.Zoom);
        Assert.Equal(1f, opening.Speed);

        var firstCloseup = scene.Points[1];
        Assert.Equal(10_000, firstCloseup.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, firstCloseup.Kind);
        Assert.Equal(0, firstCloseup.FollowPlayerId);
        Assert.Equal(2.5f, firstCloseup.Zoom);
        Assert.Equal(10f, firstCloseup.X);
        Assert.Equal(0f, firstCloseup.Y);

        var firstRelease = scene.Points[2];
        Assert.Equal(19_000, firstRelease.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, firstRelease.Kind);
        Assert.Equal(1f, firstRelease.Zoom);
        Assert.Equal(SceneEasing.Smooth, firstRelease.Easing);

        var secondCloseup = scene.Points[3];
        Assert.Equal(40_000, secondCloseup.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, secondCloseup.Kind);
        Assert.Equal(0, secondCloseup.FollowPlayerId);

        var secondRelease = scene.Points[4];
        Assert.Equal(49_000, secondRelease.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, secondRelease.Kind);
    }

    [Fact]
    public void Events_in_a_burst_share_no_wide_shot_between_them()
    {
        // Two kills five seconds apart: the first one's release window is broken by the second.
        var record = Rec([Kill(10_000, 0, 1, 8f, 0f), Kill(15_000, 0, 2, 20f, 0f)], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        Assert.Equal(4, scene.Points.Count);
        Assert.Equal(0, scene.Points[0].TimeMs);
        Assert.Equal(10_000, scene.Points[1].TimeMs);
        Assert.Equal(15_000, scene.Points[2].TimeMs);
        // Only the burst's final event earns a release, nine seconds after it.
        Assert.Equal(24_000, scene.Points[3].TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, scene.Points[3].Kind);
    }

    [Fact]
    public void Release_is_suppressed_when_the_next_event_lands_exactly_on_it()
    {
        var record = Rec([Kill(10_000, 0, 1, 8f, 0f), Kill(19_000, 0, 2, 20f, 0f)], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        // No release at 19000 for the first kill: the second kill owns that instant.
        Assert.DoesNotContain(scene.Points, point => point.TimeMs == 19_000 && point.Kind == ScenePointKind.CameraPosition);
        Assert.Contains(scene.Points, point => point.TimeMs == 19_000 && point.Kind == ScenePointKind.FollowPlayer);
    }

    [Fact]
    public void Release_is_suppressed_past_the_end_of_the_match()
    {
        var record = Rec([Kill(55_000, 0, 1, 8f, 0f)], StaticFrames(), durationMs: 60_000);

        var scene = MatchSceneAuto.Build(record);

        // The release would land at 64000, four seconds after the replay is over: never emitted.
        Assert.Equal(2, scene.Points.Count);
        Assert.Equal(0, scene.Points[0].TimeMs);
        Assert.Equal(55_000, scene.Points[1].TimeMs);
    }

    [Fact]
    public void Match_without_main_events_gets_only_the_opening_wide_shot()
    {
        var record = Rec([], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        var point = Assert.Single(scene.Points);
        Assert.Equal(0, point.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, point.Kind);
        Assert.Equal(1f, point.Zoom);
    }

    [Fact]
    public void Opening_shot_sits_on_the_centroid_of_all_positions()
    {
        var record = Rec([], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        // (10 + 8 + 20 - 30) / 4 = 2 on x, 0 on y.
        Assert.Equal(2f, scene.Points[0].X);
        Assert.Equal(0f, scene.Points[0].Y);
    }

    [Fact]
    public void Report_and_emergency_follow_their_initiator_at_medium_zoom()
    {
        var report = new MatchEvent(10_000, MatchEventKind.BodyReport, 2, 1, 0, 0f, 0f);
        var emergency = new MatchEvent(40_000, MatchEventKind.EmergencyMeeting, 3, MatchIds.Unknown, 0, 0f, 0f);
        var record = Rec([report, emergency], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        var reportPoint = scene.Points[1];
        Assert.Equal(ScenePointKind.FollowPlayer, reportPoint.Kind);
        Assert.Equal(2, reportPoint.FollowPlayerId);
        Assert.Equal(2f, reportPoint.Zoom);
        // Report events carry no position; the anchor is the reporter's frame position.
        Assert.Equal(20f, reportPoint.X);

        var emergencyPoint = scene.Points[3];
        Assert.Equal(ScenePointKind.FollowPlayer, emergencyPoint.Kind);
        Assert.Equal(3, emergencyPoint.FollowPlayerId);
        Assert.Equal(2f, emergencyPoint.Zoom);
    }

    [Fact]
    public void Ejection_follows_the_ejected_at_the_widest_closeup()
    {
        var ejected = new MatchEvent(10_000, MatchEventKind.Ejected, MatchIds.Unknown, 2, 0, 20f, 0f);
        var record = Rec([ejected], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        var point = scene.Points[1];
        Assert.Equal(ScenePointKind.FollowPlayer, point.Kind);
        Assert.Equal(2, point.FollowPlayerId);
        Assert.Equal(1.5f, point.Zoom);
    }

    [Fact]
    public void Kill_with_unknown_killer_follows_the_victim_instead()
    {
        var record = Rec([Kill(10_000, MatchIds.Unknown, 1, 8f, 0f)], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        var point = scene.Points[1];
        Assert.Equal(ScenePointKind.FollowPlayer, point.Kind);
        Assert.Equal(1, point.FollowPlayerId);
    }

    [Fact]
    public void Subject_missing_from_frames_degrades_to_a_fixed_camera()
    {
        // Player 9 does not exist in any frame; the kill event position becomes the anchor.
        var record = Rec([Kill(10_000, 9, 1, 8f, 0f)], StaticFrames());

        var scene = MatchSceneAuto.Build(record);

        var point = scene.Points[1];
        Assert.Equal(ScenePointKind.CameraPosition, point.Kind);
        Assert.Equal(8f, point.X);
        Assert.Equal(0f, point.Y);
    }

    [Fact]
    public void Release_lands_where_the_followed_player_is_at_release_time()
    {
        // The killer walks from (10, 0) at t = 0 to (12, 0) at t = 20000 — short enough steps to
        // interpolate rather than snap. At release time 19000 interpolation puts them at x = 11.9.
        MatchFrame[] frames =
        [
            new(0, [Pos(0, 10f, 0f), Pos(1, 8f, 0f)]),
            new(20_000, [Pos(0, 12f, 0f), Pos(1, 8f, 0f)])
        ];
        var record = Rec([Kill(10_000, 0, 1, 8f, 0f)], frames);

        var scene = MatchSceneAuto.Build(record);

        var release = scene.Points[2];
        Assert.Equal(19_000, release.TimeMs);
        Assert.Equal(11.9f, release.X, 1);
    }

    [Fact]
    public void The_scene_evaluates_into_a_coherent_replay()
    {
        // End-to-end sanity through the player: the auto scene of two spaced kills drives the
        // camera wide first, tight on the killer through the action, then wide again.
        var record = Rec([Kill(10_000, 0, 1, 8f, 0f), Kill(40_000, 0, 2, 20f, 0f)], StaticFrames());
        var scene = MatchSceneAuto.Build(record);

        var early = MatchScenePlayer.Evaluate(scene, 5_000);
        Assert.Null(early.FollowPlayerId);
        Assert.True(early.HasCamera);

        var action = MatchScenePlayer.Evaluate(scene, 12_000);
        Assert.Equal((byte)0, action.FollowPlayerId);

        // Exactly on the release the camera is fully wide; between actions the zoom drifts back
        // up towards the next close-up, which is the director's slow anticipation push-in.
        var release = MatchScenePlayer.Evaluate(scene, 19_000);
        Assert.Null(release.FollowPlayerId);
        Assert.Equal(1f, release.Zoom);

        var quiet = MatchScenePlayer.Evaluate(scene, 25_000);
        Assert.Null(quiet.FollowPlayerId);
        Assert.True(quiet.Zoom > 1f);

        var speed = MatchScenePlayer.Evaluate(scene, 12_000);
        Assert.Equal(1f, speed.Speed);
    }
}
