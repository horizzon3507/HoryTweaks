using System;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
public static class GameStartManagerUpdatePatch
{
    private static readonly AutoStartClock Clock = new();
    internal static void RosterChanged() => Clock.Invalidate();
    public static bool CountingDown { get; private set; }

    internal static void Reset(bool enabled = false)
    {
        CountingDown = false;
        Clock.Reset(Time.timeAsDouble, enabled ? Options.WaitAutoStart.GetInt() : null);
    }

    internal static void ToggleAutoStart()
    {
        if (!Utils.IsLobby || !AmongUsClient.Instance.AmHost) return;
        if (!Main.AutoStart.Value && Clock.Automatic && GameStartManager.InstanceExists &&
            GameStartManager.Instance.startState == GameStartManager.StartingStates.Countdown)
        {
            GameStartManager.Instance.ResetStartState();
            CountingDown = false;
            Logger.SendInGame(Translator.Get("cancelStartCountdown"));
        }
        Clock.Reset(Time.timeAsDouble, Main.AutoStart.Value ? Options.WaitAutoStart.GetInt() : null);
    }

    public static void Prefix(GameStartManager __instance, out bool __state)
    {
        __state = AmongUsClient.Instance && AmongUsClient.Instance.AmHost && !MeetingHud.Instance &&
            __instance.StartButton && __instance.GameStartText;
        if (!__state) return;
        if (__instance.MinPlayers != 1) __instance.MinPlayers = 1;

        bool counting = __instance.startState == GameStartManager.StartingStates.Countdown;
        if (!counting && CountingDown) Reset(Main.AutoStart.Value);

        if (counting && !CountingDown)
            __instance.countDownTimer = Main.InstantStart.Value ? 0f : Options.StartCountdown.GetInt();
        else if (!counting && Clock.Refresh(Time.unscaledTimeAsDouble, Utils.CheckValidData) &&
            Main.AutoStart.Value && Utils.Poll == null && Utils.AutomaticPolls?.Due(Time.unscaledTimeAsDouble) != true &&
            Clock.TryStart(Time.timeAsDouble, GameData.Instance?.PlayerCount ?? 0, Options.PlayerAutoStart.GetInt()))
        {
            __instance.startState = GameStartManager.StartingStates.Countdown;
            __instance.countDownTimer = Options.AutoStartTimer.GetFloat();
            counting = true;
        }
        CountingDown = counting;
        var button = __instance.StartButton.gameObject;
        bool visible = Clock.Ready && !counting;
        if (button.activeSelf != visible) button.SetActive(visible);
    }

    public static void Postfix(GameStartManager __instance, bool __state)
    {
        if (!__state || !__instance || !__instance.GameStartText) return;
        var transform = __instance.GameStartText.transform;
        var position = transform.localPosition;
        if (position.y != 2f) transform.localPosition = new Vector3(position.x, 2f, position.z);
        var cancel = GameStartManagerStartPatch.cancelButton;
        bool counting = __instance.startState == GameStartManager.StartingStates.Countdown;
        if (cancel && cancel.gameObject.activeSelf != counting) cancel.gameObject.SetActive(counting);
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
public class GameStartManagerStartPatch
{
    public static PassiveButton cancelButton;

    public static void Postfix(GameStartManager __instance)
    {
        if (__instance == null || !Utils.IsLobby) return;

        cancelButton = UnityEngine.Object.Instantiate(__instance.StartButton, __instance.transform);
        cancelButton.name = "CancelButton";

        var cancelLabel = cancelButton.buttonText;
        cancelLabel.DestroyTranslator();
        cancelLabel.text = "Cancel";

        cancelButton.activeTextColor = cancelButton.inactiveTextColor = Color.white;
        cancelButton.gameObject.SetActive(false);

        cancelButton.OnClick = new();
        cancelButton.OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
        {
            __instance.ResetStartState();
            GameStartManagerUpdatePatch.Reset(Main.AutoStart.Value);
        }));
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
public class GameStartManagerBeginGamePatch
{
    public static bool Prefix(GameStartManager __instance)
    {
        if (!Utils.CheckValidData())
        {
            __instance.ResetStartState();
            GameStartManagerUpdatePatch.Reset(Main.AutoStart.Value);
            return false;
        }
        if (AmongUsClient.Instance.AmHost) FixedUpdateInGamePatch.ApplyMode(Options.Gamemode.GetValue());
        if (Options.NoGameEnd.GetBool()) Logger.SendInGame(Translator.Get("noGameEndWarning"));
        if (Main.GM.Value) Logger.SendInGame(Translator.Get("gameMasterWarningTwo"));
        return true;
    }
}
    