using HoryTweaks.Core.MatchHistory;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Compact multi-lane replay timeline. The lanes are real geometry rather than a texture so each
/// event remains individually clickable even when a long match compresses hundreds of ticks into
/// the same few screen pixels.
/// </summary>
internal sealed class ReplayStudioTimeline
{
    internal const float Height = 0.34f;

    private const int LaneCount = 5;
    private const float LaneHeight = 0.038f;
    private const float LaneStep = 0.056f;
    private const float TickWidth = 0.026f;
    private const float TickHeight = 0.052f;
    private const float ProgressHeight = 0.028f;
    private const float ProgressY = 0.155f;
    private const float ClickXPadding = 0.026f;
    private const float ClickYPadding = 0.04f;

    private static readonly Color BackingColor = new(0.06f, 0.06f, 0.07f, 0.78f);
    private static readonly Color ProgressColor = new(0.92f, 0.92f, 0.92f, 0.88f);
    private static readonly Color PlayheadColor = new(1f, 1f, 1f, 0.95f);

    private static readonly Color[] LaneColors =
    [
        new Color(0.36f, 0.035f, 0.035f, 0.72f),
        new Color(0.39f, 0.31f, 0.035f, 0.72f),
        new Color(0.38f, 0.12f, 0.025f, 0.72f),
        new Color(0.22f, 0.23f, 0.25f, 0.72f),
        new Color(0.055f, 0.28f, 0.09f, 0.72f)
    ];

    private readonly struct Tick(int eventIndex, int timeMs, float x, float y)
    {
        internal readonly int EventIndex = eventIndex;
        internal readonly int TimeMs = timeMs;
        internal readonly float X = x;
        internal readonly float Y = y;
    }

    private Transform? root;
    private Transform? progressFill;
    private Transform? playhead;
    private Tick[] ticks = [];
    private float width = 1f;
    private int durationMs = 1;

    internal Transform? Root => root;

    /// <summary>
    /// Builds the timeline under <paramref name="parent"/>. Construction scans the event list twice:
    /// once to size the tick array and once to draw it. Playback itself only moves two transforms.
    /// </summary>
    internal void Build(
        Transform parent,
        Vector3 localPosition,
        float width,
        IReadOnlyList<MatchEvent> events,
        int durationMs,
        int layer,
        int sortingLayerId,
        int sortingOrder)
    {
        this.width = Mathf.Max(width, 0.001f);
        this.durationMs = Math.Max(durationMs, 1);

        var go = new GameObject("ReplayTimeline")
        {
            layer = layer
        };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = Vector3.one;
        root = go.transform;

        var backing = CreateRenderer(root, "Backing", ReplayStudioSprites.Square(), BackingColor, sortingLayerId, sortingOrder, layer);
        backing.transform.localScale = new Vector3(this.width + 0.08f, Height, 1f);

        for (int lane = 0; lane < LaneCount; lane++)
        {
            var laneRenderer = CreateRenderer(root, $"Lane{lane}", ReplayStudioSprites.Square(), LaneColors[lane], sortingLayerId, sortingOrder + 1, layer);
            laneRenderer.transform.localPosition = new Vector3(0f, LaneY(lane), -0.001f);
            laneRenderer.transform.localScale = new Vector3(this.width, LaneHeight, 1f);
        }

        int tickCount = 0;
        for (int i = 0; i < events.Count; i++)
        {
            if (LaneFor(events[i].Kind) >= 0)
                tickCount++;
        }

        ticks = new Tick[tickCount];
        int write = 0;
        for (int i = 0; i < events.Count; i++)
        {
            var matchEvent = events[i];
            int lane = LaneFor(matchEvent.Kind);
            if (lane < 0)
                continue;

            float x = XAt(matchEvent.TimeMs);
            float y = LaneY(lane);
            var tick = CreateRenderer(root, $"Tick{i}", ReplayStudioSprites.Square(), TickColor(matchEvent), sortingLayerId, sortingOrder + 3, layer);
            tick.transform.localPosition = new Vector3(x, y, -0.003f);
            tick.transform.localScale = new Vector3(TickWidth, TickHeight, 1f);
            ticks[write++] = new Tick(i, matchEvent.TimeMs, x, y);
        }

        var fill = CreateRenderer(root, "ProgressFill", ReplayStudioSprites.Square(), ProgressColor, sortingLayerId, sortingOrder + 4, layer);
        progressFill = fill.transform;
        progressFill.localPosition = new Vector3(-this.width * 0.5f, ProgressY, -0.004f);
        progressFill.localScale = new Vector3(0f, ProgressHeight, 1f);

        var head = CreateRenderer(root, "Playhead", ReplayStudioSprites.Square(), PlayheadColor, sortingLayerId, sortingOrder + 5, layer);
        playhead = head.transform;
        playhead.localPosition = new Vector3(-this.width * 0.5f, 0f, -0.005f);
        playhead.localScale = new Vector3(0.018f, Height * 0.9f, 1f);
    }

    /// <summary>
    /// Moves the progress bar and playhead. Kept allocation-free because playback calls it every frame.
    /// </summary>
    internal void SetProgress(float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        if (progressFill != null)
        {
            float fillWidth = width * fraction;
            progressFill.localPosition = new Vector3(-width * 0.5f + fillWidth * 0.5f, ProgressY, -0.004f);
            progressFill.localScale = new Vector3(fillWidth, ProgressHeight, 1f);
        }

        if (playhead != null)
        {
            playhead.localPosition = new Vector3(-width * 0.5f + width * fraction, 0f, -0.005f);
        }
    }

    internal bool Contains(Vector2 local)
    {
        return ReplayStudioInput.Inside(local, width + 0.12f, Height + 0.08f);
    }

    /// <summary>
    /// Converts a timeline-local x coordinate into match time. Scrubbing clamps at both ends so a
    /// fast drag cannot throw playback outside the recording.
    /// </summary>
    internal float TimeAt(Vector2 local)
    {
        float fraction = Mathf.Clamp01((local.x + width * 0.5f) / width);
        return fraction * durationMs;
    }

    /// <summary>
    /// Returns the exact event time of the nearest tick under a timeline-local click. The y test is
    /// deliberately loose: lanes are only a few hundredths of a unit high inside the options menu.
    /// </summary>
    internal bool TryHitTick(Vector2 local, out int eventTimeMs)
    {
        eventTimeMs = 0;
        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < ticks.Length; i++)
        {
            var tick = ticks[i];
            float dx = Mathf.Abs(local.x - tick.X);
            float dy = Mathf.Abs(local.y - tick.Y);
            if (dx > TickWidth * 0.5f + ClickXPadding || dy > TickHeight * 0.5f + ClickYPadding)
                continue;

            if (!found || dx < bestDistance)
            {
                found = true;
                bestDistance = dx;
                eventTimeMs = tick.TimeMs;
            }
        }

        return found;
    }

    private float XAt(int timeMs)
    {
        float fraction = Mathf.Clamp01(timeMs / (float)durationMs);
        return -width * 0.5f + width * fraction;
    }

    private static float LaneY(int lane)
    {
        return (LaneCount - 1) * 0.5f * LaneStep - lane * LaneStep - 0.018f;
    }

    private static int LaneFor(MatchEventKind kind)
    {
        return kind switch
        {
            MatchEventKind.Kill or MatchEventKind.KillBlocked or MatchEventKind.Protect => 0,
            MatchEventKind.BodyReport or MatchEventKind.EmergencyMeeting or MatchEventKind.Vote
                or MatchEventKind.MeetingResult or MatchEventKind.MeetingEnd or MatchEventKind.Ejected => 1,
            MatchEventKind.SabotageStart or MatchEventKind.SabotageEnd => 2,
            MatchEventKind.VentEnter or MatchEventKind.VentExit or MatchEventKind.DoorOpen or MatchEventKind.DoorClose
                or MatchEventKind.SystemUseStart or MatchEventKind.SystemUseEnd => 3,
            MatchEventKind.TaskComplete or MatchEventKind.TasksDone => 4,
            _ => -1
        };
    }

    private static Color TickColor(MatchEvent matchEvent)
    {
        return matchEvent.Kind switch
        {
            MatchEventKind.Kill => new Color(1f, 0.08f, 0.06f, 1f),
            MatchEventKind.KillBlocked => new Color(1f, 0.45f, 0.38f, 1f),
            MatchEventKind.Protect => new Color(0.25f, 0.9f, 0.65f, 1f),
            MatchEventKind.BodyReport or MatchEventKind.EmergencyMeeting => new Color(1f, 0.9f, 0.05f, 1f),
            MatchEventKind.Vote => new Color(1f, 0.98f, 0.45f, 1f),
            MatchEventKind.MeetingResult or MatchEventKind.Ejected => new Color(0.65f, 0.85f, 1f, 1f),
            MatchEventKind.MeetingEnd => new Color(0.9f, 0.85f, 0.45f, 1f),
            MatchEventKind.SabotageStart => new Color(1f, 0.42f, 0.02f, 1f),
            MatchEventKind.SabotageEnd => new Color(0.72f, 0.35f, 1f, 1f),
            MatchEventKind.TaskComplete or MatchEventKind.TasksDone => new Color(0.15f, 1f, 0.28f, 1f),
            MatchEventKind.DoorOpen or MatchEventKind.DoorClose => new Color(0.62f, 0.72f, 0.8f, 1f),
            _ => new Color(0.78f, 0.78f, 0.78f, 1f)
        };
    }

    private static SpriteRenderer CreateRenderer(Transform parent, string name, Sprite sprite, Color color, int sortingLayerId, int sortingOrder, int layer)
    {
        var go = new GameObject(name)
        {
            layer = layer
        };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.maskInteraction = SpriteMaskInteraction.None;
        renderer.sortingLayerID = sortingLayerId;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }
}
