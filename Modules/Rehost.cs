using InnerNet;
using UnityEngine;
using System;
using AmongUs.GameOptions;

namespace HoryTweaks
{
    [HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.DisconnectInternal))]
    public static class DisconnectManager
    {
        public static bool Rehosting;
        public static void Prefix(InnerNetClient __instance, DisconnectReasons reason, string stringReason)
        {
           Logger.Info($" Disconnected due to {reason}/{stringReason}, ping:{__instance.Ping})", "DisconnectManager");

            // Leaving a match ends it. Choices made in a lobby stay for the room the host opens next.
            if (reason != DisconnectReasons.NewConnection && Utils.InGame) EvilSelection.Clear();

            LateTask.Cancel(TaskScope.Rehost);
            if (reason != DisconnectReasons.NewConnection) HostModRegistration.Clear();
            if (reason != DisconnectReasons.NewConnection) PlayerNamePatches.Aliases.Leave();
            if (reason != DisconnectReasons.NewConnection) Rehosting = false;
            if (EOSManager.Instance && (!EOSManager.Instance.loginFlowFinished || EOSManager.Instance.authExpiredCallbackTriggered))
            {
                Logger.Info("Attempted to log in using EOS", "DisconnectManager");
                EOSManager.Instance.AdultPermissionsFlow();
            }

            if (!Options.Rehost.GetBool() || reason == DisconnectReasons.NewConnection || reason == DisconnectReasons.ConnectionLimit || reason == DisconnectReasons.ExitGame || reason == DisconnectReasons.GameFull || reason == DisconnectReasons.GameStarted) return;

            _ = new LateTask(() =>
            {
                if (!Options.Rehost.GetBool() || !AmongUsClient.Instance || Utils.IsLobby || Utils.InGame || !PSManager.Instance) return;
                Rehosting = true;
                PSManager.Instance.CreateGame(GameModes.Normal);
                Logger.Info(Translator.Get("rehostSuccess"), "DisconnectManager");

            }, 5f, "RehostManager", TaskScope.Rehost);
        }
    }
}
