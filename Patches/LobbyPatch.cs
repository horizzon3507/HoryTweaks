using Il2CppSystem.Collections;
using InnerNet;
using System;
using UnityEngine;

// https://github.com/SuperNewRoles/SuperNewRoles/blob/master/SuperNewRoles/Patches/LobbyBehaviourPatch.cs
namespace HoryTweaks;

[HarmonyPatch(typeof(SoundManager), nameof(SoundManager.CrossFadeSound))]
internal static class LobbyMusicPatch
{
    public static bool Prefix(string name, AudioClip clip)
    {
        if (name != "MapTheme" || !clip || Main.LobbyMusic.Value) return true;
        var lobby = LobbyBehaviour.Instance;
        return !lobby || clip != lobby.MapTheme;
    }

    internal static void Refresh()
    {
        var lobby = LobbyBehaviour.Instance;
        var sound = SoundManager.Instance;
        if (!lobby || !sound) return;
        // ReSharper disable once ConvertToLocalFunction
        Func<ISoundPlayer, bool> lobbybgm = x => x.Name.Equals("MapTheme");
        var current = sound.soundPlayers.Find(lobbybgm);
        if (!Main.LobbyMusic.Value)
        {
            if (current != null) sound.StopNamedSound("MapTheme");
        }
        else if (current == null && lobby.MapTheme)
            sound.CrossFadeSound("MapTheme", lobby.MapTheme, 0.1f);
    }
}

[HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start))]
public class LobbyStartPatch
{
    public static void Postfix(LobbyBehaviour __instance)
    {
        _ = new LateTask(() =>
        {
            var LeftBox = GameObject.Find("Leftbox");
            if (LeftBox == null || !HudManager.InstanceExists) return;
            // A copy of a HUD text brings the game's font and outline.
            var sign = Object.Instantiate(HudManager.Instance.KillButton.cooldownTimerText, LeftBox.transform.parent);
            sign.name = "Lobby Sign";
            sign.gameObject.SetActive(true);
            // HUD text sits on the interface layer, which the world camera does not draw.
            sign.gameObject.layer = LeftBox.layer;
            sign.transform.localPosition = new Vector3(0.042f, -2.59f, -10.5f);
            sign.transform.localScale = Vector3.one;
            sign.rectTransform.sizeDelta = new Vector2(4f, 1f);
            sign.alignment = TMPro.TextAlignmentOptions.Center;
            sign.enableWordWrapping = false;
            sign.fontSize = sign.fontSizeMin = sign.fontSizeMax = 2.8f;
            sign.color = Color.white;
            sign.text = "@horyhours no TikTok!";
        }, 0.25f, "Co Load Dropship Decorations");
    }
}
