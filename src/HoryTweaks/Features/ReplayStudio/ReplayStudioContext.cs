using HoryTweaks.Features.ClientOptions;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Locates the live replay-studio hierarchy without taking ownership of it. The integration panels
/// are deliberately attachments: MatchHistoryMenu keeps owning construction and destruction, while
/// these lookups give feature panels the same entry points without exposing its private state.
/// </summary>
internal static class ReplayStudioContext
{
    /// <summary>
    /// Returns the current per-match root, or null when the studio is showing the replay list or is closed.
    /// </summary>
    internal static Transform? MatchRoot()
    {
        var content = OptionsMenuBehaviourPatch.BetterOptionsTab?.Content;
        if (content == null)
            return null;

        var history = content.transform.Find("MatchHistory");
        return history != null ? history.Find("Match") : null;
    }

    /// <summary>
    /// Finds a usable button/text template among the widgets the studio itself already cloned.
    /// Any clone is sufficient because the panel factory instantiates a fresh copy before the
    /// source hierarchy can be torn down.
    /// </summary>
    internal static ToggleButtonBehaviour? Template(Transform matchRoot)
    {
        if (matchRoot == null)
            return null;

        foreach (var button in matchRoot.GetComponentsInChildren<ToggleButtonBehaviour>(true))
        {
            if (button != null)
                return button;
        }

        return null;
    }

    /// <summary>
    /// Returns the marker-space transform used by players, bodies and trails. Heat overlays must be
    /// inserted in exactly this space because raw replay positions are transformed before they reach it.
    /// </summary>
    internal static Transform? Markers(Transform matchRoot)
    {
        return matchRoot != null ? matchRoot.Find("MapPanel/CameraRig/MapRoot/Markers") : null;
    }

    internal static string FormatTime(int ms)
    {
        int seconds = Math.Max(ms, 0) / 1000;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    /// <summary>
    /// Neutralizes TMP markup in recorded player-controlled text. Analysis is a forensic surface, so
    /// a chat message or name must never be able to recolor the evidence around it.
    /// </summary>
    internal static string EscapeRichText(string value)
    {
        return value.Replace('<', '‹').Replace('>', '›');
    }
}
