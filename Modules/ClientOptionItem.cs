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

    internal static void Build(OptionsMenuBehaviour menu, ClientOptionItem[] items)
    {
        var template = menu.DisableMouseMovement;
        if (!template || !menu.Background || menu.transform.Find(Panel)) return;
        var general = template.transform.parent?.parent?.parent;
        if (!general || general.Find("HT.OpenTweaks")) return;

        GameObject panel = null;
        ToggleButtonBehaviour[] toggles = null;
        Action refreshEvil = null;
        void BuildPanel()
        {
            panel = Page(menu, "Tweaks");
            var back = Button(menu, panel.transform, "Back", new(2.6f, -2.3f, -6f), () => panel.SetActive(false));
            back.Background.color = Palette.DisabledGrey;
            toggles = new ToggleButtonBehaviour[items.Length];
            float spacing = items.Length > 3 ? 3.8f / ((items.Length - 1) / 3) : 0f;
            for (int i = 0; i < items.Length; ++i)
            {
                int index = i;
                var item = items[i];
                var pos = new Vector3((i % 3 - 1) * 2.6f, 2.2f - i / 3 * spacing, -6f);
                toggles[i] = Button(menu, panel.transform, Translator.Get(item.Key), pos, () =>
                {
                    item.Config.Value = !item.Config.Value;
                    Refresh(index);
                    item.Changed?.Invoke();
                });
            }
            refreshEvil = EvilTweaksMenu.Attach(menu, panel);
        }

        void Refresh(int i) => Tint(toggles[i], items[i].Config.Value ? Enabled : Disabled);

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
            for (int i = 0; i < items.Length; ++i) Refresh(i);
            refreshEvil();
            panel.SetActive(true);
        });
        open.name = "HT.OpenTweaks";
        open.Background.color = Enabled;
    }
}
