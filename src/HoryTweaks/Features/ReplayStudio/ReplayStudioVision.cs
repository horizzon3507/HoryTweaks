using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Screen-space darkening layer for player vision. The overlay stays outside the camera rig while
/// its transparent hole is repositioned and resized in panel space; this reproduces a world-space
/// vision circle without a custom shader or stencilgraph, both fragile in IL2CPP builds.
/// </summary>
internal sealed class ReplayStudioVision
{
    private const float DarknessAlpha = 0.76f;
    private const float CoverMargin = 0.35f;

    private SpriteRenderer? overlay;
    private float coverSize = 1f;
    private Sprite? appliedSprite;

    /// <summary>
    /// Creates the overlay lazily because many replays are watched without ever enabling vision.
    /// </summary>
    internal void Ensure(Transform panel, float panelWidth, float panelHeight, int layer, int sortingLayerId, int sortingOrder)
    {
        if (overlay != null)
            return;

        coverSize = Mathf.Sqrt(panelWidth * panelWidth + panelHeight * panelHeight) + CoverMargin;
        var go = new GameObject("PlayerVision")
        {
            layer = layer
        };
        go.transform.SetParent(panel, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = new Vector3(coverSize, coverSize, 1f);

        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sprite = ReplayStudioSprites.Vision(0.2f);
        appliedSprite = overlay.sprite;
        overlay.color = new Color(0f, 0f, 0f, DarknessAlpha);
        overlay.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        overlay.sortingLayerID = sortingLayerId;
        overlay.sortingOrder = sortingOrder;
        overlay.gameObject.SetActive(false);
    }

    /// <summary>
    /// Moves and reshapes the vision hole. <paramref name="radiusPanel"/> already includes map fit
    /// and camera zoom, which is what makes the fixed overlay behave like a world-space circle.
    /// </summary>
    internal void Update(bool enabled, Vector2 centerPanel, float radiusPanel)
    {
        if (overlay == null)
            return;

        if (overlay.gameObject.activeSelf != enabled)
        {
            overlay.gameObject.SetActive(enabled);
        }

        if (!enabled)
            return;

        overlay.transform.localPosition = new Vector3(centerPanel.x, centerPanel.y, -0.02f);
        float ratio = Mathf.Clamp(radiusPanel / Mathf.Max(coverSize * 0.5f, 0.0001f), 0.015f, 0.995f);
        var sprite = ReplayStudioSprites.Vision(ratio);
        if (!ReferenceEquals(sprite, appliedSprite))
        {
            appliedSprite = sprite;
            overlay.sprite = sprite;
        }
    }

    internal void Hide()
    {
        if (overlay != null && overlay.gameObject.activeSelf)
        {
            overlay.gameObject.SetActive(false);
        }
    }
}
