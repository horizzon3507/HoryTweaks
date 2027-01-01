using AmongUs.AnimationTestScene;
using AmongUs.Data;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HoryTweaks;

// The native inspector stays in place. Only its page's content changes when Studio is selected.
[HarmonyPatch]
internal static partial class AnimationStudio
{
    private enum Field { None, Name, OtherName, Search }
    private enum Mode { Player, Kill, Eject, Meeting, Pets }

    private const int NameLimit = 20;
    private static readonly Color PanelColor = new(0.07f, 0.07f, 0.09f, 1f);
    private static readonly Color BoxColor = new(0.12f, 0.12f, 0.15f, 1f);
    private static readonly Color ButtonColor = new(0.22f, 0.22f, 0.26f, 1f);
    private static readonly Color Accent = new(0.03f, 0.41f, 0.66f, 1f);

    private static AnimationTestScene scene;
    internal static bool InScene => scene;
    private static AbstractAnimationTestScenePage current;
    private static Mode mode;
    private static bool Live => mode is Mode.Player or Mode.Pets;
    private static bool classic;
    private static readonly Dictionary<Mode, TextMeshProUGUI> switches = new();
    private static readonly HashSet<Mode> enabled = new();
    private static GameObject original;
    private static GameObject panel;
    private static Field typing;
    private static readonly List<Action> refresh = new();

    private static string Name => Main.AnimationName.Value.Length > 0 ? Main.AnimationName.Value : DataManager.Player.Customization.Name;
    private static string OtherName => Main.AnimationOtherName.Value.Length > 0 ? Main.AnimationOtherName.Value : Translator.Get("studioOther");

    // One of the two characters. A color of -1 or an empty outfit follows what the player wears.
    private sealed record Character(string Label, BepInEx.Configuration.ConfigEntry<int> Color, BepInEx.Configuration.ConfigEntry<string> Saved)
    {
        internal int ColorId => Color.Value >= 0 && Color.Value < Palette.PlayerColors.Length
            ? Color.Value : DataManager.Player.Customization.Color;
        internal Outfit Outfit => Saved.Value.Length > 0 ? Outfit.Parse(Saved.Value) : OutfitPresets.Current;

        internal NetworkedPlayerInfo.PlayerOutfit Worn()
        {
            var outfit = Outfit;
            return new()
            {
                PlayerName = Label == "studioYou" ? Name : OtherName,
                ColorId = ColorId,
                HatId = outfit.Hat,
                SkinId = outfit.Skin,
                VisorId = outfit.Visor,
                PetId = outfit.Pet,
                NamePlateId = outfit.Plate
            };
        }

        internal NetworkedPlayerInfo.PlayerOutfit Bare() => new()
        {
            PlayerName = "",
            ColorId = ColorId,
            HatId = HatData.EmptyId,
            SkinId = SkinData.EmptyId,
            VisorId = VisorData.EmptyId,
            PetId = PetData.EmptyId,
            NamePlateId = NamePlateData.EmptyId
        };

        // A profile that never wore an item has it blank; every saved part needs an id.
        internal Outfit Complete()
        {
            var outfit = Outfit;
            return new(Filled(outfit.Hat, HatData.EmptyId), Filled(outfit.Skin, SkinData.EmptyId),
                Filled(outfit.Visor, VisorData.EmptyId), Filled(outfit.Pet, PetData.EmptyId), Filled(outfit.Plate, NamePlateData.EmptyId));
        }
    }

    private static Character You => new("studioYou", Main.AnimationColor, Main.AnimationOutfit);
    private static Character Other => new("studioOther", Main.AnimationOtherColor, Main.AnimationOtherOutfit);

    private static string Filled(string id, string empty) => string.IsNullOrEmpty(id) ? empty : id;

    private static string ColorName(byte id) =>
        id < Palette.ColorNames.Length && TranslationController.InstanceExists
            ? TranslationController.Instance.GetString(Palette.ColorNames[id]) : id.ToString();

    [HarmonyPatch(typeof(AnimationTestScene), nameof(AnimationTestScene.Awake)), HarmonyPostfix]
    private static void Opened(AnimationTestScene __instance)
    {
        scene = __instance;
        current = null;
        panel = original = null;
        typing = Field.None;
        switches.Clear();
        enabled.Clear();
        Array.Clear(catalog);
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
        if (HatManager.Instance) data.nameplate = HatManager.Instance.GetNamePlateById(outfit.Plate);
    }

    private static void Changed()
    {
        ReleaseView();
        Apply();
        if (Live && current)
        {
            current.OnHide();
            current.OnShow();
        }
        Redraw();
    }

    private static void Redraw()
    {
        foreach (var action in refresh) action();
    }

    [HarmonyPatch(typeof(OverlayKillAnimation), nameof(OverlayKillAnimation.Initialize)), HarmonyPrefix]
    private static void Cast([HarmonyArgument(0)] KillOverlayInitData initData)
    {
        if (!scene || !playing || mode != Mode.Kill || initData == null) return;
        initData.killerOutfit = (Main.AnimationKiller.Value ? You : Other).Worn();
        initData.victimOutfit = (Main.AnimationKiller.Value ? Other : You).Worn();
        initData.killerBodyType = initData.victimBodyType = classic ? PlayerBodyTypes.Classic : PlayerBodyTypes.Normal;
    }

    [HarmonyPatch(typeof(AprilFoolsMode), nameof(AprilFoolsMode.ShouldClassicMode)), HarmonyPostfix]
    private static void Classic(ref bool __result)
    {
        if (scene && playing && mode == Mode.Meeting) __result = classic;
    }

    // The classic card holds both its old drawn title and the translated one, on top of each other.
    [HarmonyPatch(typeof(CheckClassicText), nameof(CheckClassicText.OnEnable)), HarmonyPostfix]
    private static void OneTitle(CheckClassicText __instance)
    {
        if (!scene || !playing || mode != Mode.Meeting) return;
        foreach (var title in __instance.GetComponentsInChildren<TextMeshPro>()) title.gameObject.SetActive(false);
    }

    private static void SwitchPage(AbstractAnimationTestScenePage page)
    {
        ReleaseView();
        typing = Field.None;
        if (original) original.SetActive(true);
        if (panel) panel.SetActive(false);
        SetStage(false);
        current = page;
        original = null;
        if (!page) return;
        if (page.TryCast<AnimationTestSceneExitPage>() is { } exit)
        {
            if (!exit.exiting) exit.Exit();
            return;
        }
        if (!Enum.TryParse(page.name, out mode) || !switches.ContainsKey(mode)) return;
        original = page.transform.Find(Content(mode)).gameObject;
        if (enabled.Contains(mode)) Show(true);
    }

    private static void Show(bool visible)
    {
        if (!original || playing || recording) return;
        typing = Field.None;
        if (visible)
        {
            BuildPanel();
            enabled.Add(mode);
            Redraw();
        }
        else
        {
            enabled.Remove(mode);
            ReleaseView();
            if (panel) panel.SetActive(false);
        }
        SetStage(visible);
        original.SetActive(!visible);
        switches[mode].text = $"{mode} Studio: {(visible ? "ON" : "OFF")}";
    }

    private static void Type(Field field)
    {
        if (typing == field) return;
        bool named = typing is Field.Name or Field.OtherName;
        typing = field;
        if (named) Changed();
        else Redraw();
    }

    [HarmonyPatch(typeof(AnimationTestScene), nameof(AnimationTestScene.Update)), HarmonyPostfix]
    private static void Frame(AnimationTestScene __instance)
    {
        if (__instance != scene) return;
        var page = scene.currentTab ? scene.currentTab.Page : null;
        if (current != page)
        {
            if (playing) Stop(new OperationCanceledException());
            SwitchPage(page);
        }
        Watch(__instance);
        if (!panel || !panel.activeInHierarchy || playing || recording) return;
        if (Live) AttachView();
        FitThumbnails();
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0f && mode != Mode.Player) Turn(wheel < 0f ? 1 : -1);
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (typing != Field.None) Type(Field.None);
            else Show(false);
            return;
        }
        if (typing == Field.None) return;
        string typed = Input.inputString;
        if (string.IsNullOrEmpty(typed)) return;
        var field = typing == Field.Name ? Main.AnimationName : typing == Field.OtherName ? Main.AnimationOtherName : null;
        string value = field?.Value ?? search;
        // Typed text arrives as a string, so names in any script stay whole.
        foreach (var letter in typed)
        {
            if (letter is '\n' or '\r')
            {
                Type(Field.None);
                return;
            }
            if (letter == '\b' && value.Length > 0) value = value[..(value.Length - (char.IsSurrogatePair(value, Math.Max(0, value.Length - 2)) ? 2 : 1))];
            else if (!char.IsControl(letter) && letter is not ('<' or '>') && value.Length < NameLimit) value += letter;
        }
        if (field != null) field.Value = value;
        else
        {
            if (search == value) return;
            (search, pageNumber) = (value, 0);
        }
        Redraw();
    }

    // Plain uGUI pieces, the toolkit this scene is built with.
    private sealed class Ui(TMP_FontAsset font)
    {
        internal Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            return image;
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
            text.fontSizeMax = points;
            text.fontSizeMin = points * 0.8f;
            text.enableAutoSizing = true;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        // A box that takes clicks and lights up under the pointer.
        internal Image Area(Transform parent, string name, Vector2 position, Vector2 size, Action click, Color color)
        {
            var box = Box(parent, name, position, size, color);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            var tints = button.colors;
            tints.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            tints.highlightedColor = Color.white;
            tints.selectedColor = tints.normalColor;
            button.colors = tints;
            button.onClick.AddListener(click);
            return box;
        }

        internal TextMeshProUGUI Button(Transform parent, string label, Vector2 position, Vector2 size, Action click, Color color, float points = 18f) =>
            Text(Area(parent, label, position, size, click, color).transform, label, Vector2.zero, size - new Vector2(8f, 0f), points);
    }
}
