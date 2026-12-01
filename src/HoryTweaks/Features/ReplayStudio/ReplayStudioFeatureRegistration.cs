using HarmonyLib;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Process-lifetime wiring for replay integrations. Registration is explicit at plugin startup rather
/// than hidden in type initializers because handler order and input ownership are part of the studio
/// contract, not an accidental side effect of which class happened to be touched first.
/// </summary>
internal static class ReplayStudioFeatureRegistration
{
    private static bool initialized;

    internal static void Initialize()
    {
        if (initialized)
            return;

        initialized = true;
        ReplayStudioIntegration.RegisterHandler(ReplayStudioAction.Analysis, ReplayStudioAnalysisPanel.Toggle);
        ReplayStudioIntegration.RegisterHandler(ReplayStudioAction.Scene, ReplayStudioScenePanel.Toggle);
        ReplayStudioIntegration.RegisterHandler(ReplayStudioAction.Share, ReplayStudioSharePanel.Toggle);

        ReplayStudioIntegration.RegisterInputBlocker(ReplayStudioAnalysisPanel.BlocksInput);
        ReplayStudioIntegration.RegisterInputBlocker(ReplayStudioScenePanel.BlocksInput);
        ReplayStudioIntegration.RegisterInputBlocker(ReplayStudioSharePanel.BlocksInput);
        ReplayStudioIntegration.RegisterManualCameraInputHandler(ReplayStudioScenePanel.OnManualCameraInput);
    }
}

/// <summary>
/// Update hook for integration panels. It runs after the studio's own postfix at low priority so a
/// directed scene can correct the camera in the same Unity frame while still leaving playback and
/// ownership of the replay hierarchy with MatchHistoryMenu.
/// </summary>
[HarmonyPatch]
internal static class ReplayStudioIntegrationTickPatch
{
    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Update))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void OptionsMenuBehaviour_Update_Postfix()
    {
        SafeTick(ReplayStudioAnalysisPanel.Tick, "Analysis");
        SafeTick(ReplayStudioScenePanel.Tick, "Scene");
        SafeTick(ReplayStudioSharePanel.Tick, "Share");
    }

    private static void SafeTick(Action tick, string feature)
    {
        try
        {
            tick();
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, $"ReplayStudio{feature}");
        }
    }
}
