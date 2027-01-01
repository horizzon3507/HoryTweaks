using AmongUs.GameOptions;
using System;
using UnityEngine;

namespace HoryTweaks;

// The second page of the Tweaks panel, only for the host of the room. In a lobby nothing turns on by
// accident: choosing something for the next match takes Ctrl+click, and a plain click only undoes it.
internal static class EvilTweaksMenu
{
    private static readonly Color32 Red = new(190, 30, 45, 255);
    private static readonly Color32 Crew = new(30, 105, 150, 255);
    private static readonly Color32 Ghost = new(95, 95, 130, 255);
    private static readonly Color32 Chosen = new(205, 145, 0, 255);

    private static bool CtrlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
    private static bool Hosting => AmongUsClient.Instance && AmongUsClient.Instance.AmHost && (Utils.IsLobby || Utils.InGame);

    // Returns what to run each time the Tweaks page opens.
    internal static Action Attach(OptionsMenuBehaviour menu, GameObject tweaks)
    {
        GameObject page = null, colors = null, roles = null, kills = null;
        Action rolesMarks = null, killsMarks = null;
        ToggleButtonBehaviour vent = null, lightning = null, tasks = null, paint = null, role = null, kill = null, visual = null, skip = null, start = null, power = null;
        bool Ready() => Hosting && EvilTweaks.Applies;

        void Refresh()
        {
            bool playing = Utils.InGame;
            bool crew = !playing || PlayerControl.LocalPlayer && HostFeatures.Crew(PlayerControl.LocalPlayer.Data);
            power.Text.text = $"Evil Tweaks: {(Main.EvilRoom.Value ? "ON" : "OFF")}";
            ClientOptionItem.Tint(power, Main.EvilRoom.Value ? Red : ClientOptionItem.Disabled);
            tasks.gameObject.SetActive(!playing);
            role.gameObject.SetActive(!playing);
            paint.gameObject.SetActive(!playing);
            start.gameObject.SetActive(!playing);
            skip.gameObject.SetActive(playing);
            ClientOptionItem.Tint(vent, crew && EvilSelection.Vent ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(lightning, EvilSelection.LightningKill ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(tasks, EvilSelection.HundredTasks ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(visual, EvilSelection.FakeVisual ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(paint, EvilSelection.Paint != null ? Red : ClientOptionItem.Disabled);
            paint.Text.text = EvilSelection.Paint is { } id
                ? $"{Translator.Get("paintEveryone")}: {ColorName(id)}" : Translator.Get("paintEveryone");
            ClientOptionItem.Tint(role, EvilSelection.Class != null ? Red : ClientOptionItem.Disabled);
            role.Text.text = EvilSelection.Class is { } chosen
                ? $"{Translator.Get("chooseClass")}: {EvilTweaks.RoleName(chosen)}" : Translator.Get("chooseClass");
            ClientOptionItem.Tint(kill, crew && EvilSelection.Kill != KillKind.Off ? Red : ClientOptionItem.Disabled);
            kill.Text.text = crew && EvilSelection.Kill != KillKind.Off
                ? $"{Translator.Get("killMode")}: {EvilTweaks.KillName(EvilSelection.Kill)}" : Translator.Get("killMode");
        }

        void Return(GameObject from)
        {
            from.SetActive(false);
            page.SetActive(true);
            Refresh();
        }

        // Text without a button around it.
        ToggleButtonBehaviour Label(GameObject parent, string text, float x, float y)
            => ClientOptionItem.Label(menu, parent, text, x, y);

        ToggleButtonBehaviour Add(GameObject parent, string label, float x, float y, Action click, Color32 color)
        {
            var button = ClientOptionItem.Button(menu, parent.transform, label, new(x, y, -6f), click);
            ClientOptionItem.Tint(button, color);
            return button;
        }

        ToggleButtonBehaviour Choice(string key, float x, float y, Func<bool> chosen, Action flip) =>
            Add(page, Translator.Get(key), x, y, () =>
            {
                if (!Ready()) return;
                if (!Utils.InGame && !chosen() && !CtrlHeld) Logger.SendInGame(Translator.Get("evilCtrlHint"));
                else flip();
                Refresh();
            }, ClientOptionItem.Disabled);

        void Back(GameObject from, GameObject to) => Add(from, Translator.Get("back"), 2.6f, -2.3f, () =>
        {
            from.SetActive(false);
            to.SetActive(true);
        }, Palette.DisabledGrey);

        void Pick(byte? id)
        {
            if (!Ready() || !Utils.IsLobby) return;
            EvilTweaks.SetPaint(id);
            Return(colors);
        }

        // Every role the game has, by team, each with the game's own name and icon.
        void BuildRoles()
        {
            roles = ClientOptionItem.Page(menu, "Roles");
            var all = new List<RoleBehaviour>();
            foreach (var entry in RoleManager.Instance.AllRoles)
                if (entry && entry.Role is not (RoleTypes.CrewmateGhost or RoleTypes.ImpostorGhost)) all.Add(entry);
            var buttons = new List<(ushort Id, ToggleButtonBehaviour Button, Color32 Color)>();
            float y = 2.1f;
            foreach (var team in all.GroupBy(r => EvilRoles.IsGhost(r.Role) ? 2 : r.IsImpostor ? 1 : 0).OrderBy(g => g.Key))
            {
                var members = team.OrderBy(r => (int)r.Role).ToArray();
                var color = team.Key == 0 ? Crew : team.Key == 1 ? Red : Ghost;
                for (int i = 0; i < members.Length; i++)
                {
                    ushort id = (ushort)members[i].Role;
                    var button = Add(roles, members[i].NiceName, (i % 3 - 1) * 2.6f, y - i / 3 * 0.58f, () =>
                    {
                        if (!Ready() || !Utils.IsLobby) return;
                        EvilTweaks.SetClass(id);
                        Return(roles);
                    }, color);
                    button.name = $"HT.Role{id}";
                    Icon(button, members[i].RoleIconWhite ? members[i].RoleIconWhite : members[i].RoleIconSolid, Color.white);
                    buttons.Add((id, button, color));
                }
                y -= (members.Length + 2) / 3 * 0.58f + 0.2f;
            }
            Label(roles, Translator.Get("chooseClassHint"), 0f, -1.65f);
            Add(roles, Translator.Get("powerOff"), -2.6f, -2.3f, () =>
            {
                EvilTweaks.SetClass(null);
                Return(roles);
            }, ClientOptionItem.Disabled);
            Back(roles, page);
            rolesMarks = () =>
            {
                foreach (var (id, button, color) in buttons) ClientOptionItem.Tint(button, EvilSelection.Class == id ? Chosen : color);
            };
            rolesMarks();
        }

        void BuildKills()
        {
            kills = ClientOptionItem.Page(menu, "Kill");
            var viper = RoleManager.Instance.GetRole(RoleTypes.Viper).TryCast<ViperRole>();
            var knife = HudManager.Instance.KillButton.defaultKillSprite;
            var buttons = new List<(KillKind Kind, ToggleButtonBehaviour Button)>();
            var choices = new[]
            {
                (KillKind.Normal, knife, Color.white),
                (KillKind.Viper, viper ? viper.killSprite : knife, Color.white),
                (KillKind.Cleaner, viper ? viper.killSprite : knife, new Color(0.55f, 0.9f, 1f))
            };
            for (int i = 0; i < choices.Length; i++)
            {
                var (kind, sprite, tint) = choices[i];
                float y = 1.7f - i * 1.15f;
                var button = Add(kills, EvilTweaks.KillName(kind), -1.9f, y, () =>
                {
                    if (!Ready() || EvilTweaks.Useless("killMode", true)) return;
                    // A match that started without the disguise cannot draw Viper bodies for the others.
                    if (kind == KillKind.Viper && Utils.InGame && !EvilKill.ViperReady)
                    {
                        Logger.SendInGame(Translator.Get("killViperLater"));
                        return;
                    }
                    EvilTweaks.SetKill(kind);
                    Return(kills);
                }, ClientOptionItem.Disabled);
                button.name = $"HT.Kill{kind}";
                Icon(button, sprite, tint);
                var about = Label(kills, Translator.Get($"kill{kind}Desc"), 1.5f, y);
                about.Text.enableWordWrapping = true;
                about.Text.rectTransform.sizeDelta = new Vector2(4f, 0.9f);
                buttons.Add((kind, button));
            }
            Add(kills, Translator.Get("powerOff"), -2.6f, -2.3f, () =>
            {
                EvilTweaks.SetKill(KillKind.Off);
                Return(kills);
            }, ClientOptionItem.Disabled);
            Back(kills, page);
            killsMarks = () =>
            {
                foreach (var (kind, button) in buttons) ClientOptionItem.Tint(button, EvilSelection.Kill == kind ? Chosen : Crew);
            };
            killsMarks();
        }

        // Allow planning in the lobby; check the actual rules again at the draw and during play.
        void Open(Func<GameObject> sub)
        {
            if (Utils.InGame && EvilTweaks.PowerBlock is { } reason)
            {
                Logger.SendInGame(Translator.Get(reason));
                return;
            }
            var next = sub();
            page.SetActive(false);
            next.SetActive(true);
        }

        // The colors sit on a wheel, with the one under the pointer named in the middle.
        void BuildColors()
        {
            colors = ClientOptionItem.Page(menu, "Colors");
            var name = Add(colors, "", 0f, 0.75f, () => { }, ClientOptionItem.Disabled);
            name.Background.enabled = false;
            name.GetComponent<BoxCollider2D>().enabled = false;
            Add(colors, Translator.Get("paintOff"), 0f, -0.15f, () => Pick(null), ClientOptionItem.Disabled);

            byte[] ids = [.. Enumerable.Range(0, Palette.PlayerColors.Length).Select(i => (byte)i)];
            for (int i = 0; i < ids.Length; i++)
            {
                byte id = ids[i];
                float angle = Mathf.PI / 2f - i * Mathf.PI * 2f / ids.Length;
                var color = Utils.BodyColor(id);
                var chip = Add(colors, "", Mathf.Cos(angle) * 1.95f, 0.25f + Mathf.Sin(angle) * 1.95f, () => Pick(id), color);
                chip.name = $"HT.Paint{id}";
                chip.Text.gameObject.SetActive(false);
                // The template is a wide button that sizes its own face, so draw the disc apart from it.
                chip.Background.enabled = false;
                chip.transform.Find("ButtonHighlight")?.gameObject.SetActive(false);
                var face = new GameObject("Disc") { layer = chip.gameObject.layer }.AddComponent<SpriteRenderer>();
                face.transform.SetParent(chip.transform, false);
                face.sprite = ClientOptionItem.Disc();
                face.color = color;
                chip.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.5f);
                var button = chip.GetComponent<PassiveButton>();
                button.OnMouseOver.AddListener((Action)(() =>
                {
                    name.Text.text = ColorName(id);
                    face.transform.localScale = Vector3.one * 1.25f;
                }));
                button.OnMouseOut.AddListener((Action)(() =>
                {
                    name.Text.text = "";
                    face.transform.localScale = Vector3.one;
                }));
            }
            Back(colors, page);
        }

        void BuildPage()
        {
            page = ClientOptionItem.Page(menu, "Evil");
            Label(page, Translator.Get("tweaksHost"), -1.45f, 2.1f);
            Label(page, Translator.Get("tweaksMatch"), 1.45f, 2.1f);
            vent = Choice("ventMode", -1.45f, 1.4f, () => EvilSelection.Vent, () =>
            {
                if (EvilTweaks.Useless("ventMode", true)) return;
                EvilSelection.Vent = !EvilSelection.Vent;
                HostFeatures.ToggleVent();
            });
            lightning = Choice("lightningKill", 1.45f, 1.4f, () => EvilSelection.LightningKill, EvilTweaks.ToggleLightningKill);
            tasks = Choice("hundredTasks", 1.45f, 0.7f, () => EvilSelection.HundredTasks, EvilTweaks.ToggleHundredTasks);
            role = Add(page, Translator.Get("chooseClass"), -1.45f, -0.7f, () =>
            {
                if (!Ready() || !Utils.IsLobby) return;
                if (!CtrlHeld)
                {
                    if (EvilSelection.Class != null) EvilTweaks.SetClass(null);
                    else Logger.SendInGame(Translator.Get("evilCtrlHint"));
                    Refresh();
                }
                else Open(() =>
                {
                    if (!roles) BuildRoles();
                    else rolesMarks();
                    return roles;
                });
            }, ClientOptionItem.Disabled);
            kill = Add(page, Translator.Get("killMode"), -1.45f, 0.7f, () =>
            {
                if (!Ready() || Utils.InGame && !HostFeatures.Crew(PlayerControl.LocalPlayer.Data)) return;
                if (!Utils.InGame && !CtrlHeld)
                {
                    if (EvilSelection.Kill != KillKind.Off) EvilTweaks.SetKill(KillKind.Off);
                    else Logger.SendInGame(Translator.Get("evilCtrlHint"));
                    Refresh();
                }
                else Open(() =>
                {
                    if (!kills) BuildKills();
                    else killsMarks();
                    return kills;
                });
            }, ClientOptionItem.Disabled);
            paint = Add(page, Translator.Get("paintEveryone"), 1.45f, 0f, () =>
            {
                if (!Ready() || !Utils.IsLobby) return;
                if (!CtrlHeld)
                {
                    if (EvilSelection.Paint != null) EvilTweaks.SetPaint(null);
                    else Logger.SendInGame(Translator.Get("evilCtrlHint"));
                    Refresh();
                }
                else if (EvilTweaks.Players < 2) Logger.SendInGame(Translator.Get("paintNeedsPlayers"));
                else
                {
                    if (!colors) BuildColors();
                    page.SetActive(false);
                    colors.SetActive(true);
                }
            }, ClientOptionItem.Disabled);
            visual = Choice("fakeVisual", -1.45f, 0f, () => EvilSelection.FakeVisual, EvilTweaks.ToggleFakeVisual);
            skip = Add(page, Translator.Get("forceSkipButton"), 1.45f, 0.7f, () => { if (Ready()) ForceSkip(); }, Red);
            power = Add(page, "HT.EvilPower", -2.6f, -2.3f, () =>
            {
                if (!Hosting) return;
                EvilTweaks.TogglePower();
                Refresh();
            }, Red);
            start = Add(page, Translator.Get("evilStart"), 0f, -2.3f, () => Start(menu), Red);
            Back(page, tweaks);
        }

        var open = Add(tweaks, "Evil Tweaks", -2.6f, -2.3f, () =>
        {
            if (!Hosting) return;
            if (!page) BuildPage();
            Refresh();
            tweaks.SetActive(false);
            page.SetActive(true);
        }, Red);
        return () => open.gameObject.SetActive(Hosting);
    }

    private static string ColorName(byte id) =>
        id < Palette.ColorNames.Length && TranslationController.InstanceExists
            ? TranslationController.Instance.GetString(Palette.ColorNames[id]) : id.ToString();

    // A small picture on the left side of a button.
    private static void Icon(ToggleButtonBehaviour button, Sprite sprite, Color color)
    {
        if (!sprite) return;
        var icon = new GameObject("Icon") { layer = button.gameObject.layer }.AddComponent<SpriteRenderer>();
        icon.transform.SetParent(button.transform, false);
        icon.transform.localPosition = new Vector3(-0.92f, 0f, -1f);
        icon.transform.localScale = Vector3.one * (0.42f / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
        icon.sprite = sprite;
        icon.color = color;
        // The label gives up the room the picture takes, and long names shrink to fit.
        button.Text.transform.localPosition += new Vector3(0.2f, 0f, 0f);
        button.Text.rectTransform.sizeDelta -= new Vector2(0.5f, 0f);
        button.Text.fontSizeMax = button.Text.fontSize;
        button.Text.fontSizeMin = button.Text.fontSize * 0.5f;
        button.Text.enableAutoSizing = true;
    }

    private static void ForceSkip()
    {
        if (Utils.IsMeeting && AmongUsClient.Instance.AmHost) Utils.ForceSkipMeeting(false);
        else Logger.SendInGame(Translator.Get("forceSkipNoMeeting"));
    }

    private static void Start(OptionsMenuBehaviour menu)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmHost || !Utils.IsLobby || !GameStartManager.InstanceExists)
            Logger.SendInGame(Translator.Get("evilStartLobby"));
        else if (EvilSelection.Any && !HostRoomKind.Allows(client))
            Logger.SendInGame(Translator.Get("hostFeatureRecreate", "Evil Tweaks"));
        else
        {
            menu.Close();
            GameStartManager.Instance.BeginGame();
        }
    }
}

// What the choices do to a match.
[HarmonyPatch]
internal static class EvilTweaks
{
    // Colors the painted players wore, to give them back when painting is switched off mid match.
    private static readonly Dictionary<byte, byte> Original = new();

    internal static bool Applies
    {
        get
        {
            var client = AmongUsClient.Instance;
            return client && client.AmHost && HostRoomKind.Allows(client);
        }
    }

    // Choosing a role, killing with any role and fake visuals follow Classic rules, so the custom gamemodes keep theirs.
    // Returns why they are off.
    internal static string PowerBlock
    {
        get
        {
            return Utils.isHideNSeek || Options.Gamemode.GetValue() != 0 ? "powerClassicOnly" : null;
        }
    }

    internal static bool Powers => Applies && PowerBlock == null;

    internal static void TogglePower()
    {
        bool wasActive = Applies;
        Main.EvilRoom.Value = !Main.EvilRoom.Value;
        if (Main.EvilRoom.Value) return;
        if (wasActive && Utils.InGame && EvilSelection.LightningKill && !Utils.isHideNSeek)
            OptionManager.SetInstantKills(false);
        EvilSelection.Clear();
        HostFeatures.ToggleVent();
        EvilKill.Sync();
        if (wasActive && Original.Count > 0) Paint(restore: true);
    }

    internal static int Players
    {
        get
        {
            int count = 0;
            foreach (var player in PlayerControl.AllPlayerControls)
                if (player && player.Data && !player.Data.Disconnected) count++;
            return count;
        }
    }

    internal static void ToggleLightningKill()
    {
        EvilSelection.LightningKill = !EvilSelection.LightningKill;
        if (Applies && Utils.InGame && !Utils.isHideNSeek) OptionManager.SetInstantKills(EvilSelection.LightningKill);
        HostFeatures.Announce(EvilSelection.LightningKill, "lightningKill");
    }

    internal static void ToggleHundredTasks()
    {
        EvilSelection.HundredTasks = !EvilSelection.HundredTasks;
        HostFeatures.Announce(EvilSelection.HundredTasks, "hundredTasks");
    }

    internal static void ToggleFakeVisual()
    {
        if (Utils.InGame && !EvilSelection.FakeVisual && PowerBlock is { } reason) Logger.SendInGame(Translator.Get(reason));
        else
        {
            EvilSelection.FakeVisual = !EvilSelection.FakeVisual;
            HostFeatures.Announce(EvilSelection.FakeVisual, "fakeVisual");
        }
    }

    internal static void SetPaint(byte? id)
    {
        EvilSelection.Paint = id;
        HostFeatures.Announce(id != null, "paintEveryone");
    }

    internal static string RoleName(ushort id) =>
        RoleManager.InstanceExists ? RoleManager.Instance.GetRole((RoleTypes)id).NiceName : id.ToString();

    internal static string KillName(KillKind kind) => Translator.Get($"kill{kind}");

    internal static void SetClass(ushort? id)
    {
        EvilSelection.Class = id;
        if (id is { } role) Logger.SendInGame(Translator.Get("chooseClassOn", RoleName(role)));
    }

    internal static void SetKill(KillKind kind)
    {
        EvilSelection.Kill = kind;
        if (kind != KillKind.Off) Logger.SendInGame(Translator.Get("killModeOn", KillName(kind)));
        EvilKill.Sync();
    }

    internal static void Paint(bool restore = false)
    {
        if (!Utils.InGame || !AmongUsClient.Instance.AmHost || !restore && !Applies) return;
        if (EvilSelection.Paint != null && Players < 2)
        {
            Logger.SendInGame(Translator.Get("paintNeedsPlayers"));
            return;
        }
        var changes = new List<(PlayerControl Player, byte Color)>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            var data = player ? player.Data : null;
            if (!data || data.Disconnected || data.DefaultOutfit == null) continue;
            byte worn = (byte)data.DefaultOutfit.ColorId;
            if (EvilSelection.Paint is { } id)
            {
                Original.TryAdd(data.PlayerId, worn);
                if (worn != id) changes.Add((player, id));
            }
            else if (Original.TryGetValue(data.PlayerId, out byte own) && worn != own) changes.Add((player, own));
        }
        if (EvilSelection.Paint == null) Original.Clear();
        FavoriteColor.Paused = true;
        try { SendColors(changes); }
        finally { FavoriteColor.Paused = false; }
    }

    // One packet for as many players as the server allows, instead of one packet each.
    // Grouping follows https://github.com/MrDiamond64/Hydra
    private static void SendColors(List<(PlayerControl Player, byte Color)> changes)
    {
        var client = AmongUsClient.Instance;
        foreach (var group in changes.Chunk(System.Math.Max(1, client.GetMaxMessagePackingLimit())))
        {
            var writer = Hazel.MessageWriter.Get(Hazel.SendOption.Reliable);
            writer.StartMessage(InnerNet.Tags.GameData);
            writer.Write(client.GameId);
            foreach (var (player, color) in group)
            {
                player.SetColor(color);
                writer.StartMessage(2);
                writer.WritePacked(player.NetId);
                writer.Write((byte)RpcCalls.SetColor);
                writer.Write(player.Data.NetId);
                writer.Write(color);
                writer.EndMessage();
            }
            writer.EndMessage();
            client.SendOrDisconnect(writer);
            writer.Recycle();
        }
    }

    // Vent Mode and Kill Mode are for the crew, Fake Visual for impostors. Says so instead of silently doing nothing.
    internal static bool Useless(string key, bool crew)
    {
        var player = PlayerControl.LocalPlayer;
        if (!Utils.InGame || !player || !player.Data || !player.Data.Role) return false;
        if (player.Data.IsDead || player.Data.Role.IsImpostor == crew)
        {
            Logger.SendInGame(Translator.Get("evilNoEffect", Translator.Get(key)));
            return true;
        }
        return false;
    }

    // The draw may have given a role that cancels a choice made in the lobby.
    internal static void CheckRole()
    {
        if (!Applies) return;
        if (EvilSelection.Vent) Useless("ventMode", true);
        if (PowerBlock != null) return;
        if (EvilSelection.Kill != KillKind.Off) Useless("killMode", true);
        if (EvilSelection.FakeVisual) Useless("fakeVisual", false);
    }

    // Every lobby starts with everything off.
    [HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start)), HarmonyPostfix]
    private static void EnteredLobby()
    {
        EvilSelection.Clear();
        Original.Clear();
    }
}
