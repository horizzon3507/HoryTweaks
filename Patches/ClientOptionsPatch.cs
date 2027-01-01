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
                ("tweaksDisplay", [
                    new("showFPS", Main.ShowFps),
#if !ANDROID
                    new("scrollZoom", Main.ScrollZoom),
#endif
                    new("betterColorblindText", Main.BetterColorblindText, CosmeticsLayerPatch.UpdateAllColorblindText),
                    new("unlockEverything", Main.UnlockEverything, UnlockEverything.SyncExistingManager),
                    new("essentialBadge", Main.EssentialBadge)
                ]),
                ("tweaksChat", [
                    new("chatDarkMode", Main.ChatDarkMode, ChatTheme.ApplyToHud),
                    new("disableCommandHelper", Main.DisableCommandHelper, CommandHelper.Refresh),
                    new("disableChatModifier", Main.DisableChatModifier, ChatControllerThemePatch.RefreshInput),
                    new("disableCompatibilityWarning", Main.DisableCompatibilityWarning),
                    new("disableInfoWhenDead", Main.DisableInfoWhenDead, MeetingHudStartPatch.RefreshVisibility)
                ]),
                ("tweaksLobby", [
                    new("gameMaster", Main.GM, WarnGameMaster),
                    new("autoStart", Main.AutoStart, GameStartManagerUpdatePatch.ToggleAutoStart),
                    new("instantStart", Main.InstantStart),
                    new("enableLobbyMusic", Main.LobbyMusic, LobbyMusicPatch.Refresh),
                    new("disableLobbyInfo", Main.DisableLobbyInfo)
                ]));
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

    [HarmonyPatch]
    internal static class ModStampPatch
    {
        private static SpriteRenderer hidden;
        private static MeetingCalledAnimation call;

        [HarmonyPatch(typeof(MeetingCalledAnimation), nameof(MeetingCalledAnimation.Initialize)), HarmonyPostfix]
        private static void Meeting(MeetingCalledAnimation __instance) => call = __instance;

        [HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate)), HarmonyPostfix]
        private static void Visibility(ModManager __instance)
        {
            var stamp = __instance.ModStamp;
            if (!stamp) return;
            if (Main.EssentialBadge.Value && (AnimationStudio.InScene || ExileController.Instance ||
                call && call.isActiveAndEnabled))
            {
                if (stamp.enabled)
                {
                    hidden = stamp;
                    stamp.enabled = false;
                }
            }
            else if (hidden == stamp)
            {
                stamp.enabled = true;
                hidden = null;
            }
        }

        // 256 pixels at this density match the size of the game's own stamp.
        [HarmonyPatch(typeof(ModManager), nameof(ModManager.ShowModStamp)), HarmonyPostfix]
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
