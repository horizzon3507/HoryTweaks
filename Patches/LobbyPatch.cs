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
    private static GameObject LobbyPaintObject;
    private static Sprite LobbyPaintSprite;

    public static void Prefix()
    {
        if (!LobbyPaintSprite) LobbyPaintSprite = Utils.LoadSprite("HoryTweaks.Resources.Images.doger.png", 290f);
    }

    public static void Postfix(LobbyBehaviour __instance)
    {
        _ = new LateTask(() =>
        {
            var LeftBox = GameObject.Find("Leftbox");
            if (LeftBox != null)
            {
                LobbyPaintObject = UnityEngine.Object.Instantiate(LeftBox, LeftBox.transform.parent);
                LobbyPaintObject.name = "Lobby Paint";
                LobbyPaintObject.transform.localPosition = new Vector3(0.042f, -2.59f, -10.5f);

                SpriteRenderer renderer = LobbyPaintObject.GetComponent<SpriteRenderer>();
                renderer.sprite = LobbyPaintSprite;
            }
        }, 0.25f, "Co Load Dropship Decorations");
    }
}