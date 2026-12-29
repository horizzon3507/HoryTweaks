using UnityEngine;

namespace HoryTweaks;

#if !ANDROID
[HarmonyPatch(typeof(ControllerManager), nameof(ControllerManager.Update))]
internal class Hotkeys
{
    private static Collider2D disabledCollider;
    private static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    private static bool Ctrl => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
    internal static int IncrementMultiplier => Shift ? 5 : Ctrl ? 10 : 1;

    public static void Postfix()
    {
        var client = AmongUsClient.Instance;
        var player = PlayerControl.LocalPlayer;
        var collider = client && player && Ctrl && (!client.IsGameStarted || !Utils.IsOnlineGame) && player.CanMove
            ? player.Collider : null;
        if (disabledCollider && disabledCollider != collider)
        {
            disabledCollider.enabled = true;
            disabledCollider = null;
        }
        if (collider && collider.enabled)
        {
            collider.enabled = false;
            disabledCollider = collider;
        }

        if (!client || !player) return;
        if (Input.GetKeyDown(KeyCode.F3)) MatchSummary.ShowPanel();
        if (!client.AmHost) return;
        bool shift = Shift, cancel = Input.GetKeyDown(KeyCode.C);
        if ((!shift && !cancel) || !HudManager.InstanceExists || !HudManager.Instance.Chat ||
            HudManager.Instance.Chat.IsOpenOrOpening) return;

        if (shift && Input.GetKeyDown(KeyCode.Return) && Utils.InGame)
        {
            if (Input.GetKey(KeyCode.L)) SendChatPatch.ControlGame("/eg");
            else if (Input.GetKey(KeyCode.M)) SendChatPatch.ControlGame("/em");
        }

        if (!Utils.IsLobby || !GameStartManager.InstanceExists) return;
        var manager = GameStartManager.Instance;
        if (!manager || manager.startState != GameStartManager.StartingStates.Countdown) return;
        if (cancel)
        {
            Logger.Info("Resetted start countdown", "KeyCommand");
            manager.ResetStartState();
            Logger.SendInGame("Starting countdown canceled");
        }
        else manager.countDownTimer = 0;
    }
}
#endif
