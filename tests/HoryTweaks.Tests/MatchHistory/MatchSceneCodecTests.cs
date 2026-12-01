using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchSceneCodecTests
{
    private static ScenePoint Point(
        int timeMs,
        ScenePointKind kind = ScenePointKind.CameraPosition,
        float x = 1.5f,
        float y = -2.25f,
        float zoom = 1.5f,
        byte followPlayerId = MatchIds.Unknown,
        float speed = 1f,
        SceneEasing easing = SceneEasing.Linear,
        bool auto = false) =>
        new(timeMs, kind, x, y, zoom, followPlayerId, speed, easing, auto);

    private static void AssertPointsEqual(ScenePoint expected, ScenePoint actual)
    {
        Assert.Equal(expected.TimeMs, actual.TimeMs);
        Assert.Equal(expected.Kind, actual.Kind);
        Assert.Equal(expected.X, actual.X);
        Assert.Equal(expected.Y, actual.Y);
        Assert.Equal(expected.Zoom, actual.Zoom);
        Assert.Equal(expected.FollowPlayerId, actual.FollowPlayerId);
        Assert.Equal(expected.Speed, actual.Speed);
        Assert.Equal(expected.Easing, actual.Easing);
        Assert.Equal(expected.Auto, actual.Auto);
    }

    [Fact]
    public void Round_trip_preserves_every_field_of_every_point()
    {
        var scene = new MatchScene(
        [
            Point(-2000, ScenePointKind.CameraPosition, 10.5f, -3.75f, 1.5f, speed: 1f, easing: SceneEasing.Linear),
            Point(0, ScenePointKind.FollowPlayer, 11f, -4f, 2.5f, followPlayerId: 7, speed: 0.5f, easing: SceneEasing.Smooth, auto: true),
            Point(3000, ScenePointKind.SpeedOnly, 0f, 0f, 1f, speed: 1f, auto: true),
            Point(5000, ScenePointKind.CameraPosition, 0.001f, 123.456f, 0.5f, speed: 2f, easing: SceneEasing.Smooth)
        ]);

        var decoded = MatchSceneCodec.Decode(MatchSceneCodec.Encode(scene));

        Assert.NotNull(decoded);
        Assert.Equal(scene.Points.Count, decoded.Points.Count);
        for (int i = 0; i < scene.Points.Count; i++)
        {
            AssertPointsEqual(scene.Points[i], decoded.Points[i]);
        }
    }

    [Fact]
    public void Round_trip_of_an_empty_scene()
    {
        var decoded = MatchSceneCodec.Decode(MatchSceneCodec.Encode(MatchScene.Empty));

        Assert.NotNull(decoded);
        Assert.Empty(decoded.Points);
    }

    [Fact]
    public void Encoded_document_carries_version_and_camel_case_enum_names()
    {
        var json = MatchSceneCodec.Encode(new MatchScene([Point(1000, ScenePointKind.FollowPlayer, easing: SceneEasing.Smooth, auto: true)]));

        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"kind\": \"followPlayer\"", json);
        Assert.Contains("\"easing\": \"smooth\"", json);
        Assert.Contains("\"timeMs\": 1000", json);
    }

    [Fact]
    public void Unknown_fields_are_ignored_both_on_the_document_and_on_points()
    {
        const string json = """
        {
          "version": 1,
          "studioHint": "future-field",
          "points": [
            { "timeMs": 1000, "kind": "cameraPosition", "x": 5, "y": 6, "zoom": 1.5, "speed": 1, "easing": "linear", "auto": false, "curve": "bezier" }
          ]
        }
        """;

        var decoded = MatchSceneCodec.Decode(json);

        Assert.NotNull(decoded);
        var point = Assert.Single(decoded.Points);
        Assert.Equal(1000, point.TimeMs);
        Assert.Equal(5f, point.X);
        Assert.Equal(6f, point.Y);
    }

    [Fact]
    public void Future_version_is_rejected()
    {
        var decoded = MatchSceneCodec.Decode("""{ "version": 2, "points": [] }""");

        Assert.Null(decoded);
    }

    [Fact]
    public void Missing_version_reads_as_the_first_format()
    {
        var decoded = MatchSceneCodec.Decode("""{ "points": [ { "timeMs": 100, "zoom": 1.5 } ] }""");

        Assert.NotNull(decoded);
        Assert.Equal(100, Assert.Single(decoded.Points).TimeMs);
    }

    [Fact]
    public void Missing_point_fields_fall_back_to_inert_defaults()
    {
        var decoded = MatchSceneCodec.Decode("""{ "version": 1, "points": [ {} ] }""");

        Assert.NotNull(decoded);
        var point = Assert.Single(decoded.Points);
        Assert.Equal(0, point.TimeMs);
        Assert.Equal(ScenePointKind.CameraPosition, point.Kind);
        Assert.Equal(0f, point.X);
        Assert.Equal(0f, point.Y);
        Assert.Equal(1f, point.Zoom);
        Assert.Equal(MatchIds.Unknown, point.FollowPlayerId);
        Assert.Equal(1f, point.Speed);
        Assert.Equal(SceneEasing.Linear, point.Easing);
        Assert.False(point.Auto);
    }

    [Fact]
    public void Missing_points_list_decodes_as_an_empty_scene()
    {
        var decoded = MatchSceneCodec.Decode("""{ "version": 1 }""");

        Assert.NotNull(decoded);
        Assert.Empty(decoded.Points);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "zoom": 0 } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "zoom": -1 } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "speed": 0 } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 200 }, { "timeMs": 100 } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "kind": "teleport" } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "easing": "bounce" } ] }""")]
    [InlineData("""{ "version": 1, "points": [ { "timeMs": 100, "kind": 7 } ] }""")]
    [InlineData("""{ "version": -1, "points": [] }""")]
    [InlineData("null")]
    public void Corrupt_or_invalid_content_decodes_to_null(string json)
    {
        Assert.Null(MatchSceneCodec.Decode(json));
    }

    [Fact]
    public void Duplicate_timestamps_round_trip_in_order()
    {
        var scene = new MatchScene([Point(1000, x: 1f), Point(1000, x: 2f)]);

        var decoded = MatchSceneCodec.Decode(MatchSceneCodec.Encode(scene));

        Assert.NotNull(decoded);
        Assert.Equal(2, decoded.Points.Count);
        Assert.Equal(1f, decoded.Points[0].X);
        Assert.Equal(2f, decoded.Points[1].X);
    }

    [Fact]
    public void Negative_times_round_trip()
    {
        var scene = new MatchScene([Point(-5000), Point(0)]);

        var decoded = MatchSceneCodec.Decode(MatchSceneCodec.Encode(scene));

        Assert.NotNull(decoded);
        Assert.Equal(-5000, decoded.Points[0].TimeMs);
    }
}
