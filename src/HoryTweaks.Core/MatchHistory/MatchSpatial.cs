namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// Unity-free two-dimensional spatial predicates for recorded map geometry.
/// </summary>
internal static class MatchSpatial
{
    // World-space distance at which a point is treated as lying on a polygon edge.
    private const double BoundaryTolerance = 0.0001;

    /// <summary>
    /// Returns whether <paramref name="polygon"/> is valid enough to evaluate: at least three
    /// vertices (six floats), an even number of flat x,y coordinates, and no NaN or infinity.
    /// The polygon is implicitly closed; the first vertex does not need to be repeated.
    /// </summary>
    internal static bool IsValidPolygon(IReadOnlyList<float> polygon)
    {
        if (polygon.Count < 6 || (polygon.Count & 1) != 0)
            return false;

        for (int i = 0; i < polygon.Count; i++)
        {
            if (!float.IsFinite(polygon[i]))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Returns whether the point lies inside <paramref name="polygon"/> using even-odd ray casting.
    /// Points on an edge or vertex count as inside, so exact boundary positions are not lost between
    /// adjacent rooms. Invalid polygons and non-finite query coordinates return false.
    /// </summary>
    internal static bool ContainsPoint(IReadOnlyList<float> polygon, float x, float y)
    {
        if (!IsValidPolygon(polygon) || !float.IsFinite(x) || !float.IsFinite(y))
            return false;

        bool inside = false;
        int vertexCount = polygon.Count / 2;
        for (int i = 0, j = vertexCount - 1; i < vertexCount; j = i++)
        {
            double xi = polygon[i * 2];
            double yi = polygon[i * 2 + 1];
            double xj = polygon[j * 2];
            double yj = polygon[j * 2 + 1];

            if (IsOnSegment(x, y, xi, yi, xj, yj))
                return true;

            if ((yi > y) != (yj > y))
            {
                double crossingX = xi + (xj - xi) * (y - yi) / (yj - yi);
                if (x < crossingX)
                    inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>
    /// Returns the id of the first room whose polygon contains the point, or null when no room does.
    /// Overlapping polygons are resolved in the order stored in <see cref="MatchMapData.Rooms"/>.
    /// Invalid room polygons are skipped.
    /// </summary>
    /// <remarks>
    /// There is deliberately no nearest-room fallback. Corridors, outdoor connectors and other gaps
    /// are real spaces in Among Us; snapping a point in one of them to the closest room would invent
    /// an alibi the recording does not support. Null is therefore the honest signal for an unmapped
    /// or between-room position.
    /// </remarks>
    internal static string? RoomAt(MatchMapData map, float x, float y)
    {
        ArgumentNullException.ThrowIfNull(map);

        if (!float.IsFinite(x) || !float.IsFinite(y))
            return null;

        for (int i = 0; i < map.Rooms.Count; i++)
        {
            var room = map.Rooms[i];
            if (room is not null && ContainsPoint(room.Polygon, x, y))
                return room.Id;
        }

        return null;
    }

    private static bool IsOnSegment(double x, double y, double x1, double y1, double x2, double y2)
    {
        double edgeX = x2 - x1;
        double edgeY = y2 - y1;
        double pointX = x - x1;
        double pointY = y - y1;
        double lengthSquared = edgeX * edgeX + edgeY * edgeY;

        if (lengthSquared == 0d)
            return pointX * pointX + pointY * pointY <= BoundaryTolerance * BoundaryTolerance;

        double cross = edgeX * pointY - edgeY * pointX;
        double length = Math.Sqrt(lengthSquared);
        if (Math.Abs(cross) / length > BoundaryTolerance)
            return false;

        double along = pointX * edgeX + pointY * edgeY;
        double endpointSlack = BoundaryTolerance * length;
        return along >= -endpointSlack && along <= lengthSquared + endpointSlack;
    }
}
