using AmongUs.Data;
using System;
using TMPro;
using UnityEngine;

namespace HoryTweaks;

// Favorite color and outfit presets follow https://github.com/D1GQ/BetterAmongUs
[HarmonyPatch]
internal static class FavoriteColor
{
    private const float HoldTime = 0.5f;
    // Set while the host recolors the whole lobby on purpose.
    internal static bool Paused;
    private static SpriteRenderer mark;
    private static int pressed = -1;
    private static float pressedFor;
    private static bool held;

    private static int Id => Main.FavoriteColor.Value;
    private static bool IsSet => Id >= 0 && Id < Palette.PlayerColors.Length;

    private static bool Wears(PlayerControl player)
    {
        var data = player ? player.Data : null;
        return data && !data.Disconnected && data.DefaultOutfit?.ColorId == Id;
    }

    // Joining already requests the saved color, so the favorite needs no request of its own.
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined)), HarmonyPrefix]
    private static void Join()
    {
        if (IsSet) DataManager.Player.Customization.Color = (byte)Id;
    }

    // The host answers a taken color with the next free one, so ask only while nobody wears it.
    private static void Claim(PlayerControl leaver = null)
    {
        var local = PlayerControl.LocalPlayer;
        if (Paused || !IsSet || HiddenColors.Worn >= 0 || !Utils.IsLobby || !local || !local.Data) return;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != leaver && Wears(player)) return;
        local.CmdCheckColor((byte)Id);
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft)), HarmonyPrefix]
    private static void Leaving([HarmonyArgument(0)] InnerNet.ClientData client, out bool __state) =>
        __state = client != null && Wears(client.Character);

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft)), HarmonyPostfix]
    private static void Left([HarmonyArgument(0)] InnerNet.ClientData client, bool __state)
    {
        if (__state) Claim(client.Character);
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetColor)), HarmonyPrefix]
    private static void Recoloring(PlayerControl __instance, int bodyColor, out bool __state) =>
        __state = IsSet && bodyColor != Id && Utils.IsLobby && !__instance.AmOwner && Wears(__instance);

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetColor)), HarmonyPostfix]
    private static void Recolored(bool __state)
    {
        if (__state) Claim();
    }

    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.ClickEquip)), HarmonyPrefix]
    private static bool Click(PlayerTab __instance)
    {
        if (held) return false;
        if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
        {
            // Equipping a palette color takes a hidden one off before the game asks for it.
            HiddenColors.TakeOff(__instance);
            return true;
        }
        int chip = Hovered(__instance);
        Toggle(__instance, chip >= 0 ? chip : __instance.currentColor);
        return false;
    }

    // Color chips click on release. Holding one marks it first, and Click then drops the release.
    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.Update)), HarmonyPostfix]
    private static void Hold(PlayerTab __instance)
    {
        if (Input.GetMouseButtonDown(0))
        {
            pressed = Hovered(__instance);
            pressedFor = 0f;
            held = false;
        }
        else if (!Input.GetMouseButton(0))
        {
            pressed = -1;
            if (!Input.GetMouseButtonUp(0)) held = false;
        }
        else if (pressed >= 0 && !held && (pressedFor += Time.deltaTime) >= HoldTime)
        {
            if (Hovered(__instance) == pressed)
            {
                held = true;
                Toggle(__instance, pressed);
            }
            pressed = -1;
        }
    }

    private static int Hovered(PlayerTab tab)
    {
        var camera = Camera.main;
        if (!camera) return -1;
        Vector2 pointer = camera.ScreenToWorldPoint(Input.mousePosition);
        for (int i = 0; i < tab.ColorChips.Count; i++)
            if (tab.ColorChips[i].TryGetComponent<BoxCollider2D>(out var hitbox) && hitbox.OverlapPoint(pointer)) return i;
        return -1;
    }

    private static void Toggle(PlayerTab tab, int color)
    {
        Main.FavoriteColor.Value = Id == color ? -1 : color;
        ShowMark(tab);
        Claim();
    }

    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.OnEnable)), HarmonyPostfix]
    private static void ShowMark(PlayerTab __instance)
    {
        if (mark) Object.Destroy(mark.gameObject);
        mark = null;
        if (Id < 0 || Id >= __instance.ColorChips.Count) return;
        var chip = __instance.ColorChips[Id];
        var check = chip.PlayerEquippedForeground.transform.Find("CheckMark");
        if (!check) return;
        // Same spot as the game's own check, one step closer to the camera.
        var copy = Object.Instantiate(check, chip.transform);
        copy.name = "HT.Favorite";
        copy.position = check.position + Vector3.back;
        copy.localScale = Vector3.Scale(check.localScale, check.parent.localScale);
        mark = copy.GetComponent<SpriteRenderer>();
        mark.color = Color.yellow;
    }
}

[HarmonyPatch]
internal static class OutfitPresets
{
    private const int Columns = 3;
    private static readonly Color Selected = Color.yellow;
    private static readonly PoolablePlayer[] Previews = new PoolablePlayer[Main.OutfitSlots];
    private static readonly ButtonRolloverHandler[] Frames = new ButtonRolloverHandler[Main.OutfitSlots];
    private static Transform panel;

    private static int Slot
    {
        get => Math.Clamp(Main.OutfitSlot.Value, 0, Main.OutfitSlots - 1);
        set => Main.OutfitSlot.Value = value;
    }

    internal static Outfit Current
    {
        get
        {
            var worn = DataManager.Player.Customization;
            return new(worn.Hat, worn.Skin, worn.Visor, worn.Pet, worn.NamePlate);
        }
    }

    // The selected slot always mirrors what the player wears.
    private static void Store()
    {
        string worn = Current.ToString();
        if (Main.Outfits[Slot].Value != worn) Main.Outfits[Slot].Value = worn;
    }

    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.OnEnable)), HarmonyPostfix]
    private static void Open(PlayerTab __instance)
    {
        Store();
        if (!panel) Build(__instance);
        if (!panel) return;
        Fit(__instance);
        for (int i = 0; i < Main.OutfitSlots; i++) Render(i);
    }

    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.ClickEquip)), HarmonyPostfix]
    private static void Recolor(bool __runOriginal)
    {
        if (!__runOriginal || !panel) return;
        for (int i = 0; i < Main.OutfitSlots; i++) Render(i);
    }

    private static void Build(PlayerTab tab)
    {
        var menu = PlayerCustomizationMenu.Instance;
        var template = menu ? menu.equipButton : null;
        var heading = tab.transform.Find("Text");
        if (!template || !heading || !tab.PlayerPreview) return;

        panel = new GameObject("HT.OutfitPresets") { layer = tab.gameObject.layer }.transform;
        panel.SetParent(tab.transform, false);
        var title = Object.Instantiate(heading, panel);
        title.gameObject.DestroyTranslator();
        title.localPosition = new Vector3(0.62f, heading.localPosition.y, heading.localPosition.z);
        title.GetComponent<TextMeshPro>().text = Translator.Get("outfitPresets");

        for (int i = 0; i < Main.OutfitSlots; i++)
        {
            int slot = i;
            var button = Object.Instantiate(template, panel);
            button.name = $"Preset{slot + 1}";
            button.SetActive(true);
            button.transform.localScale = Vector3.one;
            button.transform.localPosition = new Vector3((slot % Columns - 1) * 1.2f, 1.12f - slot / Columns * 1.6f, -2f);

            var frame = button.transform.Find("Background").GetComponent<SpriteRenderer>();
            frame.size = new Vector2(1.1f, 1.5f);
            var hitbox = button.GetComponent<BoxCollider2D>();
            hitbox.offset = Vector2.zero;
            hitbox.size = frame.size;
            Frames[slot] = button.GetComponent<ButtonRolloverHandler>();

            var label = button.GetComponentInChildren<TextMeshPro>();
            label.DestroyTranslator();
            label.text = $"{slot + 1}";
            label.transform.localPosition = new Vector3(0f, -0.55f, -4f);

            var preview = Previews[slot] = Object.Instantiate(tab.PlayerPreview, button.transform);
            preview.name = "Preview";
            preview.transform.localPosition = new Vector3(0f, 0.05f, -1f);
            preview.transform.localScale = Vector3.one * 0.42f;

            var click = button.GetComponent<PassiveButton>();
            click.OnClick = new();
            click.OnClick.AddListener((Action)(() => Wear(slot, tab)));
        }
    }

    // Center the panel in the gap between the color grid and the player preview at any aspect ratio.
    private static void Fit(PlayerTab tab)
    {
        const float grid = 1.2f, preview = 1.15f, width = 3.7f;
        var player = PlayerCustomizationMenu.Instance.PreviewArea;
        // Both sides anchor to the screen edges after this tab is enabled. Settle them before measuring.
        foreach (var anchor in new[] { tab.GetComponent<AspectPosition>(), player.GetComponentInParent<AspectPosition>() })
            if (anchor) anchor.AdjustPosition();
        float gap = player.transform.position.x - preview - (tab.transform.position.x + grid);
        float scale = Mathf.Clamp(gap / width, 0.3f, 1f);
        panel.localScale = new Vector3(scale, scale, 1f);
        panel.localPosition = new Vector3(grid + gap / 2f, 0f, 0f);
    }

    private static void Render(int slot)
    {
        var frame = Frames[slot];
        frame.OutColor = slot == Slot ? Selected : Color.white;
        frame.DoMouseOut();
        var outfit = Known(Outfit.Parse(Main.Outfits[slot].Value));
        Previews[slot].UpdateFromPlayerOutfit(new NetworkedPlayerInfo.PlayerOutfit
        {
            ColorId = DataManager.Player.Customization.Color,
            HatId = outfit.Hat,
            SkinId = outfit.Skin,
            VisorId = outfit.Visor,
            PetId = outfit.Pet,
            NamePlateId = outfit.Plate
        }, PlayerMaterial.MaskType.None, false, true);
        Previews[slot].ToggleName(false);
    }

    private static void Wear(int slot, PlayerTab tab)
    {
        if (slot == Slot) return;
        Store();
        int previous = Slot;
        Slot = slot;
        var worn = Current;
        var next = Known(Outfit.Parse(Main.Outfits[slot].Value));
        var saved = DataManager.Player.Customization;
        var player = PlayerControl.LocalPlayer;
        // Send only what changed. The vanilla tabs save and broadcast each item the same way.
        if (next.Hat != worn.Hat) { saved.Hat = next.Hat; if (player) player.RpcSetHat(next.Hat); }
        if (next.Skin != worn.Skin) { saved.Skin = next.Skin; if (player) player.RpcSetSkin(next.Skin); }
        if (next.Visor != worn.Visor) { saved.Visor = next.Visor; if (player) player.RpcSetVisor(next.Visor); }
        if (next.Pet != worn.Pet) { saved.Pet = next.Pet; if (player) player.RpcSetPet(next.Pet); }
        if (next.Plate != worn.Plate) { saved.NamePlate = next.Plate; if (player) player.RpcSetNamePlate(next.Plate); }

        if (player) tab.PlayerPreview.UpdateFromLocalPlayer(PlayerMaterial.MaskType.None);
        else tab.PlayerPreview.UpdateFromDataManager(PlayerMaterial.MaskType.None);
        Render(previous);
        Render(slot);
    }

    // A slot may name an item that no longer exists. Items the account does not own are kept and worn.
    private static Outfit Known(Outfit outfit)
    {
        var items = HatManager.Instance;
        string Keep(CosmeticData item, string id, string empty) => item && item.ProductId == id ? id : empty;
        return new(Keep(items.GetHatById(outfit.Hat), outfit.Hat, HatData.EmptyId),
            Keep(items.GetSkinById(outfit.Skin), outfit.Skin, SkinData.EmptyId),
            Keep(items.GetVisorById(outfit.Visor), outfit.Visor, VisorData.EmptyId),
            Keep(items.GetPetById(outfit.Pet), outfit.Pet, PetData.EmptyId),
            Keep(items.GetNamePlateById(outfit.Plate), outfit.Plate, NamePlateData.EmptyId));
    }
}

// When the account inventory reloads, such as after a match, the game empties every slot holding an item the
// account does not own. What the player put on stays on until they take it off.
[HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CheckEquipped))]
internal static class KeepEquippedCosmetics
{
    private static void Prefix(out Outfit __state) => __state = OutfitPresets.Current;

    private static void Postfix(Outfit __state)
    {
        if (__state == null || __state == OutfitPresets.Current) return;
        var saved = DataManager.Player.Customization;
        (saved.Hat, saved.Skin, saved.Visor) = (__state.Hat, __state.Skin, __state.Visor);
        (saved.Pet, saved.NamePlate) = (__state.Pet, __state.Plate);
        DataManager.Player.Save();
    }
}
