namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Rebuilds the investigative snapshot of every kill in a recorded match: who shared the victim's room,
/// who was close enough to reach the body but outside the room, and who was too far to matter.
/// Records without map data (pre-v3) degrade to distance-only classification, and corridor kills
/// classify purely by distance because a corridor is no room to share.
/// </summary>
internal static class AlibiAnalysis
{
    /// <summary>
    /// Distance in world units under which a player outside the victim's room still counts as nearby.
    /// </summary>
    internal const float NearDistance = 5f;

    private const float NearDistanceSquared = NearDistance * NearDistance;

    /// <summary>
    /// Builds one <see cref="AlibiReport"/> per recorded kill, in event order.
    /// </summary>
    internal static IReadOnlyList<AlibiReport> Build(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var reports = new List<AlibiReport>();
        var sampler = new MatchSampler(record);
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind != MatchEventKind.Kill)
                continue;

            reports.Add(BuildKillReport(record, matchEvent, sampler));
        }

        return reports;
    }

    private static AlibiReport BuildKillReport(MatchRecord record, MatchEvent kill, MatchSampler sampler)
    {
        var positions = sampler.Sample(kill.TimeMs);

        // The victim's own sample anchors the snapshot; the event position is the fallback when the
        // victim is missing from every frame (e.g. a kill before the first sampled frame).
        float victimX = kill.X;
        float victimY = kill.Y;
        for (int i = 0; i < positions.Count; i++)
        {
            if (positions[i].PlayerId == kill.Target)
            {
                victimX = positions[i].X;
                victimY = positions[i].Y;
                break;
            }
        }

        var map = record.MapData;
        string? victimRoom = map != null ? MatchSpatial.RoomAt(map, victimX, victimY) : null;

        var sameRoom = new List<byte>();
        var nearby = new List<byte>();
        var farAway = new List<byte>();

        for (int i = 0; i < positions.Count; i++)
        {
            var position = positions[i];
            if (position.PlayerId == kill.Target)
                continue;

            if (position.Flags.HasFlag(MatchPositionFlags.Dead))
                continue;

            bool shared = victimRoom != null && map != null && MatchSpatial.RoomAt(map, position.X, position.Y) == victimRoom;
            if (shared)
            {
                sameRoom.Add(position.PlayerId);
                continue;
            }

            float dx = position.X - victimX;
            float dy = position.Y - victimY;
            if (dx * dx + dy * dy < NearDistanceSquared)
            {
                nearby.Add(position.PlayerId);
            }
            else
            {
                farAway.Add(position.PlayerId);
            }
        }

        sameRoom.Sort();
        nearby.Sort();
        farAway.Sort();

        return new AlibiReport(
            kill.TimeMs,
            kill.Target,
            kill.Actor,
            victimX,
            victimY,
            victimRoom,
            victimRoom != null ? MatchRoomNames.DisplayName(victimRoom) : null,
            sameRoom,
            nearby,
            farAway,
            sameRoom.Count + nearby.Count == 1);
    }
}
