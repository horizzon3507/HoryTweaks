using HarmonyLib;
using HoryTweaks.Features.ReplayStudio;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Installs the Export placeholder handler through the ReplayStudio integration seam. Registration
/// happens from the options-menu patch so VideoExport never edits or depends on the studio owner files.
/// </summary>
[HarmonyPatch]
internal static class VideoExportRegistrationPatch
{
    private static bool registered;

    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Update))]
    [HarmonyPostfix]
    private static void OptionsMenuBehaviour_Update_Postfix()
    {
        if (registered)
            return;

        registered = true;
        ReplayStudioIntegration.RegisterHandler(ReplayStudioAction.Export, VideoExportPanel.Open);
    }
}
