namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Aggregates one positional signal of a recorded match into a <see cref="HeatmapGrid"/> for the
/// studio's heat overlay. The grid bounds come from the raw frame positions of the whole match —
/// never from the plotted points themselves — so every kind lines up with the same map footprint
/// and two kinds rendered side by side are comparable. When the record carries no frames at all,
/// event-carried positions define their own bounds as a fallback, and a record with neither yields
/// a zeroed grid rather than an exception.
/// </summary>
internal static class HeatmapAnalysis
{
    /// <summary>
    /// Displacement in world units below which a player counts as standing still between two
    /// consecutive frames. At the 200 ms sampling rate even the slowest in-game walk covers more
    /// than this, so anything under it is a genuinely stationary player (or one fighting a door).
    /// </summary>
    internal const float IdleDisplacement = 0.15f;

    private const float IdleDisplacementSquared = IdleDisplacement * IdleDisplacement;

    /// <summary>
    /// Builds the density grid for <paramref name="kind"/>. <paramref name="gridCols"/> and
    /// <paramref name="gridRows"/> must be at least 1; the caller picks the resolution because only
    /// the renderer knows how many pixels the overlay has.
    /// </summary>
    internal static HeatmapGrid Build(MatchRecord record, HeatmapKind kind, int gridCols, int gridRows)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (gridCols < 1)
            throw new ArgumentOutOfRangeException(nameof(gridCols), gridCols, "Grid needs at least one column.");
        if (gridRows < 1)
            throw new ArgumentOutOfRangeException(nameof(gridRows), gridRows, "Grid needs at least one row.");

        var builder = new GridBuilder(gridCols, gridRows);

        // Pass 1: the match footprint. Every raw frame position counts, dead or alive, vented or not —
        // the bounds only describe how far the match spread across the map, not what anyone did.
        ScanFrameBounds(record, builder);

        switch (kind)
        {
            case HeatmapKind.Deaths:
                BinEventPositions(record, builder, MatchEventKind.Kill);
                break;

            case HeatmapKind.TaskWork:
                BinEventPositions(record, builder, MatchEventKind.TaskComplete);
                break;

            case HeatmapKind.MeetingCalls:
                BinMeetingCalls(record, builder);
                break;

            case HeatmapKind.Idle:
                BinIdleFrames(record, builder);
                break;
        }

        return builder.Finish();
    }

    private static void ScanFrameBounds(MatchRecord record, GridBuilder builder)
    {
        var frames = record.Frames;
        for (int i = 0; i < frames.Count; i++)
        {
            var positions = frames[i].Positions;
            for (int j = 0; j < positions.Count; j++)
            {
                var position = positions[j];
                if (float.IsFinite(position.X) && float.IsFinite(position.Y))
                    builder.ExtendBounds(position.X, position.Y);
            }
        }
    }

    /// <summary>
    /// Bins the positions carried by events of one kind. Kill and TaskComplete positions are written
    /// by the recorder itself, so no frame lookup is involved. When the record has no frame footprint
    /// the event positions first extend the bounds and are only then binned, so nothing is clamped
    /// into a degenerate corner.
    /// </summary>
    private static void BinEventPositions(MatchRecord record, GridBuilder builder, MatchEventKind kind)
    {
        if (!builder.HasBounds)
        {
            foreach (var matchEvent in record.Events)
            {
                if (matchEvent.Kind != kind)
                    continue;

                if (float.IsFinite(matchEvent.X) && float.IsFinite(matchEvent.Y))
                    builder.ExtendBounds(matchEvent.X, matchEvent.Y);
            }
        }

        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind != kind)
                continue;

            if (float.IsFinite(matchEvent.X) && float.IsFinite(matchEvent.Y))
                builder.Add(matchEvent.X, matchEvent.Y);
        }
    }

    /// <summary>
    /// Bins where meetings were called from. The recorder never wrote positions onto report or
    /// emergency events (they are position-less at the source), so the honest position is the
    /// caller's sampled spot at that instant — which is also where the body lay, since a reporter
    /// stands next to it. A non-zero event position wins when present, because a recorder that
    /// bothered to write one meant it; exact (0, 0) is the default of a position-less event, not a
    /// plausible meeting spot.
    /// </summary>
    private static void BinMeetingCalls(MatchRecord record, GridBuilder builder)
    {
        var sampler = new MatchSampler(record);

        // Meetings are few even in a long match, so resolving every position up front costs
        // little and keeps the fallback-bounds pass honest: no point is ever binned into
        // bounds that a later point would still have stretched.
        var resolved = new List<(float X, float Y)>();
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind is not (MatchEventKind.BodyReport or MatchEventKind.EmergencyMeeting))
                continue;

            float x;
            float y;
            if (matchEvent.X != 0f || matchEvent.Y != 0f)
            {
                x = matchEvent.X;
                y = matchEvent.Y;
            }
            else if (!TrySampleActor(sampler, matchEvent.TimeMs, matchEvent.Actor, out x, out y))
            {
                continue;
            }

            if (float.IsFinite(x) && float.IsFinite(y))
                resolved.Add((x, y));
        }

        if (!builder.HasBounds)
        {
            foreach (var (x, y) in resolved)
                builder.ExtendBounds(x, y);
        }

        foreach (var (x, y) in resolved)
            builder.Add(x, y);
    }

    private static bool TrySampleActor(MatchSampler sampler, int timeMs, byte actorId, out float x, out float y)
    {
        var positions = sampler.Sample(timeMs);
        for (int i = 0; i < positions.Count; i++)
        {
            if (positions[i].PlayerId == actorId)
            {
                x = positions[i].X;
                y = positions[i].Y;
                return true;
            }
        }

        x = 0f;
        y = 0f;
        return false;
    }

    /// <summary>
    /// Bins sustained idle intervals of living, non-vented players. Raw frames are compared as
    /// recorded — never the interpolated playback positions — because interpolation would invent
    /// smooth motion inside every genuinely idle interval and erase the signal. One equal pair is
    /// not enough after observed movement: the player must already have been still in the preceding
    /// pair, except at the start of their track where there is no earlier movement to distrust.
    /// That one-interval debounce keeps a player who has merely come to a stop from lighting up the
    /// map before standing still has actually endured. Dead players are excluded because a corpse
    /// never moves and would dominate the map; vented players are excluded because hiding in the
    /// vent network is not standing still in a room. A track that vanishes from the frames (a
    /// disconnect, or a corrupt gap) is excluded entirely rather than cherry-picking its early
    /// pairs. Frame pairs inside meetings are skipped entirely: everyone stands at the meeting
    /// table by force there, and a few long meetings would otherwise turn the cafeteria into the
    /// single hottest spot of every match.
    /// </summary>
    private static void BinIdleFrames(MatchRecord record, GridBuilder builder)
    {
        var frames = record.Frames;
        if (frames.Count < 2)
            return;

        var vanished = FindVanishedPlayers(frames);
        var tracks = new Dictionary<byte, IdleTrack>();
        var meetings = MeetingIntervals(record);
        int meetingIndex = 0;

        for (int i = 0; i + 1 < frames.Count; i++)
        {
            var a = frames[i];
            var b = frames[i + 1];

            while (meetingIndex < meetings.Count && meetings[meetingIndex].EndMs < a.TimeMs)
                meetingIndex++;

            if (meetingIndex < meetings.Count && meetings[meetingIndex].Overlaps(a.TimeMs, b.TimeMs))
                continue;

            var positionsA = a.Positions;
            var positionsB = b.Positions;
            for (int j = 0; j < positionsB.Count; j++)
            {
                var current = positionsB[j];
                if (vanished.Contains(current.PlayerId))
                    continue;

                if (!tracks.TryGetValue(current.PlayerId, out var track))
                {
                    track = new IdleTrack();
                    tracks[current.PlayerId] = track;
                }

                if (!TryFindPosition(positionsA, current.PlayerId, out var previous))
                    continue;

                float dx = current.X - previous.X;
                float dy = current.Y - previous.Y;
                bool still = current.Flags == MatchPositionFlags.None
                    && previous.Flags == MatchPositionFlags.None
                    && float.IsFinite(current.X)
                    && float.IsFinite(current.Y)
                    && dx * dx + dy * dy < IdleDisplacementSquared;

                // The first observed pair has no earlier motion to disqualify it. After that,
                // stillness must already have been true when the interval started.
                if (still && (!track.HasEvaluatedPair || track.PreviousPairWasStill))
                    builder.Add(current.X, current.Y);

                track.HasEvaluatedPair = true;
                track.PreviousPairWasStill = still;
            }
        }
    }

    /// <summary>
    /// Finds players who disappear after first appearing in the frame stream. Absence before the
    /// first appearance is not vanishing — a player may join after recording started — but once a
    /// track has started, any missing frame marks it as incomplete wherever it later reappears or not.
    /// </summary>
    private static HashSet<byte> FindVanishedPlayers(IReadOnlyList<MatchFrame> frames)
    {
        var seen = new bool[256];
        var present = new bool[256];
        var vanished = new HashSet<byte>();

        foreach (var frame in frames)
        {
            Array.Clear(present, 0, present.Length);
            var positions = frame.Positions;
            for (int i = 0; i < positions.Count; i++)
                present[positions[i].PlayerId] = true;

            for (int id = 0; id < present.Length; id++)
            {
                if (seen[id] && !present[id])
                    vanished.Add((byte)id);
                if (present[id])
                    seen[id] = true;
            }
        }

        return vanished;
    }

    /// <summary>
    /// Per-player idle continuity carried across frame pairs. Allocated once per player; the scan
    /// itself stays linear in the number of recorded positions.
    /// </summary>
    private sealed class IdleTrack
    {
        internal bool HasEvaluatedPair { get; set; }

        internal bool PreviousPairWasStill { get; set; }
    }

    private static bool TryFindPosition(IReadOnlyList<MatchPosition> positions, byte playerId, out MatchPosition found)
    {
        for (int i = 0; i < positions.Count; i++)
        {
            if (positions[i].PlayerId == playerId)
            {
                found = positions[i];
                return true;
            }
        }

        found = default;
        return false;
    }

    /// <summary>
    /// Time spans during which players stood at the meeting table. Built from the event stream with
    /// corrupt-recording tolerance: a new meeting closes one left open, and a truncated record
    /// closes its last meeting at the end of time so no idle frame after it can leak back in.
    /// </summary>
    private static List<MeetingSpan> MeetingIntervals(MatchRecord record)
    {
        var intervals = new List<MeetingSpan>();
        int openStart = -1;

        foreach (var matchEvent in record.Events)
        {
            switch (matchEvent.Kind)
            {
                case MatchEventKind.BodyReport:
                case MatchEventKind.EmergencyMeeting:
                    if (openStart >= 0)
                        intervals.Add(new MeetingSpan(openStart, matchEvent.TimeMs));

                    openStart = matchEvent.TimeMs;
                    break;

                case MatchEventKind.MeetingEnd:
                    if (openStart >= 0)
                    {
                        intervals.Add(new MeetingSpan(openStart, matchEvent.TimeMs));
                        openStart = -1;
                    }

                    break;
            }
        }

        if (openStart >= 0)
            intervals.Add(new MeetingSpan(openStart, int.MaxValue));

        return intervals;
    }

    private readonly struct MeetingSpan(int startMs, int endMs)
    {
        internal int StartMs { get; } = startMs;

        internal int EndMs { get; } = endMs;

        internal bool Overlaps(int fromMs, int toMs) => fromMs <= EndMs && toMs >= StartMs;
    }

    /// <summary>
    /// Mutable assembly state of one grid: accumulates bounds first, then bins points into cells.
    /// Bounds freezing is implicit — the first <see cref="Add"/> locks them, because every caller
    /// scans all bound-extending inputs before binning.
    /// </summary>
    private sealed class GridBuilder
    {
        private readonly int _cols;
        private readonly int _rows;
        private readonly int[] _cells;
        private float _minX = float.MaxValue;
        private float _minY = float.MaxValue;
        private float _maxX = float.MinValue;
        private float _maxY = float.MinValue;
        private int _max;

        internal GridBuilder(int cols, int rows)
        {
            _cols = cols;
            _rows = rows;
            _cells = new int[cols * rows];
        }

        internal bool HasBounds => _minX <= _maxX;

        internal void ExtendBounds(float x, float y)
        {
            if (x < _minX) _minX = x;
            if (x > _maxX) _maxX = x;
            if (y < _minY) _minY = y;
            if (y > _maxY) _maxY = y;
        }

        internal void Add(float x, float y)
        {
            int col = AxisIndex(x, _minX, _maxX, _cols);
            int row = AxisIndex(y, _minY, _maxY, _rows);
            int index = row * _cols + col;
            int count = _cells[index] + 1;
            _cells[index] = count;
            if (count > _max)
                _max = count;
        }

        internal HeatmapGrid Finish()
        {
            if (!HasBounds)
            {
                // No positional data anywhere in the record: a zeroed grid with zeroed bounds,
                // still shaped as requested so the renderer has nothing special to handle.
                _minX = 0f;
                _minY = 0f;
                _maxX = 0f;
                _maxY = 0f;
            }

            return new HeatmapGrid(_cols, _rows, _minX, _minY, _maxX, _maxY, _cells, _max);
        }

        private static int AxisIndex(float value, float min, float max, int slots)
        {
            float span = max - min;
            if (span <= 0f)
                return 0;

            int index = (int)((value - min) / span * slots);
            return Math.Clamp(index, 0, slots - 1);
        }
    }
}
