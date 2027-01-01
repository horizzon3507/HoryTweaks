using System;
using AmongUs.GameOptions;
using TMPro;
using UnityEngine;

namespace HoryTweaks;

// The list of players on the end screen, after the game summary of https://github.com/D1GQ/BetterAmongUs
[HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.SetEverythingUp))]
internal static class MatchResults
{
    private const float Width = 2.35f, RowHeight = 0.23f, Pad = 0.1f, Head = 0.44f;
    private static readonly Color Red = new(1f, 0.35f, 0.35f), Blue = new(0.45f, 0.85f, 1f), Green = new(0.5f, 1f, 0.5f);
    private static Sprite pixel;

    private static void Postfix(EndGameManager __instance)
    {
        try { Build(__instance); }
        catch (Exception error) { Logger.Exception(error, "MatchResults"); }
    }

    private static void Build(EndGameManager screen)
    {
        var rows = MatchSummary.Results;
        var camera = Camera.main;
        if (rows.Count == 0 || !camera || !screen.WinText) return;
        var root = new GameObject("HT.MatchResults") { layer = screen.WinText.gameObject.layer }.transform;
        root.SetParent(screen.transform, false);
        var corner = camera.ViewportToWorldPoint(new Vector3(0f, 1f, 0f));
        root.position = new Vector3(corner.x + 0.12f, corner.y - 0.12f, screen.WinText.transform.position.z - 1f);

        float height = Head + rows.Count * RowHeight + Pad;
        var back = Picture(root, "Back", Pixel(), new(Width / 2f, -height / 2f), Color.black);
        back.color = new Color(0f, 0f, 0f, 0.6f);
        back.transform.localScale = new Vector3(Width, height, 1f);
        Text(screen, root, MatchSummary.Outcome, Pad, -0.15f, Width - Pad * 2f, 1.5f, TextAlignmentOptions.Left);
        Text(screen, root, MatchSummary.Place, Pad, -0.32f, Width - Pad * 2f, 1.1f, TextAlignmentOptions.Left).color = new Color(0.75f, 0.75f, 0.8f);

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            float y = -Head - (i + 0.5f) * RowHeight;
            float shade = row.Alive ? 1f : 0.55f;
            var icon = Icon(row.Role);
            var image = Picture(root, "Role", icon ? icon : ClientOptionItem.Disc(), new(Pad + 0.08f, y), icon ? Color.white : row.Impostor ? Red : Blue);
            var size = image.sprite.bounds.size;
            image.transform.localScale = Vector3.one * ((icon ? 0.21f : 0.11f) / Mathf.Max(size.x, size.y));
            image.color *= new Color(1f, 1f, 1f, shade);

            var name = Text(screen, root, row.Alive ? row.Name : $"<s>{row.Name}</s>", Pad + 0.26f, y, 1.35f, 1.4f, TextAlignmentOptions.Left);
            // Dark body colors would vanish on the dark panel.
            name.color = Color.Lerp(Utils.BodyColor((byte)row.ColorId), Color.white, 0.35f) * new Color(1f, 1f, 1f, shade);

            bool done = row.Tasks is { Total: > 0 } tasks && tasks.Completed == tasks.Total;
            string score = row.Left ? Translator.Get("summaryLeft") : row.Impostor ? $"†{row.Kills}" : row.Tasks?.ToString().Trim() ?? "";
            var stat = Text(screen, root, score, Width - Pad - 0.6f, y, 0.6f, 1.25f, TextAlignmentOptions.Right);
            stat.color = (row.Left ? Color.gray : row.Impostor ? Red : done ? Green : Blue) * new Color(1f, 1f, 1f, shade);
        }
    }

    // The game ships the same role icons the wiki shows, for every role it has.
    private static Sprite Icon(string role)
    {
        if (!RoleManager.InstanceExists || !Enum.TryParse<RoleTypes>(role, out var type)) return null;
        var data = RoleManager.Instance.GetRole(type);
        return !data ? null : data.RoleIconColor ? data.RoleIconColor : data.RoleIconWhite ? data.RoleIconWhite : data.RoleIconSolid;
    }

    private static Sprite Pixel()
    {
        if (pixel) return pixel;
        var white = Texture2D.whiteTexture;
        pixel = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        pixel.hideFlags |= HideFlags.HideAndDontSave;
        return pixel;
    }

    private static SpriteRenderer Picture(Transform root, string name, Sprite sprite, Vector2 position, Color color)
    {
        var picture = new GameObject(name) { layer = root.gameObject.layer }.AddComponent<SpriteRenderer>();
        picture.transform.SetParent(root, false);
        picture.transform.localPosition = new Vector3(position.x, position.y, name == "Back" ? 0.1f : 0f);
        picture.sprite = sprite;
        picture.color = color;
        return picture;
    }

    private static TextMeshPro Text(EndGameManager screen, Transform root, string value, float x, float y, float width, float size, TextAlignmentOptions align)
    {
        var text = Object.Instantiate(screen.WinText, root);
        text.name = "Text";
        text.gameObject.DestroyTranslator();
        text.transform.localScale = Vector3.one;
        text.rectTransform.pivot = new Vector2(0f, 0.5f);
        text.rectTransform.sizeDelta = new Vector2(width, RowHeight);
        text.transform.localPosition = new Vector3(x, y, -0.1f);
        // The title's pixel font is hard to read this small. Names below the characters use this one.
        var label = screen.PlayerPrefab && screen.PlayerPrefab.cosmetics ? screen.PlayerPrefab.cosmetics.nameText : null;
        if (label) text.font = label.font;
        text.alignment = align;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = Color.white;
        text.text = value;
        return text;
    }
}
