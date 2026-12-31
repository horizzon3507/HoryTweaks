using System;
using UnityEngine;

namespace HoryTweaks;

// The second page of the Tweaks panel, only for the host of the room. In a lobby nothing turns on by
// accident: choosing something for the next match takes Ctrl+click, and a plain click only undoes it.
internal static class EvilTweaksMenu
{
    private static readonly Color32 Red = new(190, 30, 45, 255);

    private static bool CtrlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
    private static bool Hosting => AmongUsClient.Instance && AmongUsClient.Instance.AmHost && (Utils.IsLobby || Utils.InGame);

    // Returns what to run each time the Tweaks page opens.
    internal static Action Attach(OptionsMenuBehaviour menu, GameObject tweaks)
    {
        GameObject page = null, colors = null;
        ToggleButtonBehaviour mario = null, lightning = null, tasks = null, paint = null, skip = null, start = null;

        void Refresh()
        {
            bool playing = Utils.InGame;
            tasks.gameObject.SetActive(!playing);
            start.gameObject.SetActive(!playing);
            skip.gameObject.SetActive(playing);
            ClientOptionItem.Tint(mario, EvilSelection.Mario ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(lightning, EvilSelection.LightningKill ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(tasks, EvilSelection.HundredTasks ? Red : ClientOptionItem.Disabled);
            ClientOptionItem.Tint(paint, EvilSelection.Paint != null ? Red : ClientOptionItem.Disabled);
            paint.Text.text = EvilSelection.Paint is { } id
                ? $"{Translator.Get("paintEveryone")}: {ColorName(id)}" : Translator.Get("paintEveryone");
        }

        ToggleButtonBehaviour Add(GameObject parent, string label, float x, float y, Action click, Color32 color)
        {
            var button = ClientOptionItem.Button(menu, parent.transform, label, new(x, y, -6f), click);
            ClientOptionItem.Tint(button, color);
            return button;
        }

        ToggleButtonBehaviour Choice(string key, float x, float y, Func<bool> chosen, Action flip) =>
            Add(page, Translator.Get(key), x, y, () =>
            {
                if (!Hosting) return;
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
            if (!Hosting) return;
            EvilTweaks.SetPaint(id);
            colors.SetActive(false);
            page.SetActive(true);
            Refresh();
        }

        void BuildColors()
        {
            colors = ClientOptionItem.Page(menu, "Colors");
            for (int i = 0; i <= PlayerColor.Names.Length; i++)
            {
                byte? id = i < PlayerColor.Names.Length ? (byte)i : null;
                var color = id is { } body ? Utils.BodyColor(body) : (Color32)Palette.DisabledGrey;
                Add(colors, id is { } named ? ColorName(named) : Translator.Get("paintOff"),
                    (i % 3 - 1) * 2.6f, 2.2f - i / 3 * 0.63f, () => Pick(id), color);
            }
            Back(colors, page);
        }

        void BuildPage()
        {
            page = ClientOptionItem.Page(menu, "Evil");
            mario = Choice("marioMode", -2.6f, 1.6f, () => EvilSelection.Mario, () =>
            {
                EvilSelection.Mario = !EvilSelection.Mario;
                HostFeatures.ToggleMario();
            });
            lightning = Choice("lightningKill", 0f, 1.6f, () => EvilSelection.LightningKill, EvilTweaks.ToggleLightningKill);
            tasks = Choice("hundredTasks", 2.6f, 1.6f, () => EvilSelection.HundredTasks, EvilTweaks.ToggleHundredTasks);
            paint = Add(page, Translator.Get("paintEveryone"), -2.6f, 0.4f, () =>
            {
                if (!Hosting) return;
                if (!Utils.InGame && !CtrlHeld)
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
            skip = Add(page, Translator.Get("forceSkipButton"), 2.6f, 0.4f, ForceSkip, Red);
            start = Add(page, Translator.Get("evilStart"), 0f, -1.2f, () => Start(menu), Red);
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
            ? TranslationController.Instance.GetString(Palette.ColorNames[id]) : ((Main.ColorToString)id).ToString();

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
        else if (EvilSelection.Any && !HostModRegistration.Allows(client))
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
            return client && client.AmHost && HostModRegistration.Allows(client);
        }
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

    internal static void SetPaint(byte? id)
    {
        EvilSelection.Paint = id;
        HostFeatures.Announce(id != null, "paintEveryone");
        if (Utils.InGame) Paint();
    }

    internal static void Paint()
    {
        if (!Applies) return;
        if (EvilSelection.Paint != null && Players < 2)
        {
            Logger.SendInGame(Translator.Get("paintNeedsPlayers"));
            return;
        }
        FavoriteColor.Paused = true;
        try
        {
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                var data = player ? player.Data : null;
                if (!data || data.Disconnected || data.DefaultOutfit == null) continue;
                byte worn = (byte)data.DefaultOutfit.ColorId;
                if (EvilSelection.Paint is { } id)
                {
                    Original.TryAdd(data.PlayerId, worn);
                    if (worn != id) player.RpcSetColor(id);
                }
                else if (Original.TryGetValue(data.PlayerId, out byte own) && worn != own) player.RpcSetColor(own);
            }
            if (EvilSelection.Paint == null) Original.Clear();
        }
        finally { FavoriteColor.Paused = false; }
    }

    // Every lobby starts with everything off.
    [HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start)), HarmonyPostfix]
    private static void EnteredLobby()
    {
        EvilSelection.Clear();
        Original.Clear();
    }
}
