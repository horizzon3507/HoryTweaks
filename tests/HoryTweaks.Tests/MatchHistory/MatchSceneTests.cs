using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

/// <summary>
/// Covers the cinematic scene model, sidecar codec and player evaluation — the pieces the studio
/// camera and the export pipeline rely on, written after the fact because the original authoring
/// pass was interrupted before its tests landed.
/// </summary>
public class MatchSceneTests
{
    private static ScenePoint Camera(int time, float x = 0f, float y = 0f, float zoom = 1f, float speed = 1f, SceneEasing easing = SceneEasing.Linear, bool auto = false)
    {
        return new ScenePoint(time, ScenePointKind.CameraPosition, x, y, zoom, MatchIds.Unknown, speed, easing, auto);
    }

    private static ScenePoint Follow(int time, byte playerId, float zoom = 2f, float x = 0f, float y = 0f)
    {
        return new ScenePoint(time, ScenePointKind.FollowPlayer, x, y, zoom, playerId, 1f, SceneEasing.Smooth, false);
    }

    private static ScenePoint Speed(int time, float speed)
    {
        return new ScenePoint(time, ScenePointKind.SpeedOnly, 0f, 0f, 1f, MatchIds.Unknown, speed, SceneEasing.Linear, false);
    }

    [Fact]
    public void ScenePoint_rejects_non_positive_zoom_and_speed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Camera(0, zoom: 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Camera(0, zoom: -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Camera(0, speed: 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Camera(0, zoom: float.NaN));
    }

    [Fact]
    public void MatchScene_rejects_unordered_points_but_allows_duplicates()
    {
        Assert.Throws<ArgumentException>(() => new MatchScene([Camera(1000), Camera(500)]));
        var scene = new MatchScene([Camera(1000), Follow(1000, 3)]);
        Assert.Equal(2, scene.Points.Count);
    }

    [Fact]
    public void Codec_round_trips_all_point_kinds()
    {
        var scene = new MatchScene([
            Camera(-500, 1.5f, -2.5f, 1.25f, 1f, SceneEasing.Smooth, true),
            Follow(1000, 7, 2.5f, 3f, 4f),
            Speed(2000, 0.5f)
        ]);

        var decoded = MatchSceneCodec.Decode(MatchSceneCodec.Encode(scene));

        Assert.NotNull(decoded);
        Assert.Equal(3, decoded.Points.Count);
        Assert.Equal(-500, decoded.Points[0].TimeMs);
        Assert.Equal(1.5f, decoded.Points[0].X);
        Assert.Equal(-2.5f, decoded.Points[0].Y);
        Assert.Equal(1.25f, decoded.Points[0].Zoom);
        Assert.True(decoded.Points[0].Auto);
        Assert.Equal(SceneEasing.Smooth, decoded.Points[0].Easing);
        Assert.Equal(ScenePointKind.FollowPlayer, decoded.Points[1].Kind);
        Assert.Equal((byte)7, decoded.Points[1].FollowPlayerId);
        Assert.Equal(2.5f, decoded.Points[1].Zoom);
        Assert.Equal(ScenePointKind.SpeedOnly, decoded.Points[2].Kind);
        Assert.Equal(0.5f, decoded.Points[2].Speed);
    }

    [Fact]
    public void Codec_rejects_newer_versions_and_invariant_violations()
    {
        Assert.Null(MatchSceneCodec.Decode("{\"version\":999,\"points\":[]}"));
        Assert.Null(MatchSceneCodec.Decode("{\"version\":1,\"points\":[{\"timeMs\":0,\"zoom\":0}]}"));
        Assert.Null(MatchSceneCodec.Decode("not json"));
        Assert.Null(MatchSceneCodec.Decode("{\"version\":1,\"points\":[{\"timeMs\":1000},{\"timeMs\":500}]}"));
    }

    [Fact]
    public void Codec_tolerates_missing_fields_and_unknown_properties()
    {
        // Missing version reads as the first format; missing point fields fall back to inert defaults.
        var decoded = MatchSceneCodec.Decode("{\"points\":[{\"timeMs\":100,\"futureField\":true}],\"futureRoot\":42}");

        Assert.NotNull(decoded);
        Assert.Single(decoded.Points);
        Assert.Equal(100, decoded.Points[0].TimeMs);
        Assert.Equal(1f, decoded.Points[0].Zoom);
        Assert.Equal(1f, decoded.Points[0].Speed);
    }

    [Fact]
    public void Player_before_first_point_keeps_camera_free_at_speed_one()
    {
        var scene = new MatchScene([Camera(1000, 5f, 5f, 2f)]);
        var state = MatchScenePlayer.Evaluate(scene, 500);

        Assert.False(state.HasCamera);
        Assert.Equal(1f, state.Speed);
        Assert.Null(state.FollowPlayerId);
    }

    [Fact]
    public void Player_interpolates_fixed_camera_positions_and_zoom()
    {
        var scene = new MatchScene([
            Camera(0, 0f, 0f, 1f),
            Camera(1000, 10f, 20f, 3f)
        ]);

        var mid = MatchScenePlayer.Evaluate(scene, 500);

        Assert.True(mid.HasCamera);
        Assert.Equal(5f, mid.CameraX, 3);
        Assert.Equal(10f, mid.CameraY, 3);
        Assert.Equal(2f, mid.Zoom, 3);
    }

    [Fact]
    public void Player_smooth_easing_settles_at_both_ends()
    {
        var scene = new MatchScene([
            Camera(0, 0f, 0f, 1f),
            Camera(1000, 10f, 0f, 1f, 1f, SceneEasing.Smooth)
        ]);

        // Smoothstep(0.5) == 0.5 but with zero slope; the ends must land exactly.
        Assert.Equal(0f, MatchScenePlayer.Evaluate(scene, 0).CameraX, 3);
        Assert.Equal(10f, MatchScenePlayer.Evaluate(scene, 1000).CameraX, 3);
        Assert.Equal(5f, MatchScenePlayer.Evaluate(scene, 500).CameraX, 3);
    }

    [Fact]
    public void Player_speed_steps_and_never_interpolates()
    {
        var scene = new MatchScene([
            Camera(0, 0f, 0f, 1f, 1f),
            Speed(1000, 0.5f)
        ]);

        Assert.Equal(1f, MatchScenePlayer.Evaluate(scene, 999).Speed);
        Assert.Equal(0.5f, MatchScenePlayer.Evaluate(scene, 1000).Speed);
    }

    [Fact]
    public void Player_speed_only_points_do_not_interrupt_camera_mode()
    {
        var scene = new MatchScene([
            Follow(0, 4),
            Speed(500, 0.5f)
        ]);

        var state = MatchScenePlayer.Evaluate(scene, 750);

        Assert.Equal((byte)4, state.FollowPlayerId);
        Assert.Equal(0.5f, state.Speed);
    }

    [Fact]
    public void Player_follow_segments_hold_the_baked_hint_without_interpolating()
    {
        var scene = new MatchScene([
            Follow(0, 4, 2f, 8f, 8f),
            Camera(1000, 0f, 0f, 1f)
        ]);

        var state = MatchScenePlayer.Evaluate(scene, 500);

        // Zoom travels toward the arrival point, but position must not pretend to know the player's path.
        Assert.Equal(8f, state.CameraX);
        Assert.Equal(8f, state.CameraY);
        Assert.True(state.Zoom is > 1f and < 2f);
    }

    [Fact]
    public void Player_duplicate_timestamps_resolve_last_wins()
    {
        var scene = new MatchScene([
            Camera(1000, 1f, 1f, 1f),
            Camera(1000, 9f, 9f, 9f)
        ]);

        var state = MatchScenePlayer.Evaluate(scene, 1000);
        Assert.Equal(9f, state.CameraX);
    }

    [Fact]
    public void Player_empty_scene_is_free_everywhere()
    {
        var state = MatchScenePlayer.Evaluate(MatchScene.Empty, 12345);
        Assert.False(state.HasCamera);
        Assert.Equal(1f, state.Speed);
    }
}
