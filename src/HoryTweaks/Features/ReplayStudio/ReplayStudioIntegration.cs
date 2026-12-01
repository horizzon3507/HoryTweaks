using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Action surfaces owned by replay-studio integrations. Keeping the enum here lets the studio chrome
/// stay independent of the analysis, scene, export and share implementations while those features
/// register their handlers through the integration seam.
/// </summary>
internal enum ReplayStudioAction
{
    Analysis = 0,
    Scene = 1,
    Export = 2,
    Share = 3
}

/// <summary>
/// Control surface exposed while one replay is open. Integrations receive immutable snapshots for
/// reading state and use these few verbs when they need to drive playback; Unity object ownership
/// stays inside the studio.
/// </summary>
internal interface IReplayStudioControl
{
    ReplayStudioSnapshot Snapshot { get; }
    void Seek(float timeMs);
    void SetPlaying(bool playing);
    void ShowWholeMap();
    void UseFreeCamera();
    void FollowPlayer(byte playerId);
    void SetVisionEnabled(bool enabled);

    /// <summary>
    /// Applies the playback-speed channel of a directed scene. Null releases the channel back to
    /// the user's transport speed. This is deliberately separate from the speed button: scene
    /// speed is authored data, while the button remains the manual fallback when no scene drives it.
    /// </summary>
    void SetDirectedSpeed(float? speed);

    /// <summary>
    /// Applies the camera channel of a directed scene in recorded world coordinates. A non-null
    /// <paramref name="followPlayerId"/> makes the studio resolve that player's live replay position;
    /// otherwise the fixed world position is centred at the requested zoom. Zoom uses the scene
    /// model's gameplay-relative units (1 is a normal gameplay camera), not the studio's raw
    /// whole-map-fit scale; the studio performs the map-dependent conversion at this boundary.
    /// The method performs no easing itself because <c>MatchScenePlayer</c> already owns interpolation and seeking.
    /// </summary>
    void SetDirectedCamera(float worldX, float worldY, float zoom, byte? followPlayerId);
}

/// <summary>
/// Registry between the visual placeholder buttons and the integrations that later implement them.
/// Handlers are registered independently of the currently open match; the control instance is
/// installed only for the lifetime of one studio session so closed Unity objects are never captured.
/// </summary>
internal static class ReplayStudioIntegration
{
    private const int ActionCount = 4;

    private static readonly Action<ReplayStudioSnapshot>?[] Handlers = new Action<ReplayStudioSnapshot>?[ActionCount];
    private static readonly List<Func<Vector3, bool>> InputBlockers = [];
    private static IReplayStudioControl? control;
    private static Action? manualCameraInputHandler;

    internal static IReplayStudioControl? Control => control;

    internal static void SetControl(IReplayStudioControl? value)
    {
        control = value;
    }

    /// <summary>
    /// Registers or replaces the handler for one placeholder button. Passing null unregisters it.
    /// </summary>
    internal static void RegisterHandler(ReplayStudioAction action, Action<ReplayStudioSnapshot>? handler)
    {
        int index = (int)action;
        if (index < 0 || index >= ActionCount)
            return;

        Handlers[index] = handler;
    }

    /// <summary>
    /// Registers a modal rectangular surface that must keep the studio's direct map/timeline input
    /// from firing through it. Blockers are process-lifetime feature objects, so registration is
    /// intentionally one-way; each blocker itself decides from its current panel visibility.
    /// </summary>
    internal static void RegisterInputBlocker(Func<Vector3, bool> blocker)
    {
        ArgumentNullException.ThrowIfNull(blocker);
        if (!InputBlockers.Contains(blocker))
        {
            InputBlockers.Add(blocker);
        }
    }

    /// <summary>
    /// True when a registered integration surface covers the screen point. The studio uses this as
    /// an input gate only; Unity button behaviour remains responsible for the actual click target.
    /// </summary>
    internal static bool BlocksStudioInput(Vector3 screenPosition)
    {
        for (int i = 0; i < InputBlockers.Count; i++)
        {
            if (InputBlockers[i](screenPosition))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Installs the listener for deliberate camera manipulation. Only one owner is supported because
    /// camera direction itself is singular; the scene integration currently owns the response, and a
    /// future owner must coordinate explicitly instead of stacking two conflicting behaviours.
    /// </summary>
    internal static void RegisterManualCameraInputHandler(Action? handler)
    {
        manualCameraInputHandler = handler;
    }

    /// <summary>
    /// Reports camera movement initiated by the person watching the replay. Programmatic directed
    /// camera application does not pass through here; otherwise the scene would mistake its own
    /// interpolation for user intent and switch itself off.
    /// </summary>
    internal static void NotifyManualCameraInput()
    {
        manualCameraInputHandler?.Invoke();
    }

    /// <summary>
    /// Invokes one integration action when both a studio session and a handler exist. A missing
    /// handler is deliberately silent so partially loaded optional features never break replay playback.
    /// </summary>
    internal static bool TryInvoke(ReplayStudioAction action)
    {
        int index = (int)action;
        if (control == null || index < 0 || index >= ActionCount)
            return false;

        var handler = Handlers[index];
        if (handler == null)
            return false;

        handler(control.Snapshot);
        return true;
    }
}
