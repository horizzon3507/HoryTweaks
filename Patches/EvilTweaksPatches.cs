using System;
using UnityEngine;

namespace HoryTweaks;

// The second page of the Tweaks panel. Its choices are for the host.
internal static class EvilTweaksMenu
{
    private static readonly Color32 Red = new(190, 30, 45, 255);

    internal static void Attach(OptionsMenuBehaviour menu, GameObject tweaks)
    {
        GameObject page = null, colors = null;
        ToggleButtonBehaviour mario = null, lightning = null, tasks = null, paint = null;

        void Refresh()
        {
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

        ToggleButtonBehaviour Choice(string key, float x, float y, Action click) =>
            Add(page, Translator.Get(key), x, y, () =>
            {
                if (!Usable(key)) return;
                click();
                Refresh();
            }, ClientOptionItem.Disabled);

        void Back(GameObject from, GameObject to) => Add(from, Translator.Get("back"), 2.6f, -2.3f, () =>
        {
            from.SetActive(false);
            to.SetActive(true);
        }, Palette.DisabledGrey);

        void Pick(byte? id)
        {
            if (!Usable("paintEveryone")) return;
            EvilTweaks.SetPaint(id);
            HostFeatures.Announce(id != null, "paintEveryone");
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
                var color = id is { } body ? BodyColor(body) : (Color32)Palette.DisabledGrey;
                Add(colors, id is { } named ? ColorName(named) : Translator.Get("paintOff"),
                    (i % 3 - 1) * 2.6f, 2.2f - i / 3 * 0.63f, () => Pick(id), color);
            }
            Back(colors, page);
        }

        void BuildPage()
        {
            page = ClientOptionItem.Page(menu, "Evil");
            mario = Choice("marioMode", -2.6f, 1.6f, () =>
            {
                EvilSelection.Mario = !EvilSelection.Mario;
                HostFeatures.ToggleMario();
            });
            lightning = Choice("lightningKill", 0f, 1.6f, EvilTweaks.ToggleLightningKill);
            tasks = Choice("hundredTasks", 2.6f, 1.6f, EvilTweaks.ToggleHundredTasks);
            paint = Add(page, Translator.Get("paintEveryone"), -2.6f, 0.4f, () =>
            {
                if (!Usable("paintEveryone")) return;
                if (!colors) BuildColors();
                page.SetActive(false);
                colors.SetActive(true);
            }, ClientOptionItem.Disabled);
            Add(page, Translator.Get("forceSkipButton"), 2.6f, 0.4f, ForceSkip, Red);
            Add(page, Translator.Get("evilStart"), 0f, -1.2f, () => Start(menu), Red);
            Back(page, tweaks);
        }

        var open = Add(tweaks, "Evil Tweaks", -2.6f, -2.3f, () =>
        {
            if (!page) BuildPage();
            Refresh();
            tweaks.SetActive(false);
            page.SetActive(true);
        }, Red);
    }

    private static Color32 BodyColor(byte id) =>
        id < Palette.PlayerColors.Length ? Palette.PlayerColors[id] : new Color32(29, 56, 46, 255);

    private static string ColorName(byte id) =>
        id < Palette.ColorNames.Length && TranslationController.InstanceExists
            ? TranslationController.Instance.GetString(Palette.ColorNames[id]) : ((Main.ColorToString)id).ToString();

    // Choices made outside a room apply to the next one you host. Someone else's room refuses them.
    private static bool Usable(string key)
    {
        var client = AmongUsClient.Instance;
        if (!client || !client.AmConnected && !Utils.IsFreePlay || client.AmHost) return true;
        Logger.SendInGame(Translator.Get("hostFeatureGuest", Translator.Get(key)));
        return false;
    }

    private static void ForceSkip()
    {
        if (!Usable("forceSkipButton")) return;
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

    internal static void ToggleLightningKill()
    {
        EvilSelection.LightningKill = !EvilSelection.LightningKill;
        if (Applies && Utils.InGame && !Utils.isHideNSeek) OptionManager.SetInstantKills(EvilSelection.LightningKill);
        HostFeatures.Announce(EvilSelection.LightningKill, "lightningKill");
    }

    // Tasks are dealt when the match starts.
    internal static void ToggleHundredTasks()
    {
        if (Utils.InGame) Logger.SendInGame(Translator.Get("hundredTasksLate"));
        else
        {
            EvilSelection.HundredTasks = !EvilSelection.HundredTasks;
            HostFeatures.Announce(EvilSelection.HundredTasks, "hundredTasks");
        }
    }

    internal static void SetPaint(byte? id)
    {
        EvilSelection.Paint = id;
        if (Utils.InGame) Paint();
    }

    internal static void Paint()
    {
        if (!Applies) return;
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

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd)), HarmonyPostfix]
    private static void MatchEnd()
    {
        EvilSelection.Clear();
        Original.Clear();
    }
}
