using AmongUs.AnimationTestScene;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HoryTweaks;

// What the studio shows: the two characters, a picture grid for each part of their look, and the recording bar.
internal static partial class AnimationStudio
{
    private const int Columns = 6, Rows = 4, Cells = Columns * Rows;
    private static readonly Vector2 PanelSize = new(1280f, 630f);

    // A part of a look that comes from the game's inventory.
    private sealed record Part(string Label, string Empty, Func<CosmeticData[]> Items,
        Func<Outfit, string> Read, Func<Outfit, string, Outfit> Write);

    private static readonly Part[] Parts =
    [
        new("studioHat", HatData.EmptyId, () => [.. HatManager.Instance.allHats], o => o.Hat, (o, id) => o with { Hat = id }),
        new("studioSkin", SkinData.EmptyId, () => [.. HatManager.Instance.allSkins], o => o.Skin, (o, id) => o with { Skin = id }),
        new("studioVisor", VisorData.EmptyId, () => [.. HatManager.Instance.allVisors], o => o.Visor, (o, id) => o with { Visor = id }),
        new("studioPet", PetData.EmptyId, () => [.. HatManager.Instance.allPets], o => o.Pet, (o, id) => o with { Pet = id }),
        new("studioPlate", NamePlateData.EmptyId, () => [.. HatManager.Instance.allNamePlates], o => o.Plate, (o, id) => o with { Plate = id })
    ];

    // Category 0 is the color, the rest are Parts.
    private static int category, pageNumber, selected;
    private static string search = "";
    private static readonly List<(CosmeticData Item, string Name)>[] catalog = new List<(CosmeticData, string)>[Parts.Length];
    private sealed record Clip(string Name, Action Play = null, Func<Transform> View = null);
    private static readonly List<Clip> clips = new();
    private static int choice;

    private sealed record Cell(Image Box, Image Swatch, TextMeshProUGUI Name, Action[] Click);
    private static Cell[] cells;

    private static Character Editing => selected == 0 ? You : Other;

    private static string Content(Mode kind) => kind switch
    {
        Mode.Player => "Animations",
        Mode.Pets => "Page",
        _ => "Buttons"
    };

    private static void Build()
    {
        foreach (var page in scene.pages)
        {
            if (!page || !Enum.TryParse<Mode>(page.name, out var kind)) continue;
            var inspector = page.transform.Find("Inspector");
            if (!inspector || !page.transform.Find(Content(kind))) continue;
            var ui = new Ui(inspector.GetComponentInChildren<TextMeshProUGUI>(true)?.font);
            var empty = inspector.Find("Nothing");
            if (empty) empty.gameObject.SetActive(false);
            var group = ui.Box(inspector, "HT.StudioGroup", Vector2.zero, new(190f, 70f), Color.clear);
            var layout = group.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 190f;
            layout.preferredHeight = 70f;
            ui.Text(group.transform, "Studio", new(0f, 19f), new(180f, 24f), 16f).alignment = TextAlignmentOptions.Left;
            var toggle = ui.Button(group.transform, $"{kind} Studio: OFF", new(0f, -13f), new(180f, 34f), () =>
            {
                if (current != page) SwitchPage(page);
                Show(!enabled.Contains(kind));
            }, Accent, 15f);
            toggle.transform.parent.name = "HT.ToggleStudio";
            switches.Add(kind, toggle);
        }
    }

    private static void BuildPanel()
    {
        if (panel) Object.Destroy(panel);
        if (stage) Object.Destroy(stage.gameObject);
        refresh.Clear();
        clips.Clear();
        shownCells = null;
        category = mode == Mode.Pets ? 4 : 0;
        choice = pageNumber = selected = 0;
        search = "";
        classic = false;
        var ui = new Ui(switches[mode].font);
        var root = ui.Box(current.transform, "HT.Studio", new(110f, 0f), PanelSize, PanelColor).transform;
        panel = root.gameObject;
        var room = current.GetComponent<RectTransform>().rect;
        root.localScale = Vector3.one * Mathf.Min((room.width - 260f) / PanelSize.x, (room.height - 40f) / PanelSize.y);
        Header(ui, root);
        Backdrops(ui, root);
        AddStage(root);
        Stage(ui, root);
        if (mode != Mode.Player) Grid(ui, root);
        ExportBar(ui, root);
    }

    private static void Header(Ui ui, Transform root)
    {
        ui.Text(root, $"{mode} Studio", new(-430f, 283f), new(390f, 42f), 28f);
        if (mode is Mode.Player or Mode.Meeting) return;
        var find = ui.Button(root, "", new(180f, 283f), new(750f, 36f), () => Type(typing == Field.Search ? Field.None : Field.Search), ButtonColor);
        refresh.Add(() => find.text = typing == Field.Search ? $"{search}_" : search.Length > 0 ? search : Translator.Get("studioSearch"));
        ui.Button(root, "X", new(593f, 283f), new(56f, 36f), () =>
        {
            (search, pageNumber) = ("", 0);
            Type(Field.None);
            Redraw();
        }, ButtonColor);
    }

    private static void Backdrops(Ui ui, Transform root)
    {
        if (mode == Mode.Player)
        {
            ui.Box(root, "Stage", new(215f, 35f), new(810f, 500f), BoxColor);
            return;
        }
        ui.Box(root, "Stage", new(-430f, 110f), new(400f, 290f), BoxColor);
        if (mode == Mode.Kill)
        {
            for (int i = 0; i < 2; i++)
            {
                int who = i;
                var box = ui.Area(root, $"HT.Who{i}", new(-530f + i * 200f, 130f), new(188f, 235f), () =>
                {
                    selected = who;
                    Type(Field.None);
                    Redraw();
                }, ButtonColor);
                refresh.Add(() => box.color = who == selected ? Accent : ButtonColor);
            }
        }

        cells = new Cell[Cells];
        for (int i = 0; i < Cells; i++)
        {
            var action = new Action[1];
            var position = CellPosition(i);
            var box = ui.Area(root, $"HT.Cell{i}", position, new(132f, 96f), () => action[0]?.Invoke(), ButtonColor);
            var swatch = ui.Box(box.transform, "Swatch", new(0f, 12f), new(58f, 58f), Color.white);
            swatch.sprite = ClientOptionItem.Disc();
            swatch.raycastTarget = false;
            cells[i] = new(box, swatch, null, action);
        }
    }

    private static Vector2 CellPosition(int index) => new(-134f + index % Columns * 138f, 170f - index / Columns * 102f);

    private static void Stage(Ui ui, Transform root)
    {
        if (!Live)
        {
            refresh.Add(RefreshCharacters);
            // The meeting card only draws a colored body, so color is all there is to choose.
            for (int i = 0; i < (mode == Mode.Kill ? 2 : mode == Mode.Meeting ? 0 : 1); i++)
            {
                int who = i;
                float x = mode == Mode.Kill ? -530f + i * 200f : -430f;
                var field = who == 0 ? Field.Name : Field.OtherName;
                var role = ui.Text(root, "", new(x, 226f), new(182f, 28f), 18f);
                var label = ui.Button(root, "", new(x, -12f), new(mode == Mode.Kill ? 188f : 380f, 36f), () =>
                {
                    selected = who;
                    Type(typing == field ? Field.None : field);
                }, ButtonColor);
                label.transform.parent.name = $"HT.Name{who}";
                refresh.Add(() =>
                {
                    bool killer = (who == 0) == Main.AnimationKiller.Value;
                    role.text = Translator.Get(mode != Mode.Kill ? "studioName" : killer ? "studioKillerTag" : "studioVictimTag");
                    label.text = typing == field ? (who == 0 ? Main.AnimationName.Value : Main.AnimationOtherName.Value) + "_"
                        : who == 0 ? Name : OtherName;
                });
            }
        }
        if (mode is Mode.Kill or Mode.Eject)
        {
            ui.Button(root, Translator.Get("studioRandom"), new(-530f, -64f), new(192f, 36f), Randomize, ButtonColor, 16f);
            ui.Button(root, Translator.Get("studioWorn"), new(-330f, -64f), new(192f, 36f), () =>
            {
                Editing.Color.Value = -1;
                Editing.Saved.Value = "";
                Changed();
            }, ButtonColor, 16f);
        }
        if (mode == Mode.Kill)
        {
            var order = ui.Button(root, "", new(-530f, -108f), new(192f, 36f), () =>
            {
                Main.AnimationKiller.Value = !Main.AnimationKiller.Value;
                Redraw();
            }, ButtonColor, 16f);
            refresh.Add(() => order.text = Translator.Get(Main.AnimationKiller.Value ? "studioKiller" : "studioVictim"));
            ui.Button(root, Translator.Get("studioSwap"), new(-330f, -108f), new(192f, 36f), Swap, ButtonColor, 16f);
        }
        if (mode is Mode.Kill or Mode.Meeting)
        {
            var style = ui.Button(root, "", new(-430f, -152f), new(392f, 36f), () =>
            {
                classic = !classic;
                Redraw();
            }, ButtonColor);
            style.transform.parent.name = "HT.Style";
            refresh.Add(() => style.text = Translator.Get("studioSkin") + ": " + Translator.Get(classic ? "studioClassic" : "killNormal"));
        }
        ClipSelector(ui, root);
    }

    private static AnimationTestSceneKillPage KillPage()
    {
        foreach (var page in scene.pages)
            if (page.TryCast<AnimationTestSceneKillPage>() is { } found) return found;
        return null;
    }

    private static void ClipSelector(Ui ui, Transform root)
    {
        if (current.TryCast<AnimationTestSceneKillPage>() is { } kill)
        {
            var groups = new[] { kill.genericKillAnimations, kill.cosmeticKillAnimations, kill.classicKillAnimations };
            for (int i = 0; i < groups.Length; i++)
                foreach (var entry in groups[i])
                {
                    if (!entry.Prefab) continue;
                    string label = entry.Name;
                    if (i == 2 || entry.Prefab.IsClassicAnimation)
                        label += " (" + Translator.Get("studioClassic") + ")";
                    clips.Add(new(label, () => kill.PlayKillAnim(entry.Prefab)));
                }
        }
        else if (current.TryCast<AnimationTestSceneEjectPage>() is { } eject)
        {
            foreach (var entry in eject.cutscenes)
                if (entry.cutscene) clips.Add(new(entry.Name, () => eject.StartCutscene(entry)));
        }
        else if (current.TryCast<AnimationTestSceneMeetingPage>() is { } meeting)
        {
            foreach (var entry in meeting.meetingAnimations)
                if (entry.Prefab) clips.Add(new(entry.Name, () => meeting.PlayMeetingAnimation(entry.Prefab)));
        }
        else if (current.TryCast<AnimationTestScenePlayerPage>() is { } player)
        {
            void View(string name, RectTransform slot)
            {
                if (slot) clips.Add(new(name, View: () => slot.GetComponentInChildren<PlayerControl>(true)?.transform));
            }
            View("Idle", player.idleContainer);
            View("Idle (flipped)", player.idleMirroredContainer);
            View("Walk", player.walkContainer);
            View("Walk (flipped)", player.walkMirroredContainer);
            View("Spawn", player.spawnContainer);
            View("Spawn (flipped)", player.spawnMirroredContainer);
            View("Enter vent", player.ventEnterContainer);
            View("Exit vent", player.ventExitContainer);
            View("Climb up", player.climbUpContainer);
            View("Climb down", player.climbDownContainer);
        }
        else if (current.TryCast<AnimationTestScenePetsPage>() is { } pets)
        {
            // During an addressable load, these fields may still wrap a destroyed Unity object.
            static Transform Loaded(PetBehaviour pet) => pet ? pet.transform : null;
            clips.Add(new("Idle", View: () => Loaded(pets.idle)));
            clips.Add(new("Walk", View: () => Loaded(pets.walking)));
            clips.Add(new("Scared", View: () => Loaded(pets.scared)));
            clips.Add(new("Mourning", View: () => Loaded(pets.mourning)));
            clips.Add(new("Petting", View: () => Loaded(pets.petting)));
        }
        void Select(int index)
        {
            ReleaseView();
            choice = Math.Clamp(index, 0, clips.Count - 1);
            Redraw();
        }
        if (mode == Mode.Player)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                int index = i;
                var button = ui.Area(root, $"HT.Clip{i}", new(-430f, 224f - 46f * i), new(384f, 39f), () => Select(index), ButtonColor);
                ui.Text(button.transform, clips[i].Name, Vector2.zero, new(360f, 34f), 19f);
                refresh.Add(() => button.color = choice == index ? Accent : ButtonColor);
            }
            return;
        }
        if (clips.Count == 0) return;
        var title = ui.Text(root, "", new(-430f, -202f), new(288f, 40f), 18f);
        ui.Button(root, "<", new(-602f, -202f), new(46f, 38f), () => Select(choice - 1), ButtonColor);
        ui.Button(root, ">", new(-258f, -202f), new(46f, 38f), () => Select(choice + 1), ButtonColor);
        refresh.Add(() => title.text = $"{choice + 1}/{clips.Count}   {clips[choice].Name}");
    }

    private static void Grid(Ui ui, Transform root)
    {
        string[] labels = mode == Mode.Meeting ? ["studioColor"] : mode == Mode.Pets ? ["studioColor", "studioPet"] : ["studioColor", .. Parts.Select(part => part.Label)];
        var tabs = new Image[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = mode == Mode.Pets && i == 1 ? 4 : i;
            tabs[i] = ui.Area(root, $"HT.Tab{i}", new(-134f + i * 138f, 240f), new(132f, 34f), () =>
            {
                (category, pageNumber, search) = (index, 0, "");
                Type(Field.None);
                Redraw();
            }, ButtonColor);
            ui.Text(tabs[i].transform, Translator.Get(labels[i]), Vector2.zero, new(126f, 30f), 17f);
        }
        for (int i = 0; i < Cells; i++)
            cells[i] = cells[i] with { Name = ui.Text(cells[i].Box.transform, "", new(0f, -34f), new(126f, 24f), 13f) };

        if (mode == Mode.Meeting)
        {
            tabs[0].color = Accent;
            refresh.Add(FillGrid);
            return;
        }
        ui.Button(root, "<", new(75f, -213f), new(50f, 34f), () => Turn(-1), ButtonColor);
        var count = ui.Text(root, "", new(211f, -213f), new(210f, 34f), 17f);
        ui.Button(root, ">", new(347f, -213f), new(50f, 34f), () => Turn(1), ButtonColor);
        refresh.Add(() =>
        {
            for (int i = 0; i < tabs.Length; i++) tabs[i].color = i == (mode == Mode.Pets && category == 4 ? 1 : category) ? Accent : ButtonColor;
            FillGrid();
            count.text = $"{pageNumber + 1} / {PageCount()}";
        });
    }

    // The entries of the open category. An entry without an item is "none", or the worn color.
    private static List<(CosmeticData Item, string Name)> Entries()
    {
        var part = Parts[category - 1];
        var all = catalog[category - 1] ??= [.. part.Items().Where(item => item && item.ProdId != part.Empty)
            .Select(item => (item, ItemName(item)))];
        return [(null, Translator.Get("studioNone")), .. search.Length == 0 ? all
            : all.Where(entry => entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase))];
    }

    private static string ItemName(CosmeticData item)
    {
        string name = item.GetItemName();
        if (!string.IsNullOrWhiteSpace(name)) return name;
        string id = item.ProdId;
        return id[(id.IndexOf('_') + 1)..].Replace('_', ' ');
    }

    private static int PageCount() =>
        category == 0 ? 1 : Math.Max(1, (Entries().Count + Cells - 1) / Cells);

    private static void Turn(int step)
    {
        // Shift jumps five pages at a time: there are hundreds of hats.
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) step *= 5;
        int count = PageCount(), next = Math.Clamp(pageNumber + step, 0, count - 1);
        if (next == pageNumber) return;
        pageNumber = next;
        Redraw();
    }

    private static void FillGrid()
    {
        var who = Editing;
        if (category == 0)
        {
            ShowThumbnails(null);
            for (int i = 0; i < Cells; i++)
            {
                // The first cell follows the color the player wears.
                int color = i - 1;
                bool used = color < Palette.PlayerColors.Length;
                cells[i].Box.gameObject.SetActive(used);
                if (!used) continue;
                Fill(i, color < 0 ? Translator.Get("studioMine") : ColorName((byte)color), who.Color.Value == color, () =>
                {
                    who.Color.Value = color;
                    Changed();
                });
                cells[i].Swatch.enabled = true;
                cells[i].Swatch.color = Utils.BodyColor((byte)(color < 0 ? who.ColorId : color));
            }
            return;
        }

        var part = Parts[category - 1];
        var entries = Entries();
        pageNumber = Math.Min(pageNumber, (entries.Count - 1) / Cells);
        string worn = Filled(part.Read(who.Outfit), part.Empty);
        var items = new CosmeticData[Cells];
        for (int i = 0; i < Cells; i++)
        {
            int at = pageNumber * Cells + i;
            bool used = at < entries.Count;
            cells[i].Box.gameObject.SetActive(used);
            if (!used) continue;
            var (item, name) = entries[at];
            items[i] = item;
            string id = item ? item.ProdId : part.Empty;
            cells[i].Swatch.enabled = false;
            Fill(i, name, id == worn, () =>
            {
                who.Saved.Value = part.Write(who.Complete(), id).ToString();
                Changed();
            });
        }
        ShowThumbnails(items);
    }

    private static void Fill(int index, string name, bool chosen, Action click)
    {
        cells[index].Name.text = name;
        cells[index].Box.color = chosen ? Accent : ButtonColor;
        cells[index].Click[0] = click;
    }

    private static void Swap()
    {
        var (you, other) = (You, Other);
        var (color, outfit) = (you.ColorId, you.Complete().ToString());
        (you.Color.Value, you.Saved.Value) = (other.ColorId, other.Complete().ToString());
        (other.Color.Value, other.Saved.Value) = (color, outfit);
        Changed();
    }

    private static void Randomize()
    {
        var who = Editing;
        var random = new System.Random();
        var outfit = who.Complete();
        foreach (var part in Parts)
        {
            var items = part.Items();
            if (items.Length > 0) outfit = part.Write(outfit, items[random.Next(items.Length)].ProdId);
        }
        who.Color.Value = random.Next(Palette.PlayerColors.Length);
        who.Saved.Value = outfit.ToString();
        Changed();
    }
}
