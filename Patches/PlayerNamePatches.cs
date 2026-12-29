using AmongUs.Data;
using AmongUs.Data.Player;

namespace HoryTweaks;

// The game's save keeps a name every server accepts. The longer one lives in the mod's own config.
[HarmonyPatch]
internal static class PlayerNamePatches
{
    private static bool TryGetExtended(string saved, out string name)
    {
        name = Main.ExtendedName.Value;
        return Main.ExtendedNames.Value && PlayerName.Valid(name, true) && PlayerName.Standardize(name) == saved;
    }

    // Official servers check the name during the connection, before any lobby exists.
    private static bool ServerAcceptsExtended()
    {
        var client = AmongUsClient.Instance;
        if (!client) return false;
        if (!Utils.OfficialRegion) return true;
        return client.NetworkMode == NetworkModes.FreePlay ||
            client.NetworkMode == NetworkModes.LocalGame && client.GameState != InnerNet.InnerNetClient.GameStates.NotJoined;
    }

    internal static void Toggled()
    {
        if (Main.ExtendedNames.Value) Utils.ShowPopup(Translator.Get("extendedNamesWarning"));
    }

    [HarmonyPatch(typeof(PlayerCustomizationData), nameof(PlayerCustomizationData.Name), MethodType.Getter), HarmonyPostfix]
    private static void Read(ref string __result)
    {
        if (TryGetExtended(__result, out string name) && ServerAcceptsExtended()) __result = name;
    }

    [HarmonyPatch(typeof(PlayerCustomizationData), nameof(PlayerCustomizationData.Name), MethodType.Setter), HarmonyPrefix]
    private static void Save(ref string value)
    {
        if (!Main.ExtendedNames.Value || !PlayerName.Valid(value, true)) return;
        bool standard = PlayerName.Valid(value, false);
        Main.ExtendedName.Value = standard ? "" : value;
        if (!standard) value = PlayerName.Standardize(value);
    }

    [HarmonyPatch(typeof(NameTextBehaviour), nameof(NameTextBehaviour.IsValidName)), HarmonyPrefix]
    private static bool Validate(ref string text, ref bool __result)
    {
        if (!Main.ExtendedNames.Value || string.IsNullOrWhiteSpace(text)) return true;
        if (!PlayerName.Valid(text, true)) return __result = false;
        // Keep the game's word filter on what remains without the symbols.
        if (!PlayerName.Valid(text, false)) text = PlayerName.Standardize(text, PlayerName.ExtendedLimit);
        return true;
    }

    // Patching IsCharAllowed would cut every char to one byte. Extend the shared symbol set while a name is typed.
    private static readonly List<char> Borrowed = [];

    [HarmonyPatch(typeof(TextBoxTMP), nameof(TextBoxTMP.SetText)), HarmonyPrefix]
    private static void LendSymbols(TextBoxTMP __instance, string input)
    {
        if (!Main.ExtendedNames.Value || string.IsNullOrEmpty(input)) return;
        var editor = NameTextBehaviour.Instance;
        bool naming = editor && editor.nameSource == __instance ||
            ChatCommand.ArgumentOf("/name", input) != null && CommandHelper.IsChatTextArea(__instance);
        if (!naming) return;
        foreach (char c in input)
            if (PlayerName.Allowed(c, true) && TextBoxTMP.SymbolChars.Add(c)) Borrowed.Add(c);
    }

    [HarmonyPatch(typeof(TextBoxTMP), nameof(TextBoxTMP.SetText)), HarmonyPostfix]
    private static void ReturnSymbols()
    {
        if (Borrowed.Count == 0) return;
        foreach (char c in Borrowed) TextBoxTMP.SymbolChars.Remove(c);
        Borrowed.Clear();
    }

    [HarmonyPatch(typeof(EditName), nameof(EditName.OnEnable)), HarmonyPostfix]
    private static void OpenEditor(EditName __instance) => Configure(__instance.nameText);

    [HarmonyPatch(typeof(NameTextBehaviour), nameof(NameTextBehaviour.Start)), HarmonyPostfix]
    private static void Configure(NameTextBehaviour __instance)
    {
        var box = __instance ? __instance.nameSource : null;
        if (!box) return;
        bool extended = Main.ExtendedNames.Value;
        box.characterLimit = extended ? PlayerName.ExtendedLimit : PlayerName.GameLimit;
        box.AllowSymbols = extended;
        if (TryGetExtended(DataManager.Player.Customization.name, out string name)) box.SetText(name);
    }

    [HarmonyPatch(typeof(AccountTab), nameof(AccountTab.UpdateNameDisplay)), HarmonyPostfix]
    private static void ShowInAccount(AccountTab __instance)
    {
        if (__instance.userName && TryGetExtended(DataManager.Player.Customization.name, out string name)) __instance.userName.text = name;
    }

    // Only the host runs CheckName. Rich text in a requested name would reach every client.
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckName)), HarmonyPrefix]
    private static void Sanitize(ref string playerName)
    {
        string clean = PlayerName.WithoutTags(playerName);
        if (clean != playerName) playerName = string.IsNullOrWhiteSpace(clean) ? PlayerName.Fallback : clean;
    }
}
