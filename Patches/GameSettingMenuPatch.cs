using System;
using TMPro;
using UnityEngine;

// https://github.com/Yumenopai/TownOfHost_Y/blob/main/Patches/GameSettingMenuPatch.cs
namespace HoryTweaks
{
    [HarmonyPatch(typeof(GameSettingMenu))]
    public class GameSettingMenuPatch
    {
        private static GameOptionsMenu templateGameOptionsMenu;
        private static PassiveButton templateGameSettingsButton;
        private static readonly Dictionary<TabGroup, PassiveButton> Buttons = new();
        private static readonly Dictionary<TabGroup, (GameOptionsMenu Menu, int Preset)> Tabs = new();

        private static GameSettingMenu owner;

        private static void EnsureButtons(GameSettingMenu __instance)
        {
            if (Buttons.Count != 0) return;
            var parent = __instance.GameSettingsButton.transform.parent;
            foreach (var tab in Enum.GetValues<TabGroup>())
            {
                var button = Object.Instantiate(templateGameSettingsButton, parent);
                string title = Utils.GetTabName(tab);
                button.name = "Button_" + title;
                button.gameObject.SetActive(true);
                var label = button.GetComponentInChildren<TextMeshPro>();
                label.DestroyTranslator();
                label.text = title;

                int index = (int)tab;
                button.transform.localPosition = new(index % 2 == 0 ? -3.9f : -2.4f, -0.9f - 0.5f * (index / 2), 0f);
                button.transform.localScale = new(0.45f, 0.6f, 1f);
                button.OnClick = new();
                button.OnClick.AddListener((Action)(() => __instance.ChangeTab(index + 3, false)));
                Buttons.Add(tab, button);
                __instance.ControllerSelectable.Add(button);
            }
        }

        private static void SetDefaultButton(GameSettingMenu __instance)
        {
            var gamepreset = __instance.GamePresetsButton;
            gamepreset.gameObject.SetActive(false);

            var gamesettings = __instance.GameSettingsButton;
            gamesettings.transform.localScale = new Vector3(0.45f, 0.6f, 1f);
            gamesettings.transform.localPosition = new Vector3(-3.9f, -0.4f, 0f);

            var rolesettings = __instance.RoleSettingsButton;
            rolesettings.transform.localScale = new Vector3(0.45f, 0.6f, 1f);
            rolesettings.transform.localPosition = new(-2.4f, -0.4f, 0f);
            var label = rolesettings.GetComponentInChildren<TextMeshPro>();
            label.DestroyTranslator();
            label.text = "Vanilla Roles";
        }

        [HarmonyPatch(nameof(GameSettingMenu.ChangeTab)), HarmonyPrefix]
        public static bool ChangeTabPrefix(GameSettingMenu __instance, ref int tabNum, [HarmonyArgument(1)] bool previewOnly)
        {
            bool show = !previewOnly || Controller.currentTouchType == Controller.TouchType.Joystick;
            var group = (TabGroup)(tabNum - 3);
            Buttons.TryGetValue(group, out var selected);
            if (tabNum >= 3 && !selected) return false;
            if (show)
            {
                var previous = (TabGroup)(ModGameOptionsMenu.TabIndex - 3);
                ModGameOptionsMenu.TabIndex = tabNum;
                if (previous != group && Tabs.TryGetValue(previous, out var old))
                {
                    if (old.Menu) old.Menu.gameObject.SetActive(false);
                    if (Buttons.TryGetValue(previous, out var button) && button) button.SelectButton(false);
                }
            }
            if (tabNum < 3) return true;
            if (show)
            {
                __instance.PresetsTab.gameObject.SetActive(false);
                __instance.GameSettingsTab.gameObject.SetActive(false);
                __instance.RoleSettingsTab.gameObject.SetActive(false);
                __instance.GamePresetsButton.SelectButton(false);
                __instance.GameSettingsButton.SelectButton(false);
                __instance.RoleSettingsButton.SelectButton(false);

                var (settings, preset) = Tabs.GetValueOrDefault(group);
                if (!settings)
                {
                    settings = Object.Instantiate(templateGameOptionsMenu, __instance.GameSettingsTab.transform.parent);
                    settings.name = Utils.GetTabName(group);
                    preset = OptionItem.CurrentPreset;
                    Tabs[group] = (settings, preset);
                }
                settings.gameObject.SetActive(true);
                if (preset != OptionItem.CurrentPreset) RefreshPreset(settings, group);
                __instance.MenuDescriptionText.DestroyTranslator();
                __instance.MenuDescriptionText.text = Utils.GetTabName(group, true);
            }
            __instance.ToggleLeftSideDarkener(!previewOnly);
            __instance.ToggleRightSideDarkener(previewOnly);
            if (!previewOnly) selected.SelectButton(true);
            return false;
        }

        internal static void RefreshPreset(GameOptionsMenu menu, TabGroup group)
        {
            GameOptionsMenuPatch.ReCreateSettings(menu, group, true);
            Tabs[group] = (menu, OptionItem.CurrentPreset);
        }

        [HarmonyPatch(nameof(GameSettingMenu.OnEnable)), HarmonyPrefix]
        private static bool OnEnablePrefix(GameSettingMenu __instance)
        {
            if (owner != __instance)
            {
                owner = __instance;
                ModGameOptionsMenu.Reset();
                Buttons.Clear();
                Tabs.Clear();
                templateGameOptionsMenu = null;
                templateGameSettingsButton = null;
            }
            if (!templateGameOptionsMenu)
            {
                templateGameOptionsMenu = Object.Instantiate(__instance.GameSettingsTab, __instance.GameSettingsTab.transform.parent);
                templateGameOptionsMenu.gameObject.SetActive(false);
            }
            if (!templateGameSettingsButton)
            {
                templateGameSettingsButton = Object.Instantiate(__instance.GameSettingsButton, __instance.GameSettingsButton.transform.parent);
                templateGameSettingsButton.gameObject.SetActive(false);
            }
            EnsureButtons(__instance);
            SetDefaultButton(__instance);
            ControllerManager.Instance.OpenOverlayMenu(__instance.name, __instance.BackButton, __instance.DefaultButtonSelected, __instance.ControllerSelectable, false);
            DestroyableSingleton<HudManager>.Instance.menuNavigationPrompts.SetActive(false);
            if (Controller.currentTouchType != Controller.TouchType.Joystick)
                __instance.ChangeTab(1, false);
            __instance.StartCoroutine(__instance.CoSelectDefault());
            return false;
        }

        [HarmonyPatch(nameof(GameSettingMenu.Close)), HarmonyPostfix]
        private static void ClosePostfix(GameSettingMenu __instance)
        {
            if (owner != __instance) return;
            foreach (var button in Buttons.Values)
            {
                if (!button) continue;
                __instance.ControllerSelectable.Remove(button);
                Object.Destroy(button.gameObject);
            }
            foreach (var (tab, _) in Tabs.Values)
                if (tab) Object.Destroy(tab.gameObject);
            ModGameOptionsMenu.Reset();
            Buttons.Clear();
            Tabs.Clear();
        }
    }
}
