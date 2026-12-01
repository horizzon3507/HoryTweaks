namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Immutable user choices for one deterministic replay export.
/// </summary>
internal sealed record VideoExportOptions(
    int StartMs,
    int EndMs,
    bool Portrait,
    int Width,
    int Height,
    int Fps)
{
    internal int DurationMs => EndMs - StartMs;
}
