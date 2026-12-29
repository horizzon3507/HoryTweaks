using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HoryTweaks;

class CreateOptionsPickerPatch
{
    private static bool InitiatedDleks;
    private static Il2CppSystem.Collections.Generic.List<UnityEngine.AddressableAssets.AssetReference> flippedPrefabs;
    internal static bool FlippedSkeld => flippedPrefabs != null &&
        AmongUsClient.Instance && AmongUsClient.Instance.ShipPrefabs?.Pointer == flippedPrefabs.Pointer;

    internal static void ResetMap()
    {
        RestoreSkeld();
        GameOptionsMapPickerPatch.Clear();
    }

    private static void RestoreSkeld()
    {
        if (flippedPrefabs is { Count: > 3 } ships) (ships[0], ships[3]) = (ships[3], ships[0]);
        flippedPrefabs = null;
    }

    private static bool SetFlipped(bool flipped)
    {
        var client = AmongUsClient.Instance;
        var ships = client ? client.ShipPrefabs : null;
        if (ships == null || ships.Count <= 3) return false;
        if (flipped && flippedPrefabs?.Pointer == ships.Pointer) return true;
        RestoreSkeld();
        if (flipped)
        {
            (ships[0], ships[3]) = (ships[3], ships[0]);
            flippedPrefabs = ships;
        }
        return true;
    }

    internal static bool SelectMap(byte map)
    {
        if (map > 5 || GameOptionsManager.Instance?.CurrentGameOptions == null) return false;
        bool hide = Utils.isHideNSeek;
        if (hide ? Main.HideNSeekOptions == null : Main.NormalOptions == null) return false;
        if (!SetFlipped(map == 3)) return false;
        byte id = MapArea.BaseMap(map);
        if (hide) Main.HideNSeekOptions.MapId = id;
        else Main.NormalOptions.MapId = id;
        GameOptionsMapPickerPatch.ShowMap(map);
        return true;
    }

    [HarmonyPatch(typeof(GameOptionsMapPicker))]
    public static class GameOptionsMapPickerPatch
    {
        private static GameOptionsMapPicker searchPicker, current;
        private static MapSelectButton dleksButton;
        private static byte? pending;

        internal static void Clear()
        {
            pending = null;
            current = null;
            dleksButton = null;
        }

        internal static void ShowMap(byte map)
        {
            if (!current) return;
            pending = map;
            if (!current.gameObject.activeInHierarchy || map == 3 && !dleksButton) return;
            var icons = current.AllMapIcons;
            if (icons == null) return;
            pending = null;
            byte id = MapArea.BaseMap(map);
            foreach (var icon in icons)
            {
                if (icon == null || (byte)icon.Name != id) continue;
                current.SelectMap(icon);
                break;
            }
            if (map == 3) SelectButton(current, dleksButton);
        }

        [HarmonyPatch(nameof(GameOptionsMapPicker.SetupMapButtons)), HarmonyPostfix]
        public static void Initialize(GameOptionsMapPicker __instance)
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "FindAGame")
            {
                searchPicker = __instance;
                ResetMap();
                return;
            }
            if (searchPicker == __instance) searchPicker = null;
            if (current != __instance) pending = null;
            current = __instance;
            dleksButton = null;
            float delay = scene == "MainMenu" && InitiatedDleks ? 0.2f : 0f;
            InitiatedDleks = true;
            new LateTask(() => AddButton(__instance), delay, "ApplyDleks", TaskScope.Menu);
        }

        private static void AddButton(GameOptionsMapPicker picker)
        {
            if (!picker || picker != current || !picker.MapImage || !picker.MapName) return;
            var parent = picker.transform;
            var existing = parent.Find("DleksButton");
            MapSelectButton button;
            if (existing)
            {
                button = existing.GetComponent<MapSelectButton>();
                if (!button) return;
            }
            else
            {
                var buttons = parent.GetComponentsInChildren<MapSelectButton>();
                const int slot = 3;
                if (buttons.Length <= slot || !buttons[0] || !buttons[slot]) return;
                button = Object.Instantiate(buttons[0], parent);
                button.name = "DleksButton";
                button.transform.position = buttons[slot].transform.position;
                button.transform.SetSiblingIndex(slot + 2);
                foreach (var icon in button.MapIcon)
                    if (icon) icon.flipX = true;
                for (int i = slot; i < buttons.Length; i++)
                    buttons[i].transform.localPosition += new Vector3(0.625f, 0f, 0f);
            }

            dleksButton = button;
            button.Button.OnClick.RemoveAllListeners();
            button.Button.OnClick.AddListener((Action)(() =>
            {
                if (picker && picker == current && button) SelectMap(3);
            }));
            if (FlippedSkeld) SelectButton(picker, button);
            else button.Button.SelectButton(false);
        }

        private static void SelectButton(GameOptionsMapPicker picker, MapSelectButton button)
        {
            if (picker.selectedButton) picker.selectedButton.Button.SelectButton(false);
            picker.selectedButton = button;
            button.Button.SelectButton(true);
            picker.selectedMapId = 3;
            picker.MapImage.sprite = Utils.LoadSprite("HoryTweaks.Resources.Images.DleksBanner.png", 100f);
            picker.MapName.sprite = Utils.LoadSprite("HoryTweaks.Resources.Images.DleksBanner-Wordart.png", 100f);
        }

        [HarmonyPatch(nameof(GameOptionsMapPicker.FixedUpdate)), HarmonyPrefix]
        public static bool UpdateSelection(GameOptionsMapPicker __instance)
        {
            if (!__instance.MapName) return false;
            if (pending is byte map && current == __instance) ShowMap(map);
            bool flipped = __instance.selectedMapId == 3;
            if (searchPicker != null && searchPicker == __instance)
            {
                if (flipped) __instance.SelectMap(0);
                return !flipped;
            }
            if (flippedPrefabs != null && !flipped && pending == null && current == __instance && dleksButton)
                SetFlipped(false);
            return !flipped;
        }
    }

    [HarmonyPatch(typeof(CreateOptionsPicker), nameof(CreateOptionsPicker.Awake))]
    class MenuMapPickerPatch
    {
        public static void Postfix(CreateOptionsPicker __instance)
        {
            Transform mapPickerTransform = __instance.transform.Find("MapPicker");
            var buttons = __instance.MapMenu ? __instance.MapMenu.MapButtons : null;
            if (!mapPickerTransform || buttons is not { Length: 5 }) return;
            foreach (var item in buttons) if (!item) return;
            var menu = mapPickerTransform.Find("Map Picker Menu");
            if (!menu || menu.Find("Dleks")) return;
            if (!menu.GetComponent<MapPickerMenu>()) return;

            MapFilterButton airshipIcon = buttons[3];
            MapFilterButton skeldIcon = buttons[0];

            Transform skeldMenuButton = menu.Find("Skeld");
            Transform polusMenuButton = menu.Find("Polus");
            Transform airshipMenuButton = menu.Find("Airship");
            Transform fungleMenuButton = menu.Find("Fungle");
            if (!skeldMenuButton || !polusMenuButton || !airshipMenuButton || !fungleMenuButton ||
                !airshipIcon.Icon || !skeldIcon.Icon) return;
            var sourceButton = airshipMenuButton.GetComponent<PassiveButton>();
            var image = skeldMenuButton.Find("Image");
            var backdrop = menu.Find("Backdrop");
            if (!sourceButton || sourceButton.OnClick?.m_PersistentCalls?.m_Calls is not { Count: > 0 } ||
                !backdrop || !image || !image.TryGetComponent<SpriteRenderer>(out var skeldImage) ||
                !airshipMenuButton.Find("Image")?.GetComponent<SpriteRenderer>() ||
                !airshipMenuButton.Find("selectedCheck")?.GetComponent<SpriteRenderer>()) return;
            var dleksIcon = Object.Instantiate(airshipIcon, airshipIcon.transform.parent);
            var dleksButtonRoot = Object.Instantiate(airshipMenuButton, airshipMenuButton.parent);

            // Set mapid for Dleks button
            PassiveButton dleksButton = dleksButtonRoot.GetComponent<PassiveButton>();
            dleksButton.OnClick.m_PersistentCalls.m_Calls._items[0].arguments.intArgument = (int)MapNames.Dleks;

            SpriteRenderer dleksImage = dleksButtonRoot.Find("Image").GetComponent<SpriteRenderer>();
            dleksImage.sprite = skeldImage.sprite;

            dleksIcon.name = "Dleks";
            dleksIcon.MapId = MapNames.Dleks;
            dleksIcon.Button = dleksButton;
            dleksIcon.ButtonCheck = dleksButtonRoot.Find("selectedCheck").GetComponent<SpriteRenderer>();
            dleksIcon.ButtonImage = dleksImage;
            dleksIcon.ButtonOutline = dleksImage.transform.parent.GetComponent<SpriteRenderer>();
            dleksIcon.Icon.sprite = skeldIcon.Icon.sprite;

            dleksButtonRoot.name = "Dleks";
            var position = dleksButtonRoot.position;
            position.y = 2f * position.y - polusMenuButton.position.y;
            dleksButtonRoot.position = airshipMenuButton.position;
            airshipMenuButton.position = position;
            var funglePosition = fungleMenuButton.position;
            funglePosition.y = position.y - 0.6f;
            fungleMenuButton.position = funglePosition;

            var expanded = new MapFilterButton[6];
            for (int i = 0; i < buttons.Length; i++) expanded[i] = buttons[i];
            expanded[5] = dleksIcon;
            __instance.MapMenu.MapButtons = expanded;
            for (int i = 0; i < expanded.Length; ++i)
            {
                int slot = MapArea.IconSlot(i);
                expanded[i].transform.SetLocalX(-1f + 0.34f * slot);
            }

            if (__instance.mode == SettingsMode.Host)
            {
                menu.localPosition = new Vector3(menu.localPosition.x, 0.85f, menu.localPosition.z);

                mapPickerTransform.localScale = new Vector3(0.86f, 0.85f, 1f);
                mapPickerTransform.localPosition += new Vector3(0.05f, 0.03f, 0f);
            }

            dleksIcon.SetFlipped(true);
            backdrop.localScale *= 5;
        }
    }
}
