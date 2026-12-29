using UnityEngine;

// https://github.com/Rabek009/MoreGamemodes/blob/master/Patches/LobbyViewSettingsPatch.cs
namespace HoryTweaks
{
    [HarmonyPatch(typeof(LobbyViewSettingsPane))]
    public class LobbyViewPatch
    {
        [HarmonyPatch(nameof(LobbyViewSettingsPane.Awake)), HarmonyPostfix]
        public static void AwakePostfix(LobbyViewSettingsPane __instance) => __instance.gameModeText.DestroyTranslator();

        [HarmonyPatch(nameof(LobbyViewSettingsPane.ChangeTab)), HarmonyPrefix]
        public static bool ChangeTabPrefix(LobbyViewSettingsPane __instance, [HarmonyArgument(0)] StringNames category)
        {
            var tab = (TabGroup)category;
            if (category is StringNames.OverviewCategory or StringNames.RolesCategory ||
                OptionItem.ForTab(tab).Count == 0) return true;
            __instance.currentTab = category;
            foreach (var item in __instance.settingsInfo)
                if (item) Object.Destroy(item.gameObject);
            __instance.settingsInfo.Clear();
            __instance.taskTabButton.SelectButton(false);
            __instance.rolesTabButton.SelectButton(false);
            DrawOptions(__instance, tab);
            __instance.scrollBar.ScrollToTop();
            return false;
        }

        public static void DrawOptions(LobbyViewSettingsPane __instance, TabGroup tab)
        {
            float num = 1.44f;
            int settingsCount = 0;
            foreach (var option in OptionItem.ForTab(tab))
            {
                if (!option.IsVisible) continue;
                if (option.IsHeader || option is TextOptionItem)
                {
                    num -= 0.85f;
                    CategoryHeaderMasked categoryHeaderMasked = Object.Instantiate(__instance.categoryHeaderOrigin);
                    categoryHeaderMasked.SetHeader(StringNames.None, 61);
                    categoryHeaderMasked.transform.SetParent(__instance.settingsContainer);
                    categoryHeaderMasked.transform.localScale = Vector3.one;
                    categoryHeaderMasked.transform.localPosition = new Vector3(-9.77f, num, -2f);
                    __instance.settingsInfo.Add(categoryHeaderMasked.gameObject);
                    num -= 1f;
                    categoryHeaderMasked.DestroyTranslator();
                    categoryHeaderMasked.Title.text = option.GetName();
                    settingsCount = 0;
                }
                if (option is TextOptionItem) continue;

                var panel = Object.Instantiate(__instance.infoPanelOrigin, __instance.settingsContainer);
                panel.transform.localScale = Vector3.one;
                bool left = settingsCount % 2 == 0;
                if (left && settingsCount > 0) num -= 0.85f;
                panel.transform.localPosition = new Vector3(left ? -8.95f : -3f, num, -2f);
                if (option is BooleanOptionItem) panel.SetInfoCheckbox(StringNames.None, 61, option.GetBool());
                else panel.SetInfo(StringNames.None, option.GetString(), 61);
                panel.titleText.text = option.GetName();
                if (option.Parent != null)
                    panel.transform.FindChild("LabelBackground").GetComponent<SpriteRenderer>().color =
                        GameOptionsMenuPatch.GetStyle(option).color;
                __instance.settingsInfo.Add(panel.gameObject);
                ++settingsCount;
            }
            __instance.scrollBar.SetYBoundsMax(-num - 1.44f);
        }
    }
}
