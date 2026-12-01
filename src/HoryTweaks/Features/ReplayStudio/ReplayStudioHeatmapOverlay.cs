using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using HoryTweaks.Infrastructure.UnityInterop;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Renderer-owned heat layer inserted in marker space. The analysis core works in recorded world
/// coordinates, while the studio's map fitting chain is nontrivial; converting each cell centre at
/// the edge keeps the tested Core grid independent of Unity transforms.
/// </summary>
internal sealed class ReplayStudioHeatmapOverlay
{
    private GameObject? root;
    private int renderedCells;

    internal HeatmapKind? VisibleKind { get; private set; }

    internal bool IsVisible => root != null && root.activeSelf && renderedCells > 0;

    /// <summary>
    /// Rebuilds the layer for one grid. Rebuilding is intentional rather than cell pooling: heatmaps
    /// are static per replay and kind, so a few hundred one-time sprites are cheaper to reason about
    /// than a mutable pool whose parent can be destroyed asynchronously by the studio.
    /// </summary>
    internal bool Show(
        HeatmapGrid grid,
        HeatmapKind kind,
        MatchRecord record,
        Transform markers,
        int layer,
        int sortingLayerId,
        int sortingOrder)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(record);
        Clear();

        if (markers == null || grid.Max <= 0)
            return false;

        float worldScale = Mathf.Abs(record.MapScale) > 0.0001f ? record.MapScale : 1f;
        float spanX = grid.MaxX - grid.MinX;
        float spanY = grid.MaxY - grid.MinY;
        if (spanX <= 0f || spanY <= 0f)
            return false;

        float cellWorldWidth = spanX / grid.Cols;
        float cellWorldHeight = spanY / grid.Rows;
        float markerScaleMagnitude = Mathf.Abs(worldScale);
        float cellMarkerWidth = cellWorldWidth / markerScaleMagnitude;
        float cellMarkerHeight = cellWorldHeight / markerScaleMagnitude;
        if (!float.IsFinite(cellMarkerWidth) || !float.IsFinite(cellMarkerHeight) || cellMarkerWidth <= 0f || cellMarkerHeight <= 0f)
            return false;

        root = new GameObject("AnalysisHeatmap")
        {
            layer = layer
        };
        root.transform.SetParent(markers, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localScale = Vector3.one;

        var tint = TintFor(kind);
        for (int row = 0; row < grid.Rows; row++)
        {
            for (int col = 0; col < grid.Cols; col++)
            {
                int count = grid.Cells[row * grid.Cols + col];
                if (count <= 0)
                    continue;

                float rawX = grid.MinX + (col + 0.5f) * cellWorldWidth;
                float rawY = grid.MinY + (row + 0.5f) * cellWorldHeight;
                float mapX = rawX / worldScale * (record.MapFlipX ? -1f : 1f);
                float mapY = rawY / worldScale;

                var cell = new GameObject($"Heat{col}x{row}")
                {
                    layer = layer
                };
                cell.transform.SetParent(root.transform, false);
                cell.transform.localPosition = new Vector3(mapX, mapY, 0.08f);
                // Slightly inset cells keep single-sample noise readable as discrete evidence instead
                // of merging the whole footprint into one translucent rectangle.
                cell.transform.localScale = new Vector3(cellMarkerWidth * 0.92f, cellMarkerHeight * 0.92f, 1f);

                var renderer = cell.AddComponent<SpriteRenderer>();
                renderer.sprite = ReplayStudioSprites.Square();
                float normalized = count / (float)grid.Max;
                // Square-root normalization keeps rare deaths visible beside dense idle cells while
                // still making the hottest cell unambiguous.
                float alpha = 0.10f + 0.48f * Mathf.Sqrt(normalized);
                renderer.color = new Color(tint.r, tint.g, tint.b, alpha);
                renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                renderer.sortingLayerID = sortingLayerId;
                renderer.sortingOrder = sortingOrder;
                renderedCells++;
            }
        }

        if (renderedCells == 0)
        {
            Clear();
            return false;
        }

        VisibleKind = kind;
        return true;
    }

    internal void Hide()
    {
        if (root != null && root.activeSelf)
        {
            root.SetActive(false);
        }

        VisibleKind = null;
    }

    internal void Clear()
    {
        if (root != null)
        {
            root.DestroyObj();
        }

        root = null;
        renderedCells = 0;
        VisibleKind = null;
    }

    private static Color TintFor(HeatmapKind kind)
    {
        return kind switch
        {
            HeatmapKind.Deaths => new Color(1f, 0.12f, 0.08f),
            HeatmapKind.MeetingCalls => new Color(1f, 0.78f, 0.12f),
            HeatmapKind.Idle => new Color(0.12f, 0.72f, 1f),
            HeatmapKind.TaskWork => new Color(0.2f, 1f, 0.42f),
            _ => Color.white
        };
    }
}
