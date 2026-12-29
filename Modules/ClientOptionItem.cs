using System;
using BepInEx.Configuration;
using UnityEngine;

namespace HoryTweaks;

// Credit: https://github.com/tukasa0001/TownOfHost
internal readonly record struct ClientOptionItem(string Key, ConfigEntry<bool> Config, Action Changed = null)
{
    private const string Panel = "HT.ClientOptions";
    private static readonly Color32 Enabled = new(0, 165, 255, 255);

    internal static void Close(OptionsMenuBehaviour menu)
    {
        var panel = menu.transform.Find(Panel);
        if (panel) panel.gameObject.SetActive(false);
    }

    internal static void Build(OptionsMenuBehaviour menu, ClientOptionItem[] items)
    {
        var template = menu.DisableMouseMovement;
        if (!template || !menu.Background || menu.transform.Find(Panel)) return;
        var general = template.transform.parent?.parent?.parent;
        if (!general || general.Find("HT.OpenTweaks")) return;

        ToggleButtonBehaviour Add(Transform parent, string label, Vector3 position, Action click)
        {
            var toggle = Object.Instantiate(template, parent);
            toggle.transform.localPosition = position;
            toggle.name = label;
            toggle.Text.DestroyTranslator();
            toggle.Text.text = label;
            var button = toggle.GetComponent<PassiveButton>();
            button.OnClick = new();
            button.OnClick.AddListener(click);
            return toggle;
        }

        GameObject panel = null;
        ToggleButtonBehaviour[] toggles = null;
        void BuildPanel()
        {
            var background = Object.Instantiate(menu.Background, menu.transform);
            background.name = Panel;
            background.transform.localScale = new(0.9f, 0.9f, 1f);
            background.transform.localPosition += Vector3.back * 8;
            background.size += new Vector2(3f, 0f);
            panel = background.gameObject;
            panel.SetActive(false);

            var back = Add(background.transform, "Back", new(2.6f, -2.3f, -6f), () => panel.SetActive(false));
            back.Background.color = Palette.DisabledGrey;
            toggles = new ToggleButtonBehaviour[items.Length];
            float spacing = items.Length > 3 ? 3.8f / ((items.Length - 1) / 3) : 0f;
            for (int i = 0; i < items.Length; ++i)
            {
                int index = i;
                var item = items[i];
                var pos = new Vector3((i % 3 - 1) * 2.6f, 2.2f - i / 3 * spacing, -6f);
                toggles[i] = Add(background.transform, Translator.Get(item.Key), pos, () =>
                {
                    item.Config.Value = !item.Config.Value;
                    Refresh(index);
                    item.Changed?.Invoke();
                });
            }
        }

        void Refresh(int i)
        {
            var toggle = toggles[i];
            Color32 color = items[i].Config.Value ? Enabled : new Color32(77, 77, 77, 255);
            toggle.Background.color = color;
            toggle.Rollover?.ChangeOutColor(color);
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
        var open = Add(general, "Tweaks", position, () =>
        {
            if (!panel) BuildPanel();
            for (int i = 0; i < items.Length; ++i) Refresh(i);
            panel.SetActive(true);
        });
        open.name = "HT.OpenTweaks";
        open.Background.color = Enabled;
    }
}
