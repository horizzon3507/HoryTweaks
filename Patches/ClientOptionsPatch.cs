using System;
using UnityEngine;

namespace HoryTweaks
{
    // https://github.com/tukasa0001/TownOfHost
    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Start))]
    public static class OptionsMenuBehaviourStartPatch
    {
        public static void Postfix(OptionsMenuBehaviour __instance)
        {
            try
            {
                ClientOptionItem.Build(__instance,
                [
                    new("gameMaster", Main.GM, WarnGameMaster),
                    new("fourImpostors", Main.FourImpostors, HostFeatures.ToggleFourImpostors),
                    new("mario", Main.Mario, HostFeatures.ToggleMario),
                    new("showFPS", Main.ShowFps),
                    new("disableInfoWhenDead", Main.DisableInfoWhenDead, MeetingHudStartPatch.RefreshVisibility),
                    new("autoStart", Main.AutoStart, GameStartManagerUpdatePatch.ToggleAutoStart),
                    new("instantStart", Main.InstantStart),
#if !ANDROID
                    new("scrollZoom", Main.ScrollZoom),
#endif
                    new("chatDarkMode", Main.ChatDarkMode, ChatTheme.ApplyToHud),
                    new("betterColorblindText", Main.BetterColorblindText, CosmeticsLayerPatch.UpdateAllColorblindText),
                    new("unlockEverything", Main.UnlockEverything, UnlockEverything.SyncExistingManager),
                    new("enableLobbyMusic", Main.LobbyMusic, LobbyMusicPatch.Refresh),
                    new("disableCommandHelper", Main.DisableCommandHelper, CommandHelper.Refresh),
                    new("disableCompatibilityWarning", Main.DisableCompatibilityWarning),
                    new("disableChatModifier", Main.DisableChatModifier, ChatControllerThemePatch.RefreshInput),
                    new("disableLobbyInfo", Main.DisableLobbyInfo)
                ]);
            }
            catch (Exception error) { Logger.Exception(error, "ClientOptionItem.Build"); }
        }

        private static void WarnGameMaster()
        {
            if (Main.GM.Value && Utils.IsLobby && HudManager.InstanceExists)
                HudManager.Instance.ShowPopUp(Translator.Get("gameMasterWarning"));
        }
    }

    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Close))]
    public static class OptionsMenuBehaviourClosePatch
    {
        public static void Postfix(OptionsMenuBehaviour __instance) => ClientOptionItem.Close(__instance);
    }

    // MY MODSTAMP IS FASTER THAN YOURS!!11!!!1
    [HarmonyPatch(typeof(SplashManager), nameof(SplashManager.Update))]
    internal class SplashLogoAnimatorPatch
    {
        public static void Prefix(SplashManager __instance)
        {
            ModManager.Instance.ShowModStamp();
            __instance.sceneChanger.AllowFinishLoadingScene();
            __instance.startedSceneLoad = true;
        }
    }

    [HarmonyPatch(typeof(ModManager), nameof(ModManager.ShowModStamp))]
    internal static class ModStampPatch
    {
        // 256 pixels at this density match the size of the game's own stamp.
        public static void Postfix(ModManager __instance)
        {
            var icon = Utils.LoadSprite("HoryTweaks.Resources.Images.HoryTweaks-Mod.png", 240f);
            if (icon && __instance.ModStamp.sprite != icon) __instance.ModStamp.sprite = icon;
        }
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class HudManager_Update
    {
        public static void Postfix(HudManager __instance)
        {
            if (!Main.GM.Value || !AmongUsClient.Instance || !AmongUsClient.Instance.AmHost) return;
            if (__instance.Chat && !__instance.Chat.gameObject.activeSelf) __instance.Chat.gameObject.SetActive(true);
            if (__instance.MapButton && !__instance.MapButton.gameObject.activeSelf) __instance.MapButton.gameObject.SetActive(true);
        }
    }
}
