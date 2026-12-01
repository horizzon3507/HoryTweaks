namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Which positional signal a heatmap aggregates. Not persisted anywhere; numbering is free.
/// </summary>
internal enum HeatmapKind
{
    /// <summary>Positions of recorded kills (the victim's spot, as carried by the event).</summary>
    Deaths,

    /// <summary>Positions where bodies were reported or emergency meetings were called.</summary>
    MeetingCalls,

    /// <summary>Positions where living players sustained near-zero movement across consecutive raw frames.</summary>
    Idle,

    /// <summary>Positions of recorded task completions.</summary>
    TaskWork
}

/// <summary>
/// A density grid over the world-space footprint of one recorded match. Cells are row-major
/// (<c>index = row * Cols + col</c>) with row 0 at the bottom of the map: increasing column moves
/// east (towards <see cref="MaxX"/>), increasing row moves north (towards <see cref="MaxY"/>).
/// Renderers that paint row 0 at the top of a texture must flip vertically themselves.
/// </summary>
/// <param name="Cols">Grid width in cells. Always at least 1.</param>
/// <param name="Rows">Grid height in cells. Always at least 1.</param>
/// <param name="MinX">Lowest world x covered by the grid.</param>
/// <param name="MinY">Lowest world y covered by the grid.</param>
/// <param name="MaxX">Highest world x covered by the grid.</param>
/// <param name="MaxY">Highest world y covered by the grid.</param>
/// <param name="Cells">Row-major density counts, exactly <c>Cols * Rows</c> entries. Owned by the grid; treat as read-only.</param>
/// <param name="Max">Highest single-cell count, cached so renderers can normalize colors without a scan. Zero when empty.</param>
internal sealed record HeatmapGrid(
    int Cols,
    int Rows,
    float MinX,
    float MinY,
    float MaxX,
    float MaxY,
    int[] Cells,
    int Max)
{
    /// <summary>
    /// Maps a world position onto its cell index, clamping out-of-range coordinates onto the
    /// nearest edge cell rather than dropping them: events recorded slightly outside the frame
    /// footprint still belong to the match and a missing dot is a worse lie than a shifted one.
    /// A degenerate axis (zero span, e.g. every sample sharing one x) maps everything to index 0
    /// along that axis, because there is no honest way to spread the points.
    /// </summary>
    internal int CellIndex(float x, float y)
    {
        int col = AxisIndex(x, MinX, MaxX, Cols);
        int row = AxisIndex(y, MinY, MaxY, Rows);
        return row * Cols + col;
    }

    /// <summary>
    /// Density count of the cell containing the world position, with the same clamping as
    /// <see cref="CellIndex"/>.
    /// </summary>
    internal int CountAt(float x, float y) => Cells[CellIndex(x, y)];

    private static int AxisIndex(float value, float min, float max, int slots)
    {
        float span = max - min;
        if (span <= 0f || !float.IsFinite(value))
            return 0;

        // Scale first and truncate: a value exactly on max would land one slot past the end,
        // which the clamp then pulls back onto the edge cell.
        int index = (int)((value - min) / span * slots);
        return Math.Clamp(index, 0, slots - 1);
    }
}
