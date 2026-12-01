using HoryTweaks.Features.ClientOptions;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Small modal surface used by replay integrations. It centralizes the three details every overlay
/// otherwise has to rediscover: sorting above the studio chrome, projection-aware hit testing for
/// input blocking, and destruction-safe Unity object lifetime checks.
/// </summary>
internal sealed class ReplayStudioPanelSurface
{
    private const int BorderOrderOffset = 70;
    private const int BackdropOrderOffset = 71;
    private const int ButtonOrderOffset = 74;
    private const int TextOrderOffset = 78;

    private static readonly Color BorderColor = new(0.32f, 0.48f, 0.68f, 0.95f);
    private static readonly Color BackdropColor = new(0.015f, 0.025f, 0.045f, 0.94f);

    private readonly int sortingLayerId;
    private readonly int sortingOrder;

    private ReplayStudioPanelSurface(GameObject root, ToggleButtonBehaviour template, float width, float height, int sortingLayerId, int sortingOrder)
    {
        Root = root;
        Template = template;
        Width = width;
        Height = height;
        this.sortingLayerId = sortingLayerId;
        this.sortingOrder = sortingOrder;
    }

    internal GameObject Root { get; }

    internal ToggleButtonBehaviour Template { get; }

    internal float Width { get; }

    internal float Height { get; }

    internal bool IsVisible => Root != null && Root.activeSelf;

    /// <summary>
    /// Creates the surface and its opaque backing. The border is a second enlarged square rather
    /// than a drawn outline because the studio already relies on procedural one-pixel sprites and
    /// introducing a shader or texture for a modal edge would be disproportionate.
    /// </summary>
    internal static ReplayStudioPanelSurface? Create(
        Transform parent,
        ToggleButtonBehaviour template,
        string name,
        Vector3 center,
        float width,
        float height)
    {
        if (parent == null || template == null)
            return null;

        int sortingLayerId = template.Background != null ? template.Background.sortingLayerID : 0;
        int sortingOrder = template.Background != null ? template.Background.sortingOrder : 0;

        var root = new GameObject(name)
        {
            layer = template.gameObject.layer
        };
        root.transform.SetParent(parent, false);
        root.transform.localPosition = center;
        root.transform.localScale = Vector3.one;
        root.transform.SetAsLastSibling();

        var surface = new ReplayStudioPanelSurface(root, template, width, height, sortingLayerId, sortingOrder);
        surface.CreateSprite("Border", Vector3.zero, new Vector2(width + 0.045f, height + 0.045f), BorderColor, BorderOrderOffset);
        surface.CreateSprite("Backdrop", Vector3.zero, new Vector2(width, height), BackdropColor, BackdropOrderOffset);
        return surface;
    }

    /// <summary>
    /// Creates a panel-local sprite with the panel sorting already applied.
    /// </summary>
    internal SpriteRenderer CreateSprite(string name, Vector3 position, Vector2 size, Color color, int orderOffset)
    {
        var go = new GameObject(name)
        {
            layer = Root.layer
        };
        go.transform.SetParent(Root.transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = ReplayStudioSprites.Square();
        renderer.color = color;
        renderer.maskInteraction = SpriteMaskInteraction.None;
        renderer.sortingLayerID = sortingLayerId;
        renderer.sortingOrder = sortingOrder + orderOffset;
        return renderer;
    }

    /// <summary>
    /// Creates a text label and forces it above both the modal backing and cloned button art.
    /// </summary>
    internal TextMeshPro? CreateText(string name, Vector3 position, Vector2 size, float fontScale, TextAlignmentOptions alignment)
    {
        var text = OptionsPageWidgets.CreateText(Root.transform, Template, name, position, size, fontScale, alignment);
        if (text == null)
            return null;

        text.overflowMode = TextOverflowModes.Overflow;
        var renderer = text.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder + TextOrderOffset;
        }

        return text;
    }

    /// <summary>
    /// Creates a cloned studio button and raises every visual child as a unit. Text and sprites need
    /// different orders even though they belong to the same widget; a single recursive order would
    /// make their tie-break dependent on hierarchy accident rather than intent.
    /// </summary>
    internal ToggleButtonBehaviour? CreateButton(string label, Vector3 position, float widthScale, Action onClick)
    {
        var button = OptionsPageWidgets.CreateButton(Root.transform, Template, label, position, widthScale, onClick);
        if (button == null)
            return null;

        foreach (var renderer in button.GetComponentsInChildren<SpriteRenderer>(true))
        {
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder + ButtonOrderOffset;
        }

        foreach (var text in button.GetComponentsInChildren<TextMeshPro>(true))
        {
            var renderer = text.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sortingLayerID = sortingLayerId;
                renderer.sortingOrder = sortingOrder + TextOrderOffset;
            }
        }

        return button;
    }

    internal void SetVisible(bool visible)
    {
        if (Root != null && Root.activeSelf != visible)
        {
            Root.SetActive(visible);
        }
    }

    /// <summary>
    /// Tests the backing rectangle in the same camera-projected local space used by studio map input.
    /// This is what keeps clicks on a modal from also panning the replay underneath it.
    /// </summary>
    internal bool ContainsScreen(Vector3 screenPosition)
    {
        return IsVisible
            && ReplayStudioInput.TryGetScreenLocal(screenPosition, Root.transform, out var local)
            && ReplayStudioInput.Inside(local, Width, Height);
    }
}
