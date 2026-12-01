using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchSceneModelTests
{
    private static ScenePoint Point(
        int timeMs = 0,
        ScenePointKind kind = ScenePointKind.CameraPosition,
        float x = 1f,
        float y = 2f,
        float zoom = 1.5f,
        byte followPlayerId = MatchIds.Unknown,
        float speed = 1f,
        SceneEasing easing = SceneEasing.Linear,
        bool auto = false) =>
        new(timeMs, kind, x, y, zoom, followPlayerId, speed, easing, auto);

    [Fact]
    public void Point_stores_every_field_as_given()
    {
        var point = new ScenePoint(-2000, ScenePointKind.FollowPlayer, 3.5f, -4.25f, 2.5f, 7, 0.5f, SceneEasing.Smooth, true);

        Assert.Equal(-2000, point.TimeMs);
        Assert.Equal(ScenePointKind.FollowPlayer, point.Kind);
        Assert.Equal(3.5f, point.X);
        Assert.Equal(-4.25f, point.Y);
        Assert.Equal(2.5f, point.Zoom);
        Assert.Equal(7, point.FollowPlayerId);
        Assert.Equal(0.5f, point.Speed);
        Assert.Equal(SceneEasing.Smooth, point.Easing);
        Assert.True(point.Auto);
    }

    [Fact]
    public void Negative_time_is_allowed_so_a_point_can_precede_the_recording()
    {
        var point = Point(timeMs: -5000);

        Assert.Equal(-5000, point.TimeMs);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Zoom_must_be_positive_and_finite(float zoom)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Point(zoom: zoom));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Speed_must_be_positive_and_finite(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Point(speed: speed));
    }

    [Fact]
    public void Smallest_positive_zoom_and_speed_are_valid()
    {
        var point = Point(zoom: 0.001f, speed: 0.001f);

        Assert.Equal(0.001f, point.Zoom);
        Assert.Equal(0.001f, point.Speed);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Camera_coordinates_must_be_finite(float coordinate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Point(x: coordinate));
        Assert.Throws<ArgumentOutOfRangeException>(() => Point(y: coordinate));
    }

    [Fact]
    public void Scene_accepts_points_in_non_decreasing_time_order()
    {
        var scene = new MatchScene([Point(-100), Point(-100), Point(0), Point(5000)]);

        Assert.Equal(4, scene.Points.Count);
    }

    [Fact]
    public void Scene_rejects_out_of_order_points()
    {
        Assert.Throws<ArgumentException>(() => new MatchScene([Point(5000), Point(1000)]));
    }

    [Fact]
    public void Scene_rejects_null_points()
    {
        Assert.Throws<ArgumentException>(() => new MatchScene([Point(0), null!]));
    }

    [Fact]
    public void Scene_copies_the_input_list_so_later_mutation_cannot_corrupt_it()
    {
        var points = new List<ScenePoint> { Point(0) };
        var scene = new MatchScene(points);

        points.Add(Point(1000));
        points[0] = Point(9999);

        var stored = Assert.Single(scene.Points);
        Assert.Equal(0, stored.TimeMs);
    }

    [Fact]
    public void Empty_scene_has_no_points()
    {
        Assert.Empty(MatchScene.Empty.Points);
    }

    [Fact]
    public void Equal_points_compare_equal()
    {
        Assert.Equal(Point(1000, auto: true), Point(1000, auto: true));
        Assert.NotEqual(Point(1000), Point(1001));
    }
}
