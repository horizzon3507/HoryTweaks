using BepInEx.Unity.IL2CPP.Utils.Collections;

namespace HoryTweaks;

[HarmonyPatch(typeof(ExileController), nameof(ExileController.WrapUp))]
class ExileControllerWrapUpPatch
{
    public static void Postfix(ExileController __instance)
    {
        AfterExile(__instance.initData.networkedPlayer);
    }

    public static void AfterExile(NetworkedPlayerInfo ejectedPlayer)
    {
        if (!AmongUsClient.Instance.AmHost) return;

        if (OnGameStartPatch.FastIntro) OnGameStartPatch.StartGameMaster();
        if (!Utils.isHideNSeek && Options.Gamemode.GetValue() == 1 && !Options.SNSSuicideMode.GetBool())
            TeamShield.Refresh(force: true);

        if (ejectedPlayer == null) return;

        if (ejectedPlayer == PlayerControl.LocalPlayer.Data && !Main.DisableInfoWhenDead.Value)
            MeetingHudStartPatch.RefreshNames();

        Logger.Info($" {ejectedPlayer.PlayerName} was ejected", "ExileController");
    }

    [HarmonyPatch(typeof(AirshipExileController), nameof(AirshipExileController.WrapUpAndSpawn))]
    class AirshipExileControllerPatch
    {
        public static void Postfix(AirshipExileController __instance, ref Il2CppSystem.Collections.IEnumerator __result)
        {
            if (__result != null && AmongUsClient.Instance.AmHost)
                __result = Finish(__result, __instance.initData.networkedPlayer).WrapToIl2Cpp();
        }

        private static System.Collections.IEnumerator Finish(Il2CppSystem.Collections.IEnumerator steps, NetworkedPlayerInfo player)
        {
            while (steps.MoveNext()) yield return steps.Current;
            if (Utils.InGame) AfterExile(player);
        }
    }
}
