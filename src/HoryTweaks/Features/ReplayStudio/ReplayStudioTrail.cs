using HoryTweaks.Core.MatchHistory;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Pooled dotted trail for the followed player. The dots are reused every frame because replay
/// playback is a hot path; the only allocations happen once, when the pool is first created.
/// </summary>
internal sealed class ReplayStudioTrail
{
    private const int Capacity = 16;
    private const int WindowMs = 5_000;
    private const int StepMs = WindowMs / (Capacity - 1);
    private const float BaseAlpha = 0.68f;

    private readonly SpriteRenderer?[] dots = new SpriteRenderer?[Capacity];
    private Transform? parent;
    private int layer;
    private int sortingLayerId;
    private int sortingOrder;

    /// <summary>
    /// Drops destroyed references when a match closes. The parent owns the actual GameObjects.
    /// </summary>
    internal void Reset()
    {
        parent = null;
        for (int i = 0; i < Capacity; i++)
        {
            dots[i] = null;
        }
    }

    /// <summary>
    /// Updates the trail from recorded frames. <paramref name="unit"/> is the same marker-space unit
    /// used for player markers, so the dots keep the replay's established screen-size relationship
    /// instead of growing uncontrollably with the map's own scale.
    /// </summary>
    internal void Update(
        MatchRecord record,
        byte playerId,
        int now,
        bool enabled,
        Transform? markerParent,
        int markerLayer,
        int markerSortingLayerId,
        int markerSortingOrder,
        float unit,
        Color color,
        bool visionEnabled,
        Vector2 visionCenter,
        float visionRadius)
    {
        if (!enabled || markerParent == null)
        {
            Hide();
            return;
        }

        EnsurePool(markerParent, markerLayer, markerSortingLayerId, markerSortingOrder);
        float mapScale = Mathf.Abs(record.MapScale) > 0.0001f ? record.MapScale : 1f;
        float visionRadiusSquared = visionRadius * visionRadius;
        int frameIndex = MatchPlayback.FrameIndexAtOrBefore(record.Frames, now);

        for (int slot = 0; slot < Capacity; slot++)
        {
            var dot = dots[slot];
            if (dot == null)
                continue;

            int targetTime = now - slot * StepMs;
            while (frameIndex >= 0 && record.Frames[frameIndex].TimeMs > targetTime)
            {
                frameIndex--;
            }

            MatchPosition position = default;
            bool active = frameIndex >= 0 && TryFind(record.Frames[frameIndex].Positions, playerId, out position);
            float x = 0f;
            float y = 0f;
            if (active)
            {
                x = position.X / mapScale * (record.MapFlipX ? -1f : 1f);
                y = position.Y / mapScale;
                if (visionEnabled)
                {
                    float dx = x - visionCenter.x;
                    float dy = y - visionCenter.y;
                    active = dx * dx + dy * dy <= visionRadiusSquared;
                }
            }

            if (dot.gameObject.activeSelf != active)
            {
                dot.gameObject.SetActive(active);
            }

            if (!active)
                continue;

            float fade = 1f - slot / (float)(Capacity - 1);
            dot.transform.localPosition = new Vector3(x, y, -0.16f);
            float scale = unit * (0.42f + fade * 0.18f);
            dot.transform.localScale = new Vector3(scale, scale, 1f);
            dot.color = new Color(color.r, color.g, color.b, BaseAlpha * fade);
        }
    }

    internal void Hide()
    {
        for (int i = 0; i < Capacity; i++)
        {
            var dot = dots[i];
            if (dot != null && dot.gameObject.activeSelf)
            {
                dot.gameObject.SetActive(false);
            }
        }
    }

    private void EnsurePool(Transform markerParent, int markerLayer, int markerSortingLayerId, int markerSortingOrder)
    {
        if (parent == markerParent && dots[0] != null)
            return;

        parent = markerParent;
        layer = markerLayer;
        sortingLayerId = markerSortingLayerId;
        sortingOrder = markerSortingOrder;

        for (int i = 0; i < Capacity; i++)
        {
            if (dots[i] != null)
                continue;

            var go = new GameObject($"Trail{i}")
            {
                layer = layer
            };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = ReplayStudioSprites.Circle();
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            dots[i] = renderer;
        }
    }

    private static bool TryFind(IReadOnlyList<MatchPosition> positions, byte playerId, out MatchPosition position)
    {
        for (int i = 0; i < positions.Count; i++)
        {
            if (positions[i].PlayerId == playerId)
            {
                position = positions[i];
                return true;
            }
        }

        position = default;
        return false;
    }
}
