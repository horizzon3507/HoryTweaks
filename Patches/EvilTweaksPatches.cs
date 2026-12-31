using System;
using UnityEngine;

namespace HoryTweaks;

// The second page of the Tweaks panel. Its choices are for the host.
internal static class EvilTweaksMenu
{
    private static readonly Color32 Red = new(190, 30, 45, 255);

    internal static void Attach(OptionsMenuBehaviour menu, GameObject tweaks)
    {
        GameObject page = null;
        ToggleButtonBehaviour mario = null;

        void Refresh() => ClientOptionItem.Tint(mario, EvilSelection.Mario ? Red : ClientOptionItem.Disabled);

        ToggleButtonBehaviour Add(string key, float x, float y, Action click, Color32 color)
        {
            var button = ClientOptionItem.Button(menu, page.transform, Translator.Get(key), new(x, y, -6f), click);
            ClientOptionItem.Tint(button, color);
            return button;
        }

        void BuildPage()
        {
            page = ClientOptionItem.Page(menu, "Evil");
            mario = Add("marioMode", -2.6f, 1.6f, () =>
            {
                if (!Usable("marioMode")) return;
                EvilSelection.Mario = !EvilSelection.Mario;
                HostFeatures.ToggleMario();
                Refresh();
            }, ClientOptionItem.Disabled);
            Add("forceSkipButton", 2.6f, -0.4f, ForceSkip, Red);
            Add("evilStart", 0f, -1.4f, () => Start(menu), Red);
            Add("back", 2.6f, -2.3f, () =>
            {
                page.SetActive(false);
                tweaks.SetActive(true);
            }, Palette.DisabledGrey);
        }

        var open = ClientOptionItem.Button(menu, tweaks.transform, "Evil Tweaks", new(-2.6f, -2.3f, -6f), () =>
        {
            if (!page) BuildPage();
            Refresh();
            tweaks.SetActive(false);
            page.SetActive(true);
        });
        ClientOptionItem.Tint(open, Red);
    }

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

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    private static class MatchEnd
    {
        private static void Postfix() => EvilSelection.Clear();
    }
}
