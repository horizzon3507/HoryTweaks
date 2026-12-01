using HoryTweaks.Core.MatchHistory.Analysis;

namespace HoryTweaks.Core.MatchHistory.Scene;

/// <summary>
/// Hand-tuned scene templates for the three moments a viewer most often wants out of a replay:
/// the most witness-rich kill as a slow-motion short, the reaction around the first body report,
/// and the closing stretch of the match. Each builder returns <c>null</c> when the recording lacks
/// the material the template is about — a scene that cannot show its subject is worse than none.
/// All preset points are manual (<see cref="ScenePoint.Auto"/> false): they exist because someone
/// asked for them, and stripping generated points must never take them away.
/// </summary>
internal static class MatchScenePresets
{
    /// <summary>How long before its event a preset scene starts rolling, so the camera is settled when it fires.</summary>
    internal const int LeadInMs = 5_000;

    /// <summary>How long after its event a preset scene releases the camera back to a neutral wide shot.</summary>
    internal const int LeadOutMs = 5_000;

    /// <summary>Replay-time length of the slow-motion impact window in the death short.</summary>
    internal const int SlowMotionWindowMs = 3_000;

    /// <summary>Playback speed during the impact window: half speed, so the kill itself reads frame by frame.</summary>
    internal const float ImpactSpeed = 0.5f;

    /// <summary>Matches shorter than a minute have no meaningful final stretch: the whole match is one,
    /// and the automatic camera already covers them end to end.</summary>
    internal const int FinalStretchMinDurationMs = 60_000;

    /// <summary>Longest a final stretch ever runs, however long the match — tension dilutes beyond a minute.</summary>
    internal const int FinalStretchMaxSpanMs = 60_000;

    /// <summary>
    /// Builds the death-short scene: a slow-motion close-up of the most interesting kill, where
    /// "interesting" is the kill with the most living witnesses — same room or nearby per
    /// <see cref="AlibiAnalysis"/>, ties going to the earliest — because a kill with an audience is
    /// the one the review table argues about. Returns <c>null</c> when the match has no kills.
    /// </summary>
    /// <remarks>
    /// Shot design: the camera opens on the kill location at zoom 1.5 five seconds early, so the
    /// viewer knows the room before anything happens. At the death instant it tightens to 2.5 and
    /// the replay drops to half speed for three seconds of replay time; the camera follows the
    /// killer when the event names one — the story of a kill is the killer walking away — and
    /// otherwise holds the fixed location. Speed returns to real time while the zoom holds, then
    /// the shot pulls back over the last two seconds and releases to zoom 1 fixed on the death
    /// location, where the body still lies: the natural last frame of the clip.
    /// </remarks>
    internal static MatchScene? BuildDeathShort(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var reports = AlibiAnalysis.Build(record);
        if (reports.Count == 0)
            return null;

        int best = 0;
        int bestWitnesses = -1;
        for (int i = 0; i < reports.Count; i++)
        {
            int witnesses = reports[i].SameRoom.Count + reports[i].Nearby.Count;
            if (witnesses > bestWitnesses)
            {
                bestWitnesses = witnesses;
                best = i;
            }
        }

        var report = reports[best];
        int killIndex = 0;
        MatchEvent? kill = null;
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind != MatchEventKind.Kill)
                continue;

            if (killIndex == best)
            {
                kill = matchEvent;
                break;
            }

            killIndex++;
        }

        if (kill == null)
            return null;

        int time = kill.TimeMs;
        float victimX = report.VictimX;
        float victimY = report.VictimY;

        bool followKiller = kill.Actor != MatchIds.Unknown;
        var impactKind = followKiller ? ScenePointKind.FollowPlayer : ScenePointKind.CameraPosition;
        byte followId = followKiller ? kill.Actor : MatchIds.Unknown;

        // The baked coordinates of a follow point matter wherever position interpolation runs into
        // it, so they track the followed player rather than the victim when a killer is followed.
        var impact = followKiller && TryPosition(record, kill.Actor, time, out float ax, out float ay)
            ? (ax, ay)
            : (victimX, victimY);
        var held = followKiller && TryPosition(record, kill.Actor, time + SlowMotionWindowMs, out float hx, out float hy)
            ? (hx, hy)
            : impact;

        return new MatchScene(
        [
            new ScenePoint(time - LeadInMs, ScenePointKind.CameraPosition, victimX, victimY, 1.5f, MatchIds.Unknown, 1f, SceneEasing.Linear, false),
            new ScenePoint(time, impactKind, impact.Item1, impact.Item2, 2.5f, followId, ImpactSpeed, SceneEasing.Smooth, false),
            new ScenePoint(time + SlowMotionWindowMs, impactKind, held.Item1, held.Item2, 2.5f, followId, 1f, SceneEasing.Linear, false),
            new ScenePoint(time + LeadOutMs, ScenePointKind.CameraPosition, victimX, victimY, 1f, MatchIds.Unknown, 1f, SceneEasing.Smooth, false)
        ]);
    }

    /// <summary>
    /// Builds the report-reaction scene: a slow push-in on the player who reports the first body,
    /// from five seconds before to five seconds after. The reaction to a report — who was already
    /// looking at the body, who walks in late — is what the meeting argues about, and it plays
    /// entirely in the reporting player's orbit. Returns <c>null</c> when nobody reports a body.
    /// </summary>
    /// <remarks>
    /// Report events carry no world position, so the anchor is the reporter's sampled position at
    /// the report instant, falling back to the reported body's position and then to the event's own
    /// coordinates. Zoom pushes from 1.5 to 2 across the lead-in — the tightening frame mirrors the
    /// rising suspicion — and releases to a fixed zoom-1 shot where the reporter ended up.
    /// </remarks>
    internal static MatchScene? BuildReportReaction(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        MatchEvent? report = null;
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind == MatchEventKind.BodyReport)
            {
                report = matchEvent;
                break;
            }
        }

        if (report == null)
            return null;

        int time = report.TimeMs;
        bool followReporter = report.Actor != MatchIds.Unknown;
        byte followId = followReporter ? report.Actor : MatchIds.Unknown;

        float anchorX = report.X;
        float anchorY = report.Y;
        if (followReporter && TryPosition(record, report.Actor, time, out float rx, out float ry))
        {
            anchorX = rx;
            anchorY = ry;
        }
        else if (report.Target != MatchIds.Unknown && TryPosition(record, report.Target, time, out float tx, out float ty))
        {
            anchorX = tx;
            anchorY = ty;
        }

        var openKind = followReporter ? ScenePointKind.FollowPlayer : ScenePointKind.CameraPosition;
        var open = followReporter && TryPosition(record, report.Actor, time - LeadInMs, out float ox, out float oy)
            ? (ox, oy)
            : (anchorX, anchorY);
        var close = followReporter && TryPosition(record, report.Actor, time + LeadOutMs, out float cx, out float cy)
            ? (cx, cy)
            : (anchorX, anchorY);

        return new MatchScene(
        [
            new ScenePoint(time - LeadInMs, openKind, open.Item1, open.Item2, 1.5f, followId, 1f, SceneEasing.Linear, false),
            new ScenePoint(time, openKind, anchorX, anchorY, 2f, followId, 1f, SceneEasing.Smooth, false),
            new ScenePoint(time + LeadOutMs, ScenePointKind.CameraPosition, close.Item1, close.Item2, 1f, MatchIds.Unknown, 1f, SceneEasing.Smooth, false)
        ]);
    }

    /// <summary>
    /// Builds the final-stretch scene: one sustained follow of the impostor the endgame belongs to,
    /// covering the last 60 seconds or last fifth of the match, whichever is shorter — a fixed
    /// ceiling because tension dilutes, a proportional floor because a short match earns its
    /// stretch proportionally. Returns <c>null</c> for matches under
    /// <see cref="FinalStretchMinDurationMs"/> or with nobody worth following.
    /// </summary>
    /// <remarks>
    /// The subject is the living impostor with the most recorded kills (ties in roster order):
    /// the endgame is theirs. When no impostor survives, the last kill's actor is the next-best
    /// subject — even ejected or dead they still drift the map as a ghost, and the stretch is the
    /// story of what their killing set in motion. A match where no impostor lived and nobody ever
    /// killed has no final-stretch subject at all, so it builds nothing.
    /// </remarks>
    internal static MatchScene? BuildFinalStretch(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (record.DurationMs < FinalStretchMinDurationMs)
            return null;

        byte subject = MatchIds.Unknown;
        int bestKills = -1;
        foreach (var player in record.Players)
        {
            if (!player.IsImpostor || player.FinalState != MatchPlayerState.Alive)
                continue;

            if (player.Kills > bestKills)
            {
                bestKills = player.Kills;
                subject = player.Id;
            }
        }

        if (subject == MatchIds.Unknown)
        {
            for (int i = record.Events.Count - 1; i >= 0; i--)
            {
                var matchEvent = record.Events[i];
                if (matchEvent.Kind == MatchEventKind.Kill && matchEvent.Actor != MatchIds.Unknown)
                {
                    subject = matchEvent.Actor;
                    break;
                }
            }
        }

        if (subject == MatchIds.Unknown)
            return null;

        int span = Math.Min(FinalStretchMaxSpanMs, record.DurationMs / 5);
        int start = record.DurationMs - span;

        float x = 0f;
        float y = 0f;
        if (TryPosition(record, subject, start, out float sx, out float sy))
        {
            x = sx;
            y = sy;
        }

        return new MatchScene(
        [
            new ScenePoint(start, ScenePointKind.FollowPlayer, x, y, 1.5f, subject, 1f, SceneEasing.Linear, false)
        ]);
    }

    /// <summary>
    /// Resolves one player's interpolated world position at an instant. False when the player is
    /// absent from every frame at or before it — disconnected, not yet spawned, or the recording
    /// carries no frames at all.
    /// </summary>
    private static bool TryPosition(MatchRecord record, byte playerId, int timeMs, out float x, out float y)
    {
        var positions = MatchPlayback.Sample(record.Frames, timeMs);
        for (int i = 0; i < positions.Count; i++)
        {
            if (positions[i].PlayerId == playerId)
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
}
