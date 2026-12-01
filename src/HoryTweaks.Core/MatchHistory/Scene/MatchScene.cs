namespace HoryTweaks.Core.MatchHistory.Scene;

/// <summary>
/// What one key point of a replay scene does to the camera. The kind decides which of the
/// positional fields of a <see cref="ScenePoint"/> are live; every point always carries playback
/// speed regardless of kind.
/// </summary>
internal enum ScenePointKind
{
    /// <summary>The camera sits at a fixed world position; <see cref="ScenePoint.X"/>,
    /// <see cref="ScenePoint.Y"/> and <see cref="ScenePoint.Zoom"/> are live.</summary>
    CameraPosition = 0,

    /// <summary>The camera follows <see cref="ScenePoint.FollowPlayerId"/>; the consumer resolves
    /// the player's live position, while the baked <see cref="ScenePoint.X"/>/<see cref="ScenePoint.Y"/>
    /// remain as a static fallback hint. <see cref="ScenePoint.Zoom"/> is live.</summary>
    FollowPlayer = 1,

    /// <summary>Only playback speed changes; the camera directive in force carries on untouched.
    /// Exists so a speed change does not have to re-state (and thereby reset) the camera.</summary>
    SpeedOnly = 2
}

/// <summary>
/// How the camera travels into a key point. The easing lives on the point being arrived at —
/// never on the one being left — because "ease in" and "ease out" of the same segment would
/// otherwise be able to contradict each other.
/// </summary>
internal enum SceneEasing
{
    /// <summary>Constant-speed interpolation.</summary>
    Linear = 0,

    /// <summary>Smoothstep interpolation (slow at both ends), so arrivals settle instead of stopping dead.</summary>
    Smooth = 1
}

/// <summary>
/// One immutable key point of a replay scene: where the camera is (or whom it follows) and how
/// fast the replay runs from this point on. Points are value objects; the validating constructor
/// is the only way in, so every instance in memory satisfies the scene invariants. Validation
/// rejects non-finite or non-positive zoom/speed because a camera that zooms to zero or a replay
/// that runs backwards would silently corrupt every interpolation downstream rather than fail
/// where the mistake was made.
/// </summary>
/// <remarks>
/// <see cref="TimeMs"/> may be negative: a point anchored before the recording start simply means
/// the camera is already mid-approach when playback begins, which is exactly what presets want when
/// an event happens in the first seconds of a match.
/// </remarks>
internal sealed record ScenePoint
{
    internal ScenePoint(int timeMs, ScenePointKind kind, float x, float y, float zoom, byte followPlayerId, float speed, SceneEasing easing, bool auto)
    {
        if (!float.IsFinite(x))
            throw new ArgumentOutOfRangeException(nameof(x), x, "Camera x must be finite.");

        if (!float.IsFinite(y))
            throw new ArgumentOutOfRangeException(nameof(y), y, "Camera y must be finite.");

        if (!float.IsFinite(zoom) || zoom <= 0f)
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "Zoom must be positive and finite; zero or negative zoom has no meaning on screen.");

        if (!float.IsFinite(speed) || speed <= 0f)
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Speed must be positive and finite; a replay never runs backwards or stops through a scene point.");

        TimeMs = timeMs;
        Kind = kind;
        X = x;
        Y = y;
        Zoom = zoom;
        FollowPlayerId = followPlayerId;
        Speed = speed;
        Easing = easing;
        Auto = auto;
    }

    /// <summary>Time of the point relative to the start of recording, in milliseconds. May be negative.</summary>
    internal int TimeMs { get; }

    /// <summary>Which camera behaviour this point engages.</summary>
    internal ScenePointKind Kind { get; }

    /// <summary>World x of the camera. Live for <see cref="ScenePointKind.CameraPosition"/>; a baked
    /// fallback hint for <see cref="ScenePointKind.FollowPlayer"/>; inert for <see cref="ScenePointKind.SpeedOnly"/>.</summary>
    internal float X { get; }

    /// <summary>World y of the camera; same liveness rules as <see cref="X"/>.</summary>
    internal float Y { get; }

    /// <summary>Zoom scale: 1 is normal gameplay zoom, 2.5 is a close-up, below 1 wider than gameplay.
    /// Live for both camera-bearing kinds, inert for <see cref="ScenePointKind.SpeedOnly"/>.</summary>
    internal float Zoom { get; }

    /// <summary>Player to follow when <see cref="Kind"/> is <see cref="ScenePointKind.FollowPlayer"/>;
    /// inert otherwise, where <see cref="MatchIds.Unknown"/> is the conventional placeholder.</summary>
    internal byte FollowPlayerId { get; }

    /// <summary>Playback speed of the replay from this point on: 1 is real time, 0.5 is slow motion.
    /// Always live, whatever the kind — speed never interpolates, it steps.</summary>
    internal float Speed { get; }

    /// <summary>How the camera travels into this point from the previous camera-bearing point.</summary>
    internal SceneEasing Easing { get; }

    /// <summary>True for points authored by the automatic camera (<see cref="MatchSceneAuto"/>), false for
    /// hand-authored or preset points the user asked for. The studio can therefore strip every generated
    /// point in one pass without ever touching a deliberate one.</summary>
    internal bool Auto { get; }
}

/// <summary>
/// An immutable, time-ordered sequence of scene key points. A scene is not a video edit: it only
/// directs the camera and the playback speed of a replay, and it persists next to the replay file
/// as a <c>&lt;name&gt;.scene.json</c> sidecar. Ordering is validated rather than sorted on input
/// because an unordered list is an authoring bug, and silently fixing it would hide exactly the
/// mistake the author needs to see.
/// </summary>
/// <remarks>
/// Duplicate timestamps are allowed and resolve last-wins: at that instant the later point in the
/// list is the one in force. This makes appending a correction cheaper than rewriting a point in
/// the middle, at the cost of shadowing whatever it duplicates.
/// </remarks>
internal sealed record MatchScene
{
    internal MatchScene(IReadOnlyList<ScenePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var copy = new ScenePoint[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            var point = points[i] ?? throw new ArgumentException("A scene cannot contain null points.", nameof(points));
            if (i > 0 && point.TimeMs < copy[i - 1].TimeMs)
            {
                throw new ArgumentException(
                    $"Scene points must be ordered by time; point at index {i} (t={point.TimeMs}) precedes the one at index {i - 1} (t={copy[i - 1].TimeMs}).",
                    nameof(points));
            }

            copy[i] = point;
        }

        Points = copy;
    }

    /// <summary>The key points in non-decreasing time order. Stored as a defensive copy so no caller
    /// can mutate the scene after construction; the array itself is never exposed as writable.</summary>
    internal IReadOnlyList<ScenePoint> Points { get; }

    /// <summary>An empty scene: no points, no camera directive anywhere, studio camera stays free.</summary>
    internal static MatchScene Empty { get; } = new([]);
}
