using UnityEngine;

namespace HoryTweaks;

// https://github.com/Yumenopai/TownOfHost_Y
#if !ANDROID
[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
public static class Zoom
{
    private const float DefaultZoom = 3f;
    private const float ZoomFactor = 1.2f;
    private static float lastZoom = DefaultZoom;

    public static void Postfix(HudManager __instance)
    {
        float scroll = Input.mouseScrollDelta.y;
        if (scroll == 0 && lastZoom == DefaultZoom) return;
        if (!AmongUsClient.Instance) return;

        bool allowed = Main.ScrollZoom.Value && Utils.CanMove && (Utils.IsLobby || Utils.IsShip && !Utils.IsMeeting && Utils.IsDead);
        if (allowed && scroll == 0) return;
        var camera = Camera.main;
        if (!camera || !__instance.UICamera || Screen.height == 0) return;

        float size = allowed
            ? Mathf.Clamp(camera.orthographicSize * (scroll > 0 ? 1f / ZoomFactor : ZoomFactor), DefaultZoom, 18f)
            : DefaultZoom;
        if (Mathf.Abs(size - DefaultZoom) < 0.01f) size = DefaultZoom;
        if (Mathf.Abs(size - lastZoom) < 0.01f) return;

        lastZoom = size;
        camera.orthographicSize = size;
        __instance.UICamera.orthographicSize = size;
        if (__instance.ShadowQuad) __instance.ShadowQuad.gameObject.SetActive(size == DefaultZoom && !Utils.IsDead);
        ResolutionManager.ResolutionChanged.Invoke((float)Screen.width / Screen.height, Screen.width, Screen.height, Screen.fullScreen);
    }
}
#endif
