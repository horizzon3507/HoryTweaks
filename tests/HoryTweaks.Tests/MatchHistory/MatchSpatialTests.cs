using HoryTweaks.Core.MatchHistory;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchSpatialTests
{
    private static float[] Square => [0f, 0f, 4f, 0f, 4f, 4f, 0f, 4f];

    private static MatchRoomData Rectangle(string id, float x1, float y1, float x2, float y2) =>
        new(id, [x1, y1, x2, y1, x2, y2, x1, y2]);

    [Fact]
    public void ContainsPoint_classifies_points_inside_and_outside_a_square()
    {
        Assert.True(MatchSpatial.ContainsPoint(Square, 2f, 2f));
        Assert.True(MatchSpatial.ContainsPoint(Square, 0.001f, 3.999f));
        Assert.False(MatchSpatial.ContainsPoint(Square, -0.001f, 2f));
        Assert.False(MatchSpatial.ContainsPoint(Square, 4.001f, 2f));
        Assert.False(MatchSpatial.ContainsPoint(Square, 2f, -0.001f));
        Assert.False(MatchSpatial.ContainsPoint(Square, 2f, 4.001f));
    }

    [Fact]
    public void ContainsPoint_accepts_a_triangle_of_exactly_six_floats()
    {
        float[] triangle = [0f, 0f, 4f, 0f, 0f, 4f];

        Assert.True(MatchSpatial.ContainsPoint(triangle, 0.5f, 0.5f));
        Assert.False(MatchSpatial.ContainsPoint(triangle, 3f, 3f));
    }

    [Fact]
    public void ContainsPoint_treats_edges_and_vertices_as_inside()
    {
        Assert.True(MatchSpatial.ContainsPoint(Square, 2f, 0f));
        Assert.True(MatchSpatial.ContainsPoint(Square, 4f, 2f));
        Assert.True(MatchSpatial.ContainsPoint(Square, 0f, 0f));
        Assert.True(MatchSpatial.ContainsPoint(Square, 4f, 4f));
    }

    [Fact]
    public void ContainsPoint_handles_concave_polygons()
    {
        // A U-shaped polygon: the center bottom is inside, the notch above it is outside.
        float[] polygon =
        [
            0f, 0f,
            6f, 0f,
            6f, 6f,
            4f, 6f,
            4f, 2f,
            2f, 2f,
            2f, 6f,
            0f, 6f
        ];

        Assert.True(MatchSpatial.ContainsPoint(polygon, 3f, 1f));
        Assert.True(MatchSpatial.ContainsPoint(polygon, 1f, 3f));
        Assert.False(MatchSpatial.ContainsPoint(polygon, 3f, 3f));
    }

    [Fact]
    public void ContainsPoint_counts_a_ray_through_a_vertex_once()
    {
        // The horizontal ray from y = 0 passes exactly through both diamond vertices.
        float[] diamond = [0f, 0f, 2f, 2f, 4f, 0f, 2f, -2f];

        Assert.True(MatchSpatial.ContainsPoint(diamond, 1f, 0f));
        Assert.True(MatchSpatial.ContainsPoint(diamond, 2f, 0f));
        Assert.False(MatchSpatial.ContainsPoint(diamond, -1f, 0f));
        Assert.False(MatchSpatial.ContainsPoint(diamond, 5f, 0f));
    }

    [Fact]
    public void ContainsPoint_rejects_invalid_polygons_and_query_coordinates()
    {
        Assert.False(MatchSpatial.ContainsPoint([], 0f, 0f));
        Assert.False(MatchSpatial.ContainsPoint([0f, 0f, 1f, 1f], 0f, 0f));
        Assert.False(MatchSpatial.ContainsPoint([0f, 0f, 2f, 0f, 1f], 0f, 0f));
        Assert.False(MatchSpatial.ContainsPoint([0f, 0f, 2f, 0f, float.NaN, 2f], 1f, 1f));
        Assert.False(MatchSpatial.ContainsPoint([0f, 0f, 2f, 0f, float.PositiveInfinity, 2f], 1f, 1f));
        Assert.False(MatchSpatial.ContainsPoint(Square, float.NaN, 2f));
        Assert.False(MatchSpatial.ContainsPoint(Square, 2f, float.NegativeInfinity));
    }

    [Fact]
    public void IsValidPolygon_requires_at_least_three_finite_xy_vertices()
    {
        Assert.True(MatchSpatial.IsValidPolygon([0f, 0f, 1f, 0f, 0f, 1f]));
        Assert.False(MatchSpatial.IsValidPolygon([]));
        Assert.False(MatchSpatial.IsValidPolygon([0f, 0f, 1f, 0f]));
        Assert.False(MatchSpatial.IsValidPolygon([0f, 0f, 1f, 0f, 0f]));
        Assert.False(MatchSpatial.IsValidPolygon([0f, 0f, 1f, 0f, 0f, float.NaN]));
    }

    [Fact]
    public void RoomAt_returns_the_containing_room_id()
    {
        var map = new MatchMapData(
            [Rectangle("Cafeteria", 0f, 0f, 4f, 4f), Rectangle("Weapons", 10f, 0f, 14f, 4f)],
            []);

        Assert.Equal("Cafeteria", MatchSpatial.RoomAt(map, 2f, 2f));
        Assert.Equal("Weapons", MatchSpatial.RoomAt(map, 12f, 2f));
    }

    [Fact]
    public void RoomAt_returns_null_between_rooms_instead_of_snapping_to_the_nearest_one()
    {
        var map = new MatchMapData(
            [Rectangle("Cafeteria", 0f, 0f, 4f, 4f), Rectangle("Weapons", 10f, 0f, 14f, 4f)],
            []);

        Assert.Null(MatchSpatial.RoomAt(map, 7f, 2f));
        Assert.Null(MatchSpatial.RoomAt(map, 9.999f, 2f));
        Assert.Null(MatchSpatial.RoomAt(map, 2f, 10f));
    }

    [Fact]
    public void RoomAt_treats_a_room_boundary_as_inside_that_room()
    {
        var map = new MatchMapData([Rectangle("Cafeteria", 0f, 0f, 4f, 4f)], []);

        Assert.Equal("Cafeteria", MatchSpatial.RoomAt(map, 4f, 2f));
        Assert.Equal("Cafeteria", MatchSpatial.RoomAt(map, 0f, 0f));
    }

    [Fact]
    public void RoomAt_skips_invalid_polygons()
    {
        var invalid = new MatchRoomData("Broken", [0f, 0f, 10f, 0f]);
        var valid = Rectangle("Cafeteria", 0f, 0f, 4f, 4f);
        var map = new MatchMapData([invalid, valid], []);
        var onlyInvalid = new MatchMapData([invalid], []);

        Assert.Equal("Cafeteria", MatchSpatial.RoomAt(map, 2f, 2f));
        Assert.Null(MatchSpatial.RoomAt(onlyInvalid, 2f, 2f));
    }

    [Fact]
    public void RoomAt_uses_room_order_for_overlapping_polygons()
    {
        var first = Rectangle("First", 0f, 0f, 4f, 4f);
        var second = Rectangle("Second", 2f, 2f, 6f, 6f);
        var map = new MatchMapData([first, second], []);

        Assert.Equal("First", MatchSpatial.RoomAt(map, 3f, 3f));
    }

    [Fact]
    public void RoomAt_returns_null_for_empty_maps_and_nonfinite_coordinates()
    {
        var empty = new MatchMapData([], []);
        var map = new MatchMapData([Rectangle("Cafeteria", 0f, 0f, 4f, 4f)], []);

        Assert.Null(MatchSpatial.RoomAt(empty, 0f, 0f));
        Assert.Null(MatchSpatial.RoomAt(map, float.NaN, 2f));
        Assert.Null(MatchSpatial.RoomAt(map, 2f, float.PositiveInfinity));
    }
}
