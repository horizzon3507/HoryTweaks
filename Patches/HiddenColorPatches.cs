using AmongUs.Data;
using UnityEngine;

namespace HoryTweaks;

// Fortegreen and "no color" have no entry in the palette, so the game leaves such a crewmate unpainted. The
// color tab offers both. The choice is kept by HT, never in the game's save, and only a host can wear it.
[HarmonyPatch]
internal static class HiddenColors
{
    private static readonly byte[] Ids = [(byte)Main.ColorToString.Fortegreen, PlayerColor.NoColor];
    private static readonly ColorChip[] Chips = new ColorChip[2];

    internal static int Worn => Main.WornColor.Value;

    internal static void TakeOff(PlayerTab tab)
    {
        if (Worn < 0) return;
        Main.WornColor.Value = -1;
        Mark(tab);
    }

    [HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.OnEnable)), HarmonyPostfix]
    private static void Offer(PlayerTab __instance)
    {
        var chips = __instance.ColorChips;
        if (chips == null || chips.Count < 2 || !__instance.ColorTabPrefab) return;
        int columns = 1;
        while (columns < chips.Count && Mathf.Approximately(chips[columns].transform.localPosition.y, chips[0].transform.localPosition.y))
            columns++;
        if (columns >= chips.Count) return;
        float rowHeight = chips[0].transform.localPosition.y - chips[columns].transform.localPosition.y;

        for (int i = 0; i < Ids.Length; i++)
        {
            if (Chips[i]) Object.Destroy(Chips[i].gameObject);
            int slot = chips.Count + i;
            byte id = Ids[i];
            var chip = Chips[i] = Object.Instantiate(__instance.ColorTabPrefab, chips[0].transform.parent);
            chip.name = $"HT.Color{id}";
            var column = chips[slot % columns].transform.localPosition;
            chip.transform.localPosition = new Vector3(column.x, chips[0].transform.localPosition.y - slot / columns * rowHeight, column.z);
            chip.Inner.SpriteColor = id == PlayerColor.NoColor ? Palette.DisabledGrey : Utils.BodyColor(id);
            chip.InUseForeground.SetActive(false);
            chip.Button.OnClick = new();
            chip.Button.OnClick.AddListener((System.Action)(() => Wear(__instance, id)));
        }
        Mark(__instance);
    }

    private static void Mark(PlayerTab tab)
    {
        if (!tab) return;
        for (int i = 0; i < Ids.Length; i++)
            if (Chips[i]) Chips[i].PlayerEquippedForeground.SetActive(Worn == Ids[i]);
        var chips = tab.ColorChips;
        for (int i = 0; i < chips.Count; i++)
            chips[i].PlayerEquippedForeground.SetActive(Worn < 0 && i == DataManager.Player.Customization.Color);
    }

    private static void Wear(PlayerTab tab, byte id)
    {
        Main.WornColor.Value = id;
        Mark(tab);
        var client = AmongUsClient.Instance;
        var player = PlayerControl.LocalPlayer;
        if (client && client.AmConnected && client.AmHost && player && HostModRegistration.Allows(client)) player.RpcSetColor(id);
        else Logger.SendInGame(Translator.Get("hiddenColorHost", Name(id)));
        MenuTheme.Apply();
    }

    internal static string Name(byte id) =>
        id == PlayerColor.NoColor ? Translator.Get("noColor") : ((Main.ColorToString)id).ToString();

    // The host's game would swap a color outside the palette for the next free one.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckColor)), HarmonyPrefix]
    private static bool Keep(PlayerControl __instance)
    {
        var client = AmongUsClient.Instance;
        if (Worn < 0 || !__instance.AmOwner || !client.AmHost || !HostModRegistration.Allows(client)) return true;
        __instance.RpcSetColor((byte)Worn);
        return false;
    }
}
