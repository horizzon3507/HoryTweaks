using System;
using BepInEx.Configuration;
using UnityEngine;

namespace HoryTweaks;

// Credit: https://github.com/tukasa0001/TownOfHost
internal readonly record struct ClientOptionItem(string Key, ConfigEntry<bool> Config, Action Changed = null)
{
    private const string Panel = "HT.Page.Tweaks";
    private const string PagePrefix = "HT.Page.";
    internal static readonly Color32 Enabled = new(0, 165, 255, 255);
    internal static readonly Color32 Disabled = new(77, 77, 77, 255);

    internal static void Close(OptionsMenuBehaviour menu)
    {
        var root = menu.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child.name.StartsWith(PagePrefix, StringComparison.Ordinal)) child.gameObject.SetActive(false);
        }
    }

    // A hidden page over the options menu. Pages are siblings, so only the shown one takes clicks.
    internal static GameObject Page(OptionsMenuBehaviour menu, string name)
    {
        var background = Object.Instantiate(menu.Background, menu.transform);
        background.name = PagePrefix + name;
        background.transform.localScale = new(0.9f, 0.9f, 1f);
        background.transform.localPosition += Vector3.back * 8;
        background.size += new Vector2(3f, 0f);
        background.gameObject.SetActive(false);
        return background.gameObject;
    }

    internal static ToggleButtonBehaviour Button(OptionsMenuBehaviour menu, Transform parent, string label, Vector3 position, Action click)
    {
        var toggle = Object.Instantiate(menu.DisableMouseMovement, parent);
        toggle.transform.localPosition = position;
        toggle.name = label;
        toggle.Text.DestroyTranslator();
        toggle.Text.text = label;
        var button = toggle.GetComponent<PassiveButton>();
        button.OnClick = new();
        button.OnClick.AddListener(click);
        return toggle;
    }

    internal static void Tint(ToggleButtonBehaviour toggle, Color32 color)
    {
        toggle.Background.color = color;
        toggle.Rollover?.ChangeOutColor(color);
    }

    private static Sprite disc;

    // A white disc with a darker rim, so the button's tint gives it any color.
    internal static Sprite Disc()
    {
        if (disc) return disc;
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                float edge = size / 2f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                byte shade = edge < 7f ? (byte)110 : byte.MaxValue;
                texture.SetPixel(x, y, new Color32(shade, shade, shade, (byte)(Mathf.Clamp01(edge) * 255f)));
            }
        texture.Apply();
        disc = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 190f);
        texture.hideFlags |= HideFlags.HideAndDontSave;
        disc.hideFlags |= HideFlags.HideAndDontSave;
        return disc;
    }

    internal static ToggleButtonBehaviour Label(OptionsMenuBehaviour menu, GameObject parent, string text, float x, float y)
    {
        var label = Button(menu, parent.transform, text, new(x, y, -6f), () => { });
        label.Background.enabled = false;
        label.transform.Find("ButtonHighlight")?.gameObject.SetActive(false);
        label.GetComponent<BoxCollider2D>().enabled = false;
        label.Text.color = new Color32(138, 212, 255, 255);
        return label;
    }

    internal static void Build(OptionsMenuBehaviour menu, params (string Title, ClientOptionItem[] Items)[] columns)
    {
        var template = menu.DisableMouseMovement;
        if (!template || !menu.Background || menu.transform.Find(Panel)) return;
        var general = template.transform.parent?.parent?.parent;
        if (!general || general.Find("HT.OpenTweaks")) return;

        GameObject panel = null;
        var toggles = new List<(ToggleButtonBehaviour Button, ClientOptionItem Item)>();
        Action refreshEvil = null;
        void BuildPanel()
        {
            panel = Page(menu, "Tweaks");
            var back = Button(menu, panel.transform, Translator.Get("back"), new(2.6f, -2.3f, -6f), () => panel.SetActive(false));
            back.Background.color = Palette.DisabledGrey;
            for (int column = 0; column < columns.Length; ++column)
            {
                var (title, items) = columns[column];
                float x = (column - 1) * 2.6f;
                Label(menu, panel, Translator.Get(title), x, 2.25f);
                for (int row = 0; row < items.Length; row++)
                {
                    var item = items[row];
                    var pos = new Vector3(x, 1.58f - row * 0.7f, -6f);
                    ToggleButtonBehaviour toggle = null;
                    toggle = Button(menu, panel.transform, Translator.Get(item.Key), pos, () =>
                    {
                        item.Config.Value = !item.Config.Value;
                        Tint(toggle, item.Config.Value ? Enabled : Disabled);
                        item.Changed?.Invoke();
                    });
                    toggles.Add((toggle, item));
                }
            }
            refreshEvil = EvilTweaksMenu.Attach(menu, panel);
        }

        Vector3 position = new(0f, -2.4f, 1f);
        foreach (var button in menu.ControllerSelectable)
        {
            if (!button) continue;
            if (button.name == "LeaveGameButton")
            {
                position = button.transform.localPosition;
                button.transform.localPosition = new(-1.35f, -2.411f, -1f);
            }
            else if (button.name == "ReturnToGameButton")
                button.transform.localPosition = new(1.35f, -2.411f, -1f);
        }
        var open = Button(menu, general, "Tweaks", position, () =>
        {
            if (!panel) BuildPanel();
            foreach (var (button, item) in toggles) Tint(button, item.Config.Value ? Enabled : Disabled);
            refreshEvil();
            panel.SetActive(true);
        });
        open.name = "HT.OpenTweaks";
        open.Background.color = Enabled;
    }
}
