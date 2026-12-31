using AmongUs.AnimationTestScene;
using AmongUs.Data;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HoryTweaks;

// A panel over the game's animation test scene. It sets a name and two characters that exist only there:
// "you", which every page shows, and the other one, who kills you or gets killed by you.
[HarmonyPatch]
internal static partial class AnimationStudio
{
    private const int NameLimit = 20;
    private static readonly Color PanelColor = new(0.07f, 0.07f, 0.09f, 0.98f);
    private static readonly Color ButtonColor = new(0.22f, 0.22f, 0.26f, 1f);
    private static readonly Color Accent = new(0f, 0.55f, 0.85f, 1f);

    private static AnimationTestScene scene;
    private static GameObject panel;
    private static TextMeshProUGUI nameText;
    private static bool typing;
    private static readonly List<Action> refresh = new();

    private static string Name => Main.AnimationName.Value.Length > 0 ? Main.AnimationName.Value : DataManager.Player.Customization.Name;

    // One of the two characters. A color of -1 or an empty outfit follows what the player wears.
    private sealed record Character(string Label, BepInEx.Configuration.ConfigEntry<int> Color, BepInEx.Configuration.ConfigEntry<string> Saved)
    {
        internal int ColorId => Color.Value >= 0 ? Color.Value
            : HiddenColors.Worn >= 0 ? HiddenColors.Worn : DataManager.Player.Customization.Color;
        internal Outfit Outfit => Saved.Value.Length > 0 ? Outfit.Parse(Saved.Value) : OutfitPresets.Current;
    }

    private static Character You => new("studioYou", Main.AnimationColor, Main.AnimationOutfit);
    private static Character Other => new("studioOther", Main.AnimationOtherColor, Main.AnimationOtherOutfit);

    [HarmonyPatch(typeof(AnimationTestScene), nameof(AnimationTestScene.Awake)), HarmonyPostfix]
    private static void Opened(AnimationTestScene __instance)
    {
        scene = __instance;
        typing = armed = recording = false;
        Apply();
        try { Build(); }
        catch (Exception error) { Logger.Exception(error, "AnimationStudio"); }
    }

    // The scene draws "you" from its own cosmetic data, which starts as a copy of the profile.
    private static void Apply()
    {
        var data = scene ? scene.CosmeticData : null;
        if (data == null) return;
        var outfit = You.Outfit;
        data.name = Name;
        data.SetColor((byte)You.ColorId);
        data.SetHat(outfit.Hat);
        data.SetSkin(outfit.Skin);
        data.SetVisor(outfit.Visor);
        data.SetPet(outfit.Pet);
    }

    private static void Changed()
    {
        Apply();
        foreach (var action in refresh) action();
        // Pages build their characters when shown.
        var page = scene && scene.currentTab ? scene.currentTab.Page : null;
        if (!page) return;
        page.OnHide();
        page.OnShow();
    }

    // Every kill animation passes through here, the long variant included. The scene fills both roles with "you".
    [HarmonyPatch(typeof(OverlayKillAnimation), nameof(OverlayKillAnimation.Initialize)), HarmonyPrefix]
    private static void Cast([HarmonyArgument(0)] KillOverlayInitData initData)
    {
        if (!scene || initData == null) return;
        var other = Other;
        var outfit = other.Outfit;
        var them = new NetworkedPlayerInfo.PlayerOutfit
        {
            PlayerName = Translator.Get("studioOther"),
            ColorId = other.ColorId,
            HatId = outfit.Hat,
            SkinId = outfit.Skin,
            VisorId = outfit.Visor,
            PetId = outfit.Pet,
            NamePlateId = outfit.Plate
        };
        if (Main.AnimationKiller.Value) initData.victimOutfit = them;
        else initData.killerOutfit = them;
    }

    private static void Build()
    {
        refresh.Clear();
        var interior = scene.canvas.transform.Find("Interior");
        if (!interior) return;
        var font = interior.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
        var ui = new Ui(font);

        tab = ui.Button(interior, "Studio", new(290f, 325f), new(105f, 55f), () =>
        {
            // While armed, the button cancels the recording.
            if (armed) (armed, tab.text) = (false, "Studio");
            else Show(!panel.activeSelf);
        }, Accent);

        var root = ui.Box(interior, "HT.Studio", new(0f, -20f), new(800f, 540f), PanelColor);
        panel = root.gameObject;
        ui.Text(root, "HoryTweaks Studio", new(0f, 240f), new(400f, 40f), 28f);
        ui.Button(root, "X", new(370f, 240f), new(40f, 40f), () => Show(false), ButtonColor);

        ui.Text(root, Translator.Get("studioName"), new(-270f, 190f), new(200f, 36f), 20f);
        nameText = ui.Button(root, "", new(30f, 190f), new(360f, 36f), () => Type(!typing), ButtonColor);
        refresh.Add(() => nameText.text = typing ? $"{Main.AnimationName.Value}_" : Name);

        Column(ui, root, You, -200f);
        Column(ui, root, Other, 200f);

        var role = ui.Button(root, "", new(0f, -150f), new(360f, 36f), () =>
        {
            Main.AnimationKiller.Value = !Main.AnimationKiller.Value;
            Changed();
        }, Accent);
        refresh.Add(() => role.text = Translator.Get(Main.AnimationKiller.Value ? "studioKiller" : "studioVictim"));

        ExportRow(ui, root);

        foreach (var action in refresh) action();
        panel.SetActive(false);
    }

    private static void Column(Ui ui, Transform root, Character who, float x)
    {
        ui.Text(root, Translator.Get(who.Label), new(x, 145f), new(300f, 36f), 24f);
        Row(ui, root, x, 105f, "studioColor", () => ColorName((byte)who.ColorId), step => StepColor(who, step));
        var items = HatManager.Instance;
        Row(ui, root, x, 63f, "studioHat", () => ItemName(who.Outfit.Hat, HatData.EmptyId),
            step => StepItem(who, step, items.allHats.Select(item => item.ProductId), HatData.EmptyId, o => o.Hat, (o, id) => o with { Hat = id }));
        Row(ui, root, x, 21f, "studioSkin", () => ItemName(who.Outfit.Skin, SkinData.EmptyId),
            step => StepItem(who, step, items.allSkins.Select(item => item.ProductId), SkinData.EmptyId, o => o.Skin, (o, id) => o with { Skin = id }));
        Row(ui, root, x, -21f, "studioVisor", () => ItemName(who.Outfit.Visor, VisorData.EmptyId),
            step => StepItem(who, step, items.allVisors.Select(item => item.ProductId), VisorData.EmptyId, o => o.Visor, (o, id) => o with { Visor = id }));
        Row(ui, root, x, -63f, "studioPet", () => ItemName(who.Outfit.Pet, PetData.EmptyId),
            step => StepItem(who, step, items.allPets.Select(item => item.ProductId), PetData.EmptyId, o => o.Pet, (o, id) => o with { Pet = id }));
        ui.Button(root, Translator.Get("studioWorn"), new(x, -105f), new(300f, 34f), () =>
        {
            who.Color.Value = -1;
            who.Saved.Value = "";
            Changed();
        }, ButtonColor);
    }

    private static void Row(Ui ui, Transform root, float x, float y, string label, Func<string> value, Action<int> step)
    {
        // Shift jumps ten at a time: there are hundreds of hats.
        void Move(int direction) =>
            step(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? direction * 10 : direction);
        ui.Button(root, "<", new(x - 165f, y), new(40f, 36f), () => Move(-1), ButtonColor);
        var text = ui.Text(root, "", new(x, y), new(280f, 36f), 18f);
        ui.Button(root, ">", new(x + 165f, y), new(40f, 36f), () => Move(1), ButtonColor);
        refresh.Add(() => text.text = $"{Translator.Get(label)}: {value()}");
    }

    private static void StepColor(Character who, int step)
    {
        byte[] ids = [.. Enumerable.Range(0, PlayerColor.Names.Length).Select(i => (byte)i), PlayerColor.NoColor];
        int at = Math.Max(0, Array.IndexOf(ids, (byte)who.ColorId));
        who.Color.Value = ids[((at + step) % ids.Length + ids.Length) % ids.Length];
        Changed();
    }

    private static void StepItem(Character who, int step, IEnumerable<string> all, string empty,
        Func<Outfit, string> read, Func<Outfit, string, Outfit> write)
    {
        var ids = new List<string> { empty };
        ids.AddRange(all.Where(id => id != empty));
        var outfit = who.Outfit;
        // A profile that never wore an item has it blank; every saved part needs an id.
        outfit = new(Filled(outfit.Hat, HatData.EmptyId), Filled(outfit.Skin, SkinData.EmptyId),
            Filled(outfit.Visor, VisorData.EmptyId), Filled(outfit.Pet, PetData.EmptyId), Filled(outfit.Plate, NamePlateData.EmptyId));
        int at = Math.Max(0, ids.IndexOf(read(outfit)));
        who.Saved.Value = write(outfit, ids[((at + step) % ids.Count + ids.Count) % ids.Count]).ToString();
        Changed();
    }

    private static string Filled(string id, string empty) => string.IsNullOrEmpty(id) ? empty : id;

    private static string ItemName(string id, string empty)
    {
        if (string.IsNullOrEmpty(id) || id == empty) return Translator.Get("studioNone");
        int underscore = id.IndexOf('_');
        return id[(underscore + 1)..].Replace('_', ' ');
    }

    private static string ColorName(byte id) =>
        id < Palette.ColorNames.Length && TranslationController.InstanceExists
            ? TranslationController.Instance.GetString(Palette.ColorNames[id]) : HiddenColors.Name(id);

    private static void Show(bool visible)
    {
        if (!visible) Type(false);
        panel.SetActive(visible);
        if (!visible) return;
        panel.transform.SetAsLastSibling();
        foreach (var action in refresh) action();
    }

    private static void Type(bool on)
    {
        if (typing == on) return;
        typing = on;
        if (on) refresh.ForEach(action => action());
        else Changed();
    }

    [HarmonyPatch(typeof(AnimationTestScene), nameof(AnimationTestScene.Update)), HarmonyPostfix]
    private static void Frame(AnimationTestScene __instance)
    {
        if (__instance != scene || !status) return;
        Watch(__instance);
        if (!typing) return;
        string typed = Input.inputString;
        if (string.IsNullOrEmpty(typed)) return;
        string value = Main.AnimationName.Value;
        // Typed text arrives as a string, so names in any script stay whole.
        foreach (var letter in typed)
        {
            if (letter is '\n' or '\r')
            {
                Type(false);
                return;
            }
            if (letter == '\b') value = value.Length > 0 ? value[..^1] : value;
            else if (!char.IsControl(letter) && letter is not ('<' or '>') && value.Length < NameLimit) value += letter;
        }
        Main.AnimationName.Value = value;
        nameText.text = $"{value}_";
    }

    // Plain uGUI pieces, the toolkit this scene is built with.
    private sealed class Ui(TMP_FontAsset font)
    {
        internal Transform Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.AddComponent<Image>().color = color;
            return rect;
        }

        internal TextMeshProUGUI Text(Transform parent, string value, Vector2 position, Vector2 size, float points)
        {
            var go = new GameObject("Text") { layer = parent.gameObject.layer };
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.AddComponent<TextMeshProUGUI>();
            if (font) text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSize = points;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        internal TextMeshProUGUI Button(Transform parent, string label, Vector2 position, Vector2 size, Action click, Color color)
        {
            var box = Box(parent, label, position, size, color);
            box.gameObject.AddComponent<Button>().onClick.AddListener(click);
            return Text(box, label, Vector2.zero, size, 19f);
        }
    }
}
