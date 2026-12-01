using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// High-level camera modes of the replay studio.
/// </summary>
internal enum ReplayCameraMode
{
    Free,
    Fit,
    Follow
}

/// <summary>
/// Pan/zoom state applied to the camera rig that sits between the fixed map panel and the fitted
/// map root. Keeping the fit transform on the map root preserves the proven map-rendering math,
/// while this rig adds studio navigation without rewriting it.
/// </summary>
internal sealed class ReplayStudioCamera
{
    internal const float MinZoom = 1f;
    internal const float MaxZoom = 6f;

    // Directed zoom is map-relative: on wide maps even the scene model's normal gameplay zoom can
    // exceed the manual maximum once converted into whole-map-fit units. Twelve leaves headroom for
    // the 2.5× close-ups used by the Core presets without letting hand-authored data become infinite.
    private const float MaxDirectedZoom = 12f;
    private const float ZoomStep = 1.25f;
    private const float FollowMinimumZoom = 1.6f;
    private const float FollowDefaultZoom = 2f;

    internal ReplayCameraMode Mode { get; private set; } = ReplayCameraMode.Fit;
    internal byte? FollowedPlayerId { get; private set; }
    internal float Zoom { get; private set; } = 1f;
    internal Vector2 Pan { get; private set; }

    internal void Reset()
    {
        Mode = ReplayCameraMode.Fit;
        FollowedPlayerId = null;
        Zoom = 1f;
        Pan = Vector2.zero;
    }

    internal void ShowWholeMap()
    {
        Mode = ReplayCameraMode.Fit;
        FollowedPlayerId = null;
        Zoom = 1f;
        Pan = Vector2.zero;
    }

    internal void UseFreeCamera()
    {
        Mode = ReplayCameraMode.Free;
        FollowedPlayerId = null;
    }

    /// <summary>
    /// Leaves follow mode without discarding the pan/zoom the user currently sees. This is used
    /// when follow becomes impossible; resetting the view as well would feel like a jump cut.
    /// </summary>
    internal void StopFollowing()
    {
        if (Mode == ReplayCameraMode.Follow)
        {
            Mode = ReplayCameraMode.Free;
        }

        FollowedPlayerId = null;
    }

    internal void Follow(byte playerId)
    {
        Mode = ReplayCameraMode.Follow;
        FollowedPlayerId = playerId;
        if (Zoom < FollowMinimumZoom)
        {
            Zoom = FollowDefaultZoom;
        }
    }

    /// <summary>
    /// Follows a player at an exact directed zoom. Unlike the interactive <see cref="Follow"/> verb,
    /// this never preserves a lower zoom: scene playback is authored state, and reinterpreting it as
    /// a minimum would make every seek land on a different shot depending on what the user did before.
    /// </summary>
    internal void FollowAt(byte playerId, float zoom)
    {
        Mode = ReplayCameraMode.Follow;
        FollowedPlayerId = playerId;
        Zoom = Mathf.Clamp(zoom, MinZoom, MaxDirectedZoom);
    }

    /// <summary>
    /// Centres a rig-local point in the panel at an exact directed zoom while switching to free mode.
    /// The input is rig-local rather than panel-local because the studio owns the map fitting chain;
    /// integrations should think in replay world positions, not in transient viewport pixels.
    /// </summary>
    internal void CenterFreeOn(Vector2 rigLocalPoint, float zoom)
    {
        Mode = ReplayCameraMode.Free;
        FollowedPlayerId = null;
        Zoom = Mathf.Clamp(zoom, MinZoom, MaxDirectedZoom);
        Pan = -rigLocalPoint * Zoom;
    }

    /// <summary>
    /// Converts a point in marker space into the rig-local frame, using the same local transform
    /// chain the renderer already uses: markers → map root → camera rig.
    /// </summary>
    internal static Vector2 MarkerToRigLocal(Vector2 point, Transform mapRoot, Transform markers)
    {
        var markerLocal = markers.localPosition + Vector3.Scale(markers.localScale, new Vector3(point.x, point.y, 0f));
        var rigLocal = mapRoot.localPosition + Vector3.Scale(mapRoot.localScale, markerLocal);
        return new Vector2(rigLocal.x, rigLocal.y);
    }

    /// <summary>
    /// Centers the followed point in the panel. The rig transform is uniform and unrotated, so the
    /// inverse mapping is exact and does not need a temporary matrix reconstruction.
    /// </summary>
    internal void CenterOn(Vector2 rigLocalPoint)
    {
        if (Mode != ReplayCameraMode.Follow)
            return;

        Pan = -rigLocalPoint * Zoom;
    }

    /// <summary>
    /// Keeps at least part of the fitted content near the viewport. Without this guard a fast drag
    /// can move the whole map outside the clipped panel and leave the user with no visual anchor.
    /// The content size is measured after the map-root fit, in panel units at zoom 1.
    /// </summary>
    internal void ClampPan(float fittedContentWidth, float fittedContentHeight, float viewportWidth, float viewportHeight, float margin = 0.25f)
    {
        if (Mode == ReplayCameraMode.Fit)
            return;

        float excessX = Mathf.Max(0f, fittedContentWidth * Zoom - viewportWidth) * 0.5f + margin;
        float excessY = Mathf.Max(0f, fittedContentHeight * Zoom - viewportHeight) * 0.5f + margin;
        Pan = new Vector2(
            Mathf.Clamp(Pan.x, -excessX, excessX),
            Mathf.Clamp(Pan.y, -excessY, excessY));
    }

    /// <summary>
    /// Applies a panel-local mouse drag. Manual panning always breaks follow mode: otherwise the
    /// next follow update would immediately erase the user's deliberate camera movement.
    /// </summary>
    internal void PanBy(Vector2 panelLocalDelta)
    {
        if (Mode == ReplayCameraMode.Follow)
        {
            Mode = ReplayCameraMode.Free;
            FollowedPlayerId = null;
        }
        else if (Mode == ReplayCameraMode.Fit)
        {
            Mode = ReplayCameraMode.Free;
        }

        Pan += panelLocalDelta;
    }

    /// <summary>
    /// Zooms around the mouse position in panel-local coordinates rather than around the panel
    /// center, which is the behavior users expect from a map. Positive scroll zooms in.
    /// </summary>
    internal void ZoomAt(Vector2 panelLocalPoint, float scrollSteps)
    {
        if (Mathf.Approximately(scrollSteps, 0f))
            return;

        float factor = Mathf.Pow(ZoomStep, scrollSteps);
        // A directed scene may legitimately leave the camera above the manual maximum. When the
        // user takes over from that state, scrolling out must step down smoothly instead of jumping
        // straight to MaxZoom; scrolling in simply holds the already-exceptional zoom.
        float upperZoom = Mathf.Max(MaxZoom, Zoom);
        float newZoom = Mathf.Clamp(Zoom * factor, MinZoom, upperZoom);
        if (Mathf.Approximately(newZoom, Zoom))
            return;

        if (Mode == ReplayCameraMode.Fit)
        {
            Mode = ReplayCameraMode.Free;
        }

        // Keep the same rig-local content under the cursor before and after the zoom.
        Vector2 content = (panelLocalPoint - Pan) / Zoom;
        Pan = panelLocalPoint - content * newZoom;
        Zoom = newZoom;
    }

    internal void Apply(Transform cameraRig)
    {
        if (cameraRig == null)
            return;

        if (Mode == ReplayCameraMode.Fit)
        {
            cameraRig.localPosition = Vector3.zero;
            cameraRig.localScale = Vector3.one;
            return;
        }

        cameraRig.localPosition = new Vector3(Pan.x, Pan.y, 0f);
        cameraRig.localScale = new Vector3(Zoom, Zoom, 1f);
    }
}
