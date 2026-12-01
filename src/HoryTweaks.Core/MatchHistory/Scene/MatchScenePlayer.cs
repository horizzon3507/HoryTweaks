namespace HoryTweaks.Core.MatchHistory.Scene;

/// <summary>
/// The camera and playback state a scene dictates at one instant of a replay.
/// </summary>
/// <param name="CameraX">Nominal camera world x. While <see cref="FollowPlayerId"/> is non-null this is only
/// the follow point's baked fallback hint — the consumer is expected to override it with the player's live
/// position; while null, it is authoritative and already interpolated for the instant sampled.</param>
/// <param name="CameraY">Nominal camera world y; same contract as <see cref="CameraX"/>.</param>
/// <param name="Zoom">Zoom scale in force, interpolated between camera-bearing points.</param>
/// <param name="FollowPlayerId">Player the camera must track, or null when the camera is free or fixed.
/// Following never goes through position interpolation: the followed player moves on their own timeline,
/// so the consumer resolves their position per frame and the motion comes out smooth for free.</param>
/// <param name="Speed">Playback speed in force: 1 is real time, 0.5 slow motion. Steps at points, never interpolates.</param>
/// <param name="HasCamera">False when no camera-bearing point is in force yet — the studio keeps its own
/// camera (typically trailing the local player) instead of being driven by the scene. Speed applies either way.</param>
internal readonly record struct SceneCameraState(float CameraX, float CameraY, float Zoom, byte? FollowPlayerId, float Speed, bool HasCamera);

/// <summary>
/// Evaluates a <see cref="MatchScene"/> against replay time. Stateless on purpose: seeks jump
/// backwards and forwards, so every call resolves its instant from scratch with two binary-search
/// style scans rather than a cursor that would have to detect rewinding.
/// </summary>
/// <remarks>
/// The evaluation rules, in force since the first sidecar version:
/// <list type="bullet">
/// <item>Before the first point of any kind there is no camera and speed stays at 1 — the studio is free.</item>
/// <item>Speed is the last point's, whatever its kind; it steps and never interpolates.</item>
/// <item>The camera mode is the last camera-bearing point's (CameraPosition or FollowPlayer).
/// SpeedOnly points never interrupt it — that is their entire reason to exist.</item>
/// <item>Zoom interpolates from the camera point in force toward the next camera-bearing point,
/// eased by the easing of the point being arrived at — arrival is what easing describes.</item>
/// <item>Fixed-camera position interpolates the same way, toward the next camera-bearing point's
/// baked coordinates even when that point is a follow point: generators bake the future follow
/// position into it, so the camera drifts toward the exact rendezvous where the follow will engage.</item>
/// <item>While following, position does not interpolate at all — the baked fallback hint simply
/// holds the follow point's own coordinates, and the live player position overrides it anyway.</item>
/// </list>
/// </remarks>
internal static class MatchScenePlayer
{
    /// <summary>
    /// Evaluates <paramref name="scene"/> at <paramref name="timeMs"/>. Never throws on empty or
    /// degenerate scenes: the empty scene evaluates to the free camera everywhere.
    /// </summary>
    internal static SceneCameraState Evaluate(MatchScene scene, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var points = scene.Points;
        if (points.Count == 0)
            return Free();

        int lastAny = LastPointAtOrBefore(points, timeMs);
        if (lastAny < 0)
            return Free();

        float speed = points[lastAny].Speed;

        // The camera channel is independent of the speed channel: scan backwards past any SpeedOnly
        // points for the directive actually in force, and forwards for the one being travelled towards.
        int prevIndex = -1;
        for (int i = lastAny; i >= 0; i--)
        {
            if (points[i].Kind != ScenePointKind.SpeedOnly)
            {
                prevIndex = i;
                break;
            }
        }

        if (prevIndex < 0)
            return new SceneCameraState(0f, 0f, 1f, null, speed, false);

        int nextIndex = -1;
        for (int i = prevIndex + 1; i < points.Count; i++)
        {
            if (points[i].Kind != ScenePointKind.SpeedOnly && points[i].TimeMs > timeMs)
            {
                nextIndex = i;
                break;
            }
        }

        var prev = points[prevIndex];
        float zoom = prev.Zoom;
        float x = prev.X;
        float y = prev.Y;

        if (nextIndex >= 0)
        {
            var next = points[nextIndex];
            int span = next.TimeMs - prev.TimeMs;
            if (span > 0)
            {
                float t = Math.Clamp((timeMs - prev.TimeMs) / (float)span, 0f, 1f);
                float eased = next.Easing == SceneEasing.Smooth ? Smoothstep(t) : t;

                zoom = prev.Zoom + (next.Zoom - prev.Zoom) * eased;

                // A follow segment holds the baked hint frozen: interpolating it would pretend to
                // know where the player goes, which is exactly the consumer's job to resolve live.
                if (prev.Kind == ScenePointKind.CameraPosition)
                {
                    x = prev.X + (next.X - prev.X) * eased;
                    y = prev.Y + (next.Y - prev.Y) * eased;
                }
            }
        }

        byte? follow = prev.Kind == ScenePointKind.FollowPlayer ? prev.FollowPlayerId : null;
        return new SceneCameraState(x, y, zoom, follow, speed, true);
    }

    /// <summary>
    /// Smoothstep easing: zero velocity at both ends, so a move settles into its arrival point
    /// instead of stopping dead. Chosen over a bare ease-out because most segments sit between two
    /// meaningful camera states rather than launching from rest.
    /// </summary>
    private static float Smoothstep(float t)
    {
        return t * t * (3f - 2f * t);
    }

    private static SceneCameraState Free()
    {
        return new SceneCameraState(0f, 0f, 1f, null, 1f, false);
    }

    /// <summary>
    /// Index of the last point with <c>TimeMs &lt;= timeMs</c>, or -1. Points are in non-decreasing
    /// time order; among duplicate timestamps the later list position wins, matching the scene's
    /// documented last-wins rule.
    /// </summary>
    private static int LastPointAtOrBefore(IReadOnlyList<ScenePoint> points, int timeMs)
    {
        int low = 0;
        int high = points.Count - 1;
        int result = -1;
        while (low <= high)
        {
            int mid = low + (high - low) / 2;
            if (points[mid].TimeMs <= timeMs)
            {
                result = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return result;
    }
}
