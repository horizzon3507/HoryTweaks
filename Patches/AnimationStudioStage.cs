using System;
using Innersloth.Assets;
using UnityEngine;
using UnityEngine.UI;

namespace HoryTweaks;

// Draws the game's own characters and item previews far from the scene, and lays the picture over the panel.
internal static partial class AnimationStudio
{
    // One canvas unit of the panel is a hundredth of a world unit here.
    private static readonly Vector3 StageCentre = new(500f, 500f, 0f);
    private static Camera stageCamera;
    private static RenderTexture picture;
    private static Transform stage;
    private static PoolablePlayer template;
    private static readonly PoolablePlayer[] characters = new PoolablePlayer[2];
    private static readonly string[] looks = new string[2];
    private static readonly SpriteRenderer[] thumbnails = new SpriteRenderer[Cells];
    private static CosmeticData[] shownCells;
    private static int shownColor;
    private static Transform view, slot;
    private static Vector3 originalScale, originalPosition;
    private static Vector2 ViewPosition => mode == Mode.Player ? new(215f, 35f) : new(-430f, 110f);

    private static void AddStage(Transform root)
    {
        var page = KillPage();
        template = page && page.genericKillAnimations.Length > 0 ? page.genericKillAnimations[0].Prefab?.killerParts : null;
        Array.Clear(characters);
        Array.Clear(looks);
        Array.Clear(thumbnails);

        stage = new GameObject("HT.Stage").transform;
        stage.SetParent(scene.transform, false);
        stage.position = StageCentre;
        stageCamera = new GameObject("HT.StageCamera").AddComponent<Camera>();
        stageCamera.transform.SetParent(stage, false);
        stageCamera.transform.localPosition = new Vector3(0f, 0f, -20f);
        stageCamera.orthographic = true;
        stageCamera.orthographicSize = PanelSize.y / 200f;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = Color.clear;
        float scale = scene.canvas.scaleFactor * root.localScale.x;
        // The texture of the last visit is not freed with its scene.
        if (picture) Object.Destroy(picture);
        picture = new RenderTexture(Mathf.CeilToInt(PanelSize.x * scale), Mathf.CeilToInt(PanelSize.y * scale), 16, RenderTextureFormat.ARGB32);
        stageCamera.targetTexture = picture;

        var layer = new GameObject("Picture") { layer = root.gameObject.layer };
        var rect = layer.AddComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.sizeDelta = PanelSize;
        var image = layer.AddComponent<RawImage>();
        image.texture = picture;
        image.raycastTarget = false;
    }

    private static void SetStage(bool visible)
    {
        if (stage) stage.gameObject.SetActive(visible);
    }

    private static Vector3 OnStage(Vector2 panelPosition) => new(panelPosition.x / 100f, panelPosition.y / 100f, 0f);

    // Use a live native view instead of starting a second animator with a different clock.
    private static void AttachView()
    {
        if (view || choice >= clips.Count) return;
        view = clips[choice].View();
        if (!view) return;
        slot = view.parent;
        (originalPosition, originalScale) = (view.localPosition, view.localScale);
        view.SetParent(stage, false);
        view.localPosition = OnStage(ViewPosition);
        float scale = mode == Mode.Player ? 2f : 1.4f;
        view.localScale = new(Mathf.Sign(originalScale.x) * scale, scale, 1f);
    }

    private static void ReleaseView()
    {
        if (view && slot)
        {
            view.SetParent(slot, false);
            view.localPosition = originalPosition;
            view.localScale = originalScale;
        }
        slot = view = null;
    }

    // A character is built again whenever its look changes, so no hat or pet is left over from the last one.
    private static void RefreshCharacters()
    {
        if (!template) return;
        for (int i = 0; i < (mode == Mode.Kill ? 2 : 1); i++)
        {
            var who = i == 0 ? You : Other;
            string look = $"{classic}|{who.ColorId}|{who.Complete()}";
            if (characters[i] && looks[i] == look) continue;
            if (characters[i]) Object.Destroy(characters[i].gameObject);
            var player = Object.Instantiate(template, stage);
            player.gameObject.SetActive(true);
            player.transform.localPosition = OnStage(new(mode == Mode.Kill ? -542f + i * 200f : -430f, 95f));
            player.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            player.ToggleName(false);
            player.SetBodyType(classic ? PlayerBodyTypes.Classic : PlayerBodyTypes.Normal);
            player.UpdateFromPlayerOutfit(mode == Mode.Meeting ? who.Bare() : who.Worn(), PlayerMaterial.MaskType.None, false, true);
            Stand(player);
            (characters[i], looks[i]) = (player, look);
        }
    }

    // The kill animation leaves its body mid-swing. Standing still also puts the hat and visor in place.
    private static void Stand(PoolablePlayer player)
    {
        var client = AmongUsClient.Instance;
        var animations = client ? client.PlayerPrefab.GetComponentInChildren<PlayerAnimations>(true) : null;
        var body = player.transform.Find("BodyForms/Normal");
        if (!animations || !body || !body.TryGetComponent<PowerTools.SpriteAnim>(out var animator)) return;
        // The hat and visor follow points on the normal body, so it keeps standing unseen behind the classic one.
        body.gameObject.SetActive(true);
        body.GetComponent<SpriteRenderer>().enabled = !classic;
        foreach (var group in animations.animationGroups)
            if (group.BodyType == PlayerBodyTypes.Normal) animator.Play(group.IdleAnim, 1f);
    }

    // Item previews are the ones the inventory uses, tinted with the color of the character being dressed.
    private static void ShowThumbnails(CosmeticData[] items)
    {
        int color = Editing.ColorId;
        if (items == null ? shownCells == null : shownCells != null && color == shownColor && items.SequenceEqual(shownCells)) return;
        (shownCells, shownColor) = (items, color);
        for (int i = 0; i < Cells; i++)
        {
            if (thumbnails[i]) Object.Destroy(thumbnails[i].gameObject);
            thumbnails[i] = null;
            if (items == null || !items[i]) continue;
            var renderer = new GameObject($"Item{i}") { layer = panel.layer }.AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(stage, false);
            renderer.transform.localPosition = OnStage(CellPosition(i) + new Vector2(0f, 12f));
            renderer.transform.localScale = Vector3.zero;
            thumbnails[i] = renderer;
            // Nameplates carry no preview picture, only their icon.
            if (items[i].TryCast<NamePlateData>() == null) items[i].SetPreview(renderer, color);
            else scene.StartCoroutine(items[i].CoLoadIcon((Action<Sprite, AddressableAsset>)((sprite, _) =>
            {
                if (renderer) renderer.sprite = sprite;
            })));
        }
    }

    // Previews load on their own time, and each item comes in its own size.
    private static void FitThumbnails()
    {
        foreach (var renderer in thumbnails)
        {
            if (!renderer || !renderer.sprite || renderer.transform.localScale != Vector3.zero) continue;
            var size = renderer.sprite.bounds.size;
            float scale = Mathf.Min(1.1f / size.x, 0.64f / size.y);
            renderer.transform.localScale = new Vector3(scale, scale, 1f);
            var centre = renderer.sprite.bounds.center * scale;
            renderer.transform.localPosition -= new Vector3(centre.x, centre.y, 0f);
        }
    }
}
