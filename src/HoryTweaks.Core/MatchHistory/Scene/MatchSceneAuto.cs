namespace HoryTweaks.Core.MatchHistory.Scene;

/// <summary>
/// The automatic camera director: builds a scene covering a whole match without any human input,
/// so a replay is watchable end to end before anyone authors a single point. Every point it emits
/// is flagged <see cref="ScenePoint.Auto"/>, because generated coverage is disposable scaffolding —
/// the moment a user authors their own points they must be able to strip all of this in one pass.
/// </summary>
/// <remarks>
/// Direction policy: the camera opens on a neutral map-wide shot, then every kill, body report,
/// emergency meeting and ejection pulls it onto the player the event is about, tight. When the
/// action goes quiet the camera releases back to a fixed wide shot where the action happened.
/// Speed never leaves real time — pacing a replay is a human call, and the death-short preset
/// already owns the slow-motion money shot. Zoom eases out of the close-up across the whole quiet
/// window, which reads as a deliberate slow pull-back rather than a cut.
/// </remarks>
internal static class MatchSceneAuto
{
    /// <summary>Quiet-time delay after a main event before the camera releases to the wide shot.
    /// Inside the spec's 8–10s band; nine seconds gives the aftermath of a kill time to play out.
    /// The release only fires when no other main event lands inside the window, which makes the
    /// spec's six-second burst rule a consequence rather than a separate check: any two events
    /// closer than six seconds are necessarily closer than nine, so a burst of action never gets
    /// a wide shot inside it and the camera stays on the action until the burst finally ends.</summary>
    internal const int ReturnDelayMs = 9_000;

    /// <summary>Zoom of the close-up on a kill: the tightest shot the auto director takes.</summary>
    internal const float KillZoom = 2.5f;

    /// <summary>Zoom of the follow on a body report or emergency call: close, but the room matters.</summary>
    internal const float MeetingZoom = 2f;

    /// <summary>Zoom of the follow on an ejection: widest of the close-ups, the ejected drifts away fast.</summary>
    internal const float EjectionZoom = 1.5f;

    /// <summary>Zoom of the neutral wide shots the camera opens on and releases to — normal gameplay zoom.</summary>
    internal const float WideZoom = 1f;

    /// <summary>
    /// Builds the automatic scene for a recorded match. Never returns <c>null</c>: even a match
    /// without a single main event gets its opening wide shot, so the studio always has a scene
    /// to evaluate when the user has authored nothing.
    /// </summary>
    internal static MatchScene Build(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var mainEvents = new List<MatchEvent>();
        foreach (var matchEvent in record.Events)
        {
            if (IsMainEvent(matchEvent.Kind))
                mainEvents.Add(matchEvent);
        }

        CentroidOf(record, out float centroidX, out float centroidY);

        var points = new List<ScenePoint>
        {
            new ScenePoint(0, ScenePointKind.CameraPosition, centroidX, centroidY, WideZoom, MatchIds.Unknown, 1f, SceneEasing.Linear, true)
        };

        for (int i = 0; i < mainEvents.Count; i++)
        {
            var mainEvent = mainEvents[i];
            int time = mainEvent.TimeMs;
            byte subject = SubjectOf(mainEvent);
            float zoom = ZoomOf(mainEvent.Kind);

            // A follow only engages when the subject is both named and actually present in the
            // frames; otherwise the point degrades to a fixed camera at the best anchor available.
            // Report and emergency events carry no world position, so a missing subject leaves
            // only the neutral centre to look at.
            float anchorX = centroidX;
            float anchorY = centroidY;
            bool follows = false;
            if (subject != MatchIds.Unknown && TryPosition(record, subject, time, out float sx, out float sy))
            {
                follows = true;
                anchorX = sx;
                anchorY = sy;
            }
            else if (mainEvent.X != 0f || mainEvent.Y != 0f)
            {
                anchorX = mainEvent.X;
                anchorY = mainEvent.Y;
            }

            points.Add(new ScenePoint(
                time,
                follows ? ScenePointKind.FollowPlayer : ScenePointKind.CameraPosition,
                anchorX,
                anchorY,
                zoom,
                follows ? subject : MatchIds.Unknown,
                1f,
                SceneEasing.Smooth,
                true));

            int returnTime = time + ReturnDelayMs;
            bool quiet = true;
            for (int j = i + 1; j < mainEvents.Count; j++)
            {
                if (mainEvents[j].TimeMs > time)
                {
                    // The next action lands inside the quiet window — or exactly when the release
                    // would — so the camera never leaves it. Burst events chain this suppression
                    // until the burst finally ends.
                    quiet = returnTime < mainEvents[j].TimeMs;
                    break;
                }
            }

            if (!quiet || returnTime > record.DurationMs)
                continue;

            // The release lands where the followed player is at release time, so the cut out of
            // the follow is near-seamless and the wide shot then holds while they walk off-frame.
            float returnX;
            float returnY;
            if (subject != MatchIds.Unknown && TryPosition(record, subject, returnTime, out float ex, out float ey))
            {
                returnX = ex;
                returnY = ey;
            }
            else
            {
                returnX = anchorX;
                returnY = anchorY;
            }

            points.Add(new ScenePoint(
                returnTime,
                ScenePointKind.CameraPosition,
                returnX,
                returnY,
                WideZoom,
                MatchIds.Unknown,
                1f,
                SceneEasing.Smooth,
                true));
        }

        // Simultaneous main events emit out of order (each event's release precedes the next
        // event's own point), so the list is re-ordered here. OrderBy is a stable sort, which keeps
        // simultaneous points in emission order — and therefore the later event shadowing the
        // earlier one, matching the scene's last-wins rule.
        return new MatchScene([.. points.OrderBy(static point => point.TimeMs)]);
    }

    private static bool IsMainEvent(MatchEventKind kind)
    {
        return kind is MatchEventKind.Kill or MatchEventKind.BodyReport or MatchEventKind.EmergencyMeeting or MatchEventKind.Ejected;
    }

    /// <summary>
    /// The player an event is about. A kill belongs to the killer when the record names them and
    /// to the victim otherwise — the body does not walk away, but it is still where the story is.
    /// Reports and emergency calls belong to their initiator, ejections to the ejected.
    /// </summary>
    private static byte SubjectOf(MatchEvent matchEvent)
    {
        return matchEvent.Kind switch
        {
            MatchEventKind.Kill => matchEvent.Actor != MatchIds.Unknown ? matchEvent.Actor : matchEvent.Target,
            MatchEventKind.BodyReport => matchEvent.Actor != MatchIds.Unknown ? matchEvent.Actor : matchEvent.Target,
            MatchEventKind.EmergencyMeeting => matchEvent.Actor,
            MatchEventKind.Ejected => matchEvent.Target,
            _ => MatchIds.Unknown
        };
    }

    private static float ZoomOf(MatchEventKind kind)
    {
        return kind switch
        {
            MatchEventKind.Kill => KillZoom,
            MatchEventKind.Ejected => EjectionZoom,
            _ => MeetingZoom
        };
    }

    /// <summary>
    /// Approximate map centre as the centroid of every recorded position. Good enough for a neutral
    /// opening shot: wrong by a room or two at worst, and the first event redirects the camera anyway.
    /// </summary>
    private static void CentroidOf(MatchRecord record, out float x, out float y)
    {
        double sumX = 0;
        double sumY = 0;
        long count = 0;
        foreach (var frame in record.Frames)
        {
            foreach (var position in frame.Positions)
            {
                sumX += position.X;
                sumY += position.Y;
                count++;
            }
        }

        if (count == 0)
        {
            x = 0f;
            y = 0f;
            return;
        }

        x = (float)(sumX / count);
        y = (float)(sumY / count);
    }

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
