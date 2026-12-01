using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Mouse projection helpers for the studio. The game's PassiveButton pipeline is click-oriented and
/// does not expose enough state for map panning or timeline scrubbing, so the studio reads the mouse
/// directly and converts it into the local space of the relevant UI transform.
/// </summary>
internal static class ReplayStudioInput
{
    private static Camera? cachedCamera;
    private static int cachedLayer = -1;

    /// <summary>
    /// Converts the current mouse position into <paramref name="space"/> local coordinates.
    /// </summary>
    internal static bool TryGetMouseLocal(Transform space, out Vector2 local)
    {
        return TryGetScreenLocal(Input.mousePosition, space, out local);
    }

    /// <summary>
    /// Converts an arbitrary screen position into <paramref name="space"/> local coordinates.
    /// Among Us uses orthographic cameras for these menus, so the exact depth plane does not affect
    /// the x/y result; the layer-aware camera selection is the part that matters.
    /// </summary>
    internal static bool TryGetScreenLocal(Vector3 screenPosition, Transform space, out Vector2 local)
    {
        local = Vector2.zero;
        if (space == null || !TryGetScreenWorld(screenPosition, space.gameObject.layer, out var world))
            return false;

        var point = space.InverseTransformPoint(world);
        local = new Vector2(point.x, point.y);
        return true;
    }

    /// <summary>
    /// Converts a mouse movement between two screen positions into a delta in <paramref name="space"/>
    /// local coordinates. Reading both points through the same transform avoids depending on screen DPI.
    /// </summary>
    internal static bool TryGetScreenDeltaLocal(Vector3 previousScreen, Vector3 currentScreen, Transform space, out Vector2 delta)
    {
        delta = Vector2.zero;
        if (!TryGetScreenLocal(previousScreen, space, out var previous)
            || !TryGetScreenLocal(currentScreen, space, out var current))
        {
            return false;
        }

        delta = current - previous;
        return true;
    }

    internal static bool Inside(Vector2 local, float width, float height)
    {
        return local.x >= -width * 0.5f && local.x <= width * 0.5f
            && local.y >= -height * 0.5f && local.y <= height * 0.5f;
    }

    private static bool TryGetScreenWorld(Vector3 screenPosition, int layer, out Vector3 world)
    {
        world = Vector3.zero;
        var camera = FindCamera(layer);
        if (camera == null)
            return false;

        screenPosition.z = Mathf.Max(camera.nearClipPlane + 0.01f, 1f);
        world = camera.ScreenToWorldPoint(screenPosition);
        return true;
    }

    private static Camera? FindCamera(int layer)
    {
        int layerBit;
        try
        {
            layerBit = 1 << layer;
        }
        catch
        {
            layerBit = 0;
        }

        if (cachedCamera != null
            && cachedCamera.isActiveAndEnabled
            && cachedLayer == layer
            && (cachedCamera.cullingMask & layerBit) != 0)
        {
            return cachedCamera;
        }

        var main = Camera.main;
        if (main != null && main.isActiveAndEnabled && (main.cullingMask & layerBit) != 0)
        {
            cachedCamera = main;
            cachedLayer = layer;
            return main;
        }

        try
        {
            if (HudManager.InstanceExists)
            {
                var uiCamera = HudManager.Instance.UICamera;
                if (uiCamera != null && uiCamera.isActiveAndEnabled && (uiCamera.cullingMask & layerBit) != 0)
                {
                    cachedCamera = uiCamera;
                    cachedLayer = layer;
                    return uiCamera;
                }
            }
        }
        catch
        {
            // HudManager is not always fully initialized while the main-menu options are open.
        }

        // Falling back to the main camera even when the layer bit does not match is deliberate:
        // several Among Us menu objects live on layers whose culling setup differs between the
        // main menu and the in-game options overlay, and a slightly wrong projection is more useful
        // than losing all studio input.
        cachedCamera = main;
        cachedLayer = layer;
        return main;
    }
}
