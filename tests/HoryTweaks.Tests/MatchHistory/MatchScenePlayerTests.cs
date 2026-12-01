using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchScenePlayerTests
{
    private static ScenePoint Fixed(int timeMs, float x, float y, float zoom = 1f, float speed = 1f, SceneEasing easing = SceneEasing.Linear, bool auto = false) =>
        new(timeMs, ScenePointKind.CameraPosition, x, y, zoom, MatchIds.Unknown, speed, easing, auto);

    private static ScenePoint Follow(int timeMs, byte playerId, float x = 0f, float y = 0f, float zoom = 2f, float speed = 1f, SceneEasing easing = SceneEasing.Linear) =>
        new(timeMs, ScenePointKind.FollowPlayer, x, y, zoom, playerId, speed, easing, false);

    private static ScenePoint Speed(int timeMs, float speed) =>
        new(timeMs, ScenePointKind.SpeedOnly, 0f, 0f, 1f, MatchIds.Unknown, speed, SceneEasing.Linear, false);

    private static SceneCameraState Eval(MatchScene scene, int timeMs) =>
        MatchScenePlayer.Evaluate(scene, timeMs);

    [Fact]
    public void Empty_scene_never_takes_the_camera()
    {
        var state = Eval(MatchScene.Empty, 5000);

        Assert.False(state.HasCamera);
        Assert.Null(state.FollowPlayerId);
        Assert.Equal(1f, state.Speed);
    }

    [Fact]
    public void Before_the_first_point_the_studio_camera_stays_free()
    {
        var scene = new MatchScene([Fixed(1000, 10f, 20f, 2f)]);

        var state = Eval(scene, 999);

        Assert.False(state.HasCamera);
        Assert.Equal(1f, state.Speed);
    }

    [Fact]
    public void Exactly_on_the_point_the_camera_is_fully_engaged()
    {
        var scene = new MatchScene([Fixed(1000, 10f, 20f, 2f, speed: 0.5f)]);

        var state = Eval(scene, 1000);

        Assert.True(state.HasCamera);
        Assert.Equal(10f, state.CameraX);
        Assert.Equal(20f, state.CameraY);
        Assert.Equal(2f, state.Zoom);
        Assert.Equal(0.5f, state.Speed);
        Assert.Null(state.FollowPlayerId);
    }

    [Fact]
    public void After_the_last_point_the_camera_holds_its_final_state()
    {
        var scene = new MatchScene([Fixed(1000, 10f, 20f, 2f, speed: 0.5f)]);

        var state = Eval(scene, 999_999);

        Assert.True(state.HasCamera);
        Assert.Equal(10f, state.CameraX);
        Assert.Equal(20f, state.CameraY);
        Assert.Equal(2f, state.Zoom);
        Assert.Equal(0.5f, state.Speed);
    }

    [Fact]
    public void Fixed_positions_interpolate_linearly_between_points()
    {
        var scene = new MatchScene([Fixed(0, 0f, 0f, 1f), Fixed(4000, 8f, -4f, 2f)]);

        var state = Eval(scene, 2000);

        Assert.Equal(4f, state.CameraX);
        Assert.Equal(-2f, state.CameraY);
        Assert.Equal(1.5f, state.Zoom);
    }

    [Fact]
    public void Interpolation_uses_the_easing_of_the_point_being_arrived_at()
    {
        // Same segment twice, once per easing of the second point. At the midpoint smoothstep
        // coincides with linear, so the sample is taken at a quarter of the span.
        var linear = new MatchScene([Fixed(0, 0f, 0f, 1f, easing: SceneEasing.Smooth), Fixed(4000, 8f, 0f, 3f, easing: SceneEasing.Linear)]);
        var smooth = new MatchScene([Fixed(0, 0f, 0f, 1f, easing: SceneEasing.Linear), Fixed(4000, 8f, 0f, 3f, easing: SceneEasing.Smooth)]);

        var linearState = Eval(linear, 1000);
        var smoothState = Eval(smooth, 1000);

        // Raw progress is 0.25: linear x = 2, zoom = 1.5; smoothstep(0.25) = 0.15625, x = 1.25, zoom = 1.3125.
        Assert.Equal(2f, linearState.CameraX, 4);
        Assert.Equal(1.5f, linearState.Zoom, 4);
        Assert.Equal(1.25f, smoothState.CameraX, 4);
        Assert.Equal(1.3125f, smoothState.Zoom, 4);
    }

    [Fact]
    public void Easing_of_the_point_being_left_plays_no_role()
    {
        var smoothOut = new MatchScene([Fixed(0, 0f, 0f, easing: SceneEasing.Smooth), Fixed(4000, 8f, 0f, easing: SceneEasing.Linear)]);
        var linearOut = new MatchScene([Fixed(0, 0f, 0f, easing: SceneEasing.Linear), Fixed(4000, 8f, 0f, easing: SceneEasing.Linear)]);

        Assert.Equal(Eval(linearOut, 1000).CameraX, Eval(smoothOut, 1000).CameraX);
    }

    [Fact]
    public void Interpolation_is_continuous_across_the_arrival_instant()
    {
        var scene = new MatchScene([Fixed(0, 0f, 0f, 1f), Fixed(4000, 8f, 0f, 2f)]);

        var justBefore = Eval(scene, 3999);
        var exact = Eval(scene, 4000);

        Assert.Equal(8f, exact.CameraX);
        Assert.Equal(2f, exact.Zoom);
        Assert.InRange(justBefore.CameraX, 7.9f, 8f);
    }

    [Fact]
    public void Speed_steps_at_points_and_never_interpolates()
    {
        var scene = new MatchScene([Fixed(0, 0f, 0f, speed: 1f), Fixed(4000, 8f, 0f, speed: 0.5f)]);

        Assert.Equal(1f, Eval(scene, 0).Speed);
        Assert.Equal(1f, Eval(scene, 3999).Speed);
        Assert.Equal(0.5f, Eval(scene, 4000).Speed);
    }

    [Fact]
    public void Speed_only_points_change_speed_without_touching_the_camera()
    {
        var scene = new MatchScene([Fixed(0, 10f, 20f, 2f), Speed(2000, 0.5f)]);

        var before = Eval(scene, 1999);
        var after = Eval(scene, 2000);

        Assert.Equal(1f, before.Speed);
        Assert.Equal(0.5f, after.Speed);
        Assert.Equal(10f, after.CameraX);
        Assert.Equal(20f, after.CameraY);
        Assert.Equal(2f, after.Zoom);
    }

    [Fact]
    public void Speed_only_points_do_not_interrupt_camera_interpolation()
    {
        // The speed change in the middle of the segment must not reset the camera's travel.
        var scene = new MatchScene([Fixed(0, 0f, 0f, 1f), Speed(2000, 0.5f), Fixed(4000, 8f, 0f, 2f)]);

        var state = Eval(scene, 3000);

        Assert.Equal(6f, state.CameraX);
        Assert.Equal(1.75f, state.Zoom);
        Assert.Equal(0.5f, state.Speed);
    }

    [Fact]
    public void Speed_only_before_any_camera_point_leaves_the_camera_free_but_applies_speed()
    {
        var scene = new MatchScene([Speed(500, 2f), Fixed(5000, 10f, 10f)]);

        var state = Eval(scene, 1000);

        Assert.False(state.HasCamera);
        Assert.Equal(2f, state.Speed);
    }

    [Fact]
    public void Follow_points_report_the_player_and_hold_the_baked_position()
    {
        var scene = new MatchScene([Follow(1000, 7, x: 3f, y: 4f, zoom: 2.5f)]);

        var state = Eval(scene, 1500);

        Assert.True(state.HasCamera);
        Assert.Equal((byte)7, state.FollowPlayerId);
        Assert.Equal(3f, state.CameraX);
        Assert.Equal(4f, state.CameraY);
        Assert.Equal(2.5f, state.Zoom);
    }

    [Fact]
    public void While_following_the_position_does_not_interpolate_but_the_zoom_does()
    {
        // Follow segment into a fixed wide shot: position hint frozen at the follow point's baked
        // coordinates the whole way, zoom draining towards the arrival the entire segment.
        var scene = new MatchScene([Follow(0, 7, x: 3f, y: 4f, zoom: 2f), Fixed(4000, 20f, 20f, 1f)]);

        var state = Eval(scene, 2000);

        Assert.Equal((byte)7, state.FollowPlayerId);
        Assert.Equal(3f, state.CameraX);
        Assert.Equal(4f, state.CameraY);
        Assert.Equal(1.5f, state.Zoom);
    }

    [Fact]
    public void Follow_engagement_switches_exactly_at_the_follow_point()
    {
        var scene = new MatchScene([Fixed(0, 0f, 0f), Follow(4000, 9, x: 8f, y: 0f)]);

        Assert.Null(Eval(scene, 3999).FollowPlayerId);
        Assert.Equal((byte)9, Eval(scene, 4000).FollowPlayerId);
    }

    [Fact]
    public void Fixed_camera_interpolates_towards_a_follow_points_baked_position()
    {
        // The rendezvous pan: the baked coordinates of the follow point are where the player will
        // be when the follow engages, so the fixed camera drifts exactly there while approaching.
        var scene = new MatchScene([Fixed(0, 0f, 0f), Follow(4000, 9, x: 8f, y: 4f)]);

        var state = Eval(scene, 2000);

        Assert.Null(state.FollowPlayerId);
        Assert.Equal(4f, state.CameraX);
        Assert.Equal(2f, state.CameraY);
    }

    [Fact]
    public void Follow_target_switches_stepwise_between_follow_points()
    {
        var scene = new MatchScene([Follow(0, 7), Follow(4000, 9)]);

        Assert.Equal((byte)7, Eval(scene, 3999).FollowPlayerId);
        Assert.Equal((byte)9, Eval(scene, 4000).FollowPlayerId);
    }

    [Fact]
    public void Duplicate_timestamps_resolve_last_wins()
    {
        var scene = new MatchScene([Fixed(1000, 1f, 1f), Fixed(1000, 2f, 2f)]);

        var state = Eval(scene, 1000);

        Assert.Equal(2f, state.CameraX);
        Assert.Equal(2f, state.CameraY);
    }

    [Fact]
    public void Negative_time_points_are_in_force_when_the_replay_starts()
    {
        var scene = new MatchScene([Fixed(-2000, 5f, 5f), Fixed(2000, 10f, 5f)]);

        var state = Eval(scene, 0);

        Assert.True(state.HasCamera);
        // Halfway through the segment: x = 7.5.
        Assert.Equal(7.5f, state.CameraX);
    }

    [Fact]
    public void Evaluation_handles_times_before_any_point_even_with_negative_first_point()
    {
        var scene = new MatchScene([Fixed(-2000, 5f, 5f)]);

        Assert.False(Eval(scene, -2001).HasCamera);
        Assert.True(Eval(scene, -2000).HasCamera);
    }
}
