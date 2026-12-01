using System.Globalization;
using System.Text;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Scene;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Generated;
using HoryTweaks.Features.MatchHistory;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Scene authoring and playback overlay. Closing the overlay deliberately does not switch off scene
/// direction: the panel is the editor, while the cinematic camera is a viewing mode that can keep
/// running unobstructed. Deliberate manual camera movement switches direction off, matching the
/// replay plan's "the user owns the camera when they touch it" rule.
/// </summary>
internal static class ReplayStudioScenePanel
{
    private const float PanelWidth = 4.9f;
    private const float PanelHeight = 3.55f;
    private const int PointRows = 4;

    private static readonly ToggleButtonBehaviour?[] PointButtons = new ToggleButtonBehaviour?[PointRows];
    private static readonly ToggleButtonBehaviour?[] DeleteButtons = new ToggleButtonBehaviour?[PointRows];
    private static readonly int[] PointIndices = new int[PointRows];

    private static ReplayStudioPanelSurface? surface;
    private static TextMeshPro? statusText;
    private static TextMeshPro? feedbackText;
    private static ToggleButtonBehaviour? followButton;
    private static ToggleButtonBehaviour? previousButton;
    private static ToggleButtonBehaviour? nextButton;

    private static MatchScene scene = MatchScene.Empty;
    private static string loadedFileName = string.Empty;
    private static bool followScene;
    private static bool dirty;
    private static bool autoSuppressed;
    private static int pointPage;
    private static string feedback = string.Empty;

    internal static void Toggle(ReplayStudioSnapshot snapshot)
    {
        bool open = surface == null || surface.Root == null || !surface.Root.activeSelf;
        if (!open)
        {
            ClosePanel();
            return;
        }

        ReplayStudioAnalysisPanel.ClosePanel();
        ReplayStudioSharePanel.ClosePanel();
        if (!EnsurePanel())
            return;

        EnsureLoaded(snapshot.FileName);
        surface!.SetVisible(true);
        Refresh();
    }

    internal static void ClosePanel()
    {
        surface?.SetVisible(false);
    }

    internal static bool BlocksInput(Vector3 screenPosition)
    {
        return surface != null && surface.ContainsScreen(screenPosition);
    }

    /// <summary>
    /// Applies the scene after the studio's own update. This ordering matters because Unity renders
    /// after every Update: correcting the rig here means scene interpolation and manual studio input
    /// resolve in the same frame instead of accumulating a one-frame camera lag.
    /// </summary>
    internal static void Tick()
    {
        if (surface != null && surface.Root == null)
        {
            surface = null;
            statusText = null;
            feedbackText = null;
            followButton = null;
            previousButton = null;
            nextButton = null;
            scene = MatchScene.Empty;
            loadedFileName = string.Empty;
            followScene = false;
            dirty = false;
            autoSuppressed = false;
            pointPage = 0;
            feedback = string.Empty;
        }

        var control = ReplayStudioIntegration.Control;
        if (control == null || !followScene)
            return;

        var snapshot = control.Snapshot;
        EnsureLoaded(snapshot.FileName);
        EnsureDirectionScene(snapshot.Record);
        if (scene.Points.Count == 0)
        {
            followScene = false;
            control.SetDirectedSpeed(null);
            return;
        }

        var state = MatchScenePlayer.Evaluate(scene, Mathf.RoundToInt(snapshot.TimeMs));
        control.SetDirectedSpeed(state.Speed);
        if (state.HasCamera)
        {
            control.SetDirectedCamera(state.CameraX, state.CameraY, state.Zoom, state.FollowPlayerId);
        }
    }

    /// <summary>
    /// Handles deliberate manual camera input. The chosen contract is "manual movement disables scene
    /// direction" rather than ignoring input: silently ignoring a drag feels broken, while this gives
    /// the person immediate control and leaves the scene itself intact for reactivation.
    /// </summary>
    internal static void OnManualCameraInput()
    {
        if (!followScene)
            return;

        followScene = false;
        ReplayStudioIntegration.Control?.SetDirectedSpeed(null);
        feedback = TranslationStrings.ReplayStudio_SceneManualControl.LocalizedString;
        Refresh();
    }

    private static bool EnsurePanel()
    {
        if (surface != null && surface.Root != null)
            return true;

        var matchRoot = ReplayStudioContext.MatchRoot();
        if (matchRoot == null)
            return false;

        var template = ReplayStudioContext.Template(matchRoot);
        if (template == null)
            return false;

        surface = ReplayStudioPanelSurface.Create(
            matchRoot,
            template,
            "ScenePanel",
            new Vector3(0f, 0.08f, -6.35f),
            PanelWidth,
            PanelHeight);
        if (surface == null)
            return false;

        var title = surface.CreateText(
            "Title",
            new Vector3(0f, 1.55f, 0f),
            new Vector2(3.7f, 0.3f),
            0.58f,
            TextAlignmentOptions.Center);
        if (title != null)
        {
            title.text = TranslationStrings.ReplayStudio_ActionScene.LocalizedString;
        }

        surface.CreateButton("×", new Vector3(2.13f, 1.53f, 0f), 0.28f, ClosePanel);

        statusText = surface.CreateText(
            "Status",
            new Vector3(0f, 1.22f, 0f),
            new Vector2(4.55f, 0.25f),
            0.38f,
            TextAlignmentOptions.Center);

        followButton = surface.CreateButton(
            TranslationStrings.ReplayStudio_SceneFollow.LocalizedString,
            new Vector3(-1.55f, 0.91f, 0f),
            0.8f,
            ToggleFollowScene);
        surface.CreateButton(TranslationStrings.ReplayStudio_SceneAutoCamera.LocalizedString, new Vector3(0f, 0.91f, 0f), 0.8f, GenerateAutoCamera);
        surface.CreateButton(TranslationStrings.ReplayStudio_SceneClearAuto.LocalizedString, new Vector3(1.55f, 0.91f, 0f), 0.8f, ClearAutomaticPoints);

        surface.CreateButton(TranslationStrings.ReplayStudio_ScenePresetDeathShort.LocalizedString, new Vector3(-1.55f, 0.6f, 0f), 0.8f, () => ApplyPreset(0));
        surface.CreateButton(TranslationStrings.ReplayStudio_ScenePresetReportReaction.LocalizedString, new Vector3(0f, 0.6f, 0f), 0.8f, () => ApplyPreset(1));
        surface.CreateButton(TranslationStrings.ReplayStudio_ScenePresetFinalStretch.LocalizedString, new Vector3(1.55f, 0.6f, 0f), 0.8f, () => ApplyPreset(2));

        surface.CreateButton(TranslationStrings.ReplayStudio_SceneAddPoint.LocalizedString, new Vector3(-1.55f, 0.29f, 0f), 0.8f, AddPointHere);
        surface.CreateButton(TranslationStrings.ReplayStudio_SceneSave.LocalizedString, new Vector3(0f, 0.29f, 0f), 0.8f, SaveScene);
        surface.CreateButton(TranslationStrings.ReplayStudio_SceneReload.LocalizedString, new Vector3(1.55f, 0.29f, 0f), 0.8f, ReloadScene);

        var listHeader = surface.CreateText(
            "PointsHeader",
            new Vector3(0f, 0.02f, 0f),
            new Vector2(4.55f, 0.22f),
            0.35f,
            TextAlignmentOptions.Center);
        if (listHeader != null)
        {
            listHeader.text = TranslationStrings.ReplayStudio_ScenePointsGuide.LocalizedString;
        }

        for (int i = 0; i < PointRows; i++)
        {
            int row = i;
            float y = -0.25f - i * 0.28f;
            PointButtons[i] = surface.CreateButton(
                string.Empty,
                new Vector3(-0.35f, y, 0f),
                1.72f,
                () => SeekPoint(row));
            DeleteButtons[i] = surface.CreateButton(
                "×",
                new Vector3(1.98f, y, 0f),
                0.27f,
                () => DeletePoint(row));
            PointIndices[i] = -1;
        }

        previousButton = surface.CreateButton("‹", new Vector3(-0.45f, -1.42f, 0f), 0.35f, () => ChangePointPage(-1));
        nextButton = surface.CreateButton("›", new Vector3(0.45f, -1.42f, 0f), 0.35f, () => ChangePointPage(1));

        feedbackText = surface.CreateText(
            "Feedback",
            new Vector3(0f, -1.64f, 0f),
            new Vector2(4.55f, 0.18f),
            0.34f,
            TextAlignmentOptions.Center);

        surface.SetVisible(false);
        return true;
    }

    private static void ToggleFollowScene()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        if (followScene)
        {
            followScene = false;
            control.SetDirectedSpeed(null);
            feedback = TranslationStrings.ReplayStudio_SceneDirectionOff.LocalizedString;
            Refresh();
            return;
        }

        var snapshot = control.Snapshot;
        EnsureLoaded(snapshot.FileName);
        EnsureDirectionScene(snapshot.Record);
        if (scene.Points.Count == 0)
        {
            feedback = TranslationStrings.ReplayStudio_SceneEmpty.LocalizedString;
            Refresh();
            return;
        }

        followScene = true;
        // Player-vision masking is an investigative view, not a cinematic shot. Leaving it active
        // would make the scene follow player after player through a tiny circular keyhole.
        control.SetVisionEnabled(false);
        feedback = TranslationStrings.ReplayStudio_SceneFollowing.LocalizedString;
        Refresh();
    }

    private static void GenerateAutoCamera()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var automatic = MatchSceneAuto.Build(control.Snapshot.Record).Points;
        var merged = new List<ScenePoint>(automatic.Count + scene.Points.Count);
        merged.AddRange(automatic);
        foreach (var point in scene.Points)
        {
            if (!point.Auto)
            {
                merged.Add(point);
            }
        }

        scene = new MatchScene(SortPoints(merged));
        autoSuppressed = false;
        dirty = true;
        feedback = TranslationStrings.ReplayStudio_SceneAutoGenerated.Format(automatic.Count);
        Refresh();
    }

    private static void ClearAutomaticPoints()
    {
        int before = scene.Points.Count;
        var manual = new List<ScenePoint>();
        foreach (var point in scene.Points)
        {
            if (!point.Auto)
            {
                manual.Add(point);
            }
        }

        scene = new MatchScene(manual);
        autoSuppressed = true;
        if (manual.Count != before)
        {
            dirty = true;
            feedback = TranslationStrings.ReplayStudio_SceneAutoRemoved.Format(before - manual.Count);
        }
        else
        {
            feedback = TranslationStrings.ReplayStudio_SceneNoAutoPoints.LocalizedString;
        }

        if (scene.Points.Count == 0 && followScene)
        {
            followScene = false;
            ReplayStudioIntegration.Control?.SetDirectedSpeed(null);
        }

        pointPage = 0;
        Refresh();
    }

    private static void ApplyPreset(int preset)
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var record = control.Snapshot.Record;
        MatchScene? built = preset switch
        {
            0 => MatchScenePresets.BuildDeathShort(record),
            1 => MatchScenePresets.BuildReportReaction(record),
            _ => MatchScenePresets.BuildFinalStretch(record)
        };

        if (built == null)
        {
            feedback = preset switch
            {
                0 => TranslationStrings.ReplayStudio_NoKills.LocalizedString, // Closest existing key: the failed preset context is already the death-short button.
                1 => TranslationStrings.ReplayStudio_SceneNoReportReaction.LocalizedString,
                _ => TranslationStrings.ReplayStudio_SceneNoFinalStretch.LocalizedString
            };
            Refresh();
            return;
        }

        scene = built;
        dirty = true;
        autoSuppressed = true;
        pointPage = 0;
        followScene = true;
        control.SetVisionEnabled(false);
        if (scene.Points.Count > 0)
        {
            control.Seek(Math.Max(0, scene.Points[0].TimeMs));
        }

        feedback = TranslationStrings.ReplayStudio_ScenePresetApplied.LocalizedString;
        Refresh();
    }

    private static void AddPointHere()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var snapshot = control.Snapshot;
        EnsureLoaded(snapshot.FileName);
        int timeMs = Math.Max(0, Mathf.RoundToInt(snapshot.TimeMs));
        bool follows = snapshot.CameraMode == ReplayCameraMode.Follow && snapshot.FollowedPlayerId is byte;
        byte followed = snapshot.FollowedPlayerId ?? MatchIds.Unknown;
        float speed = float.IsFinite(snapshot.Speed) && snapshot.Speed > 0f ? snapshot.Speed : 1f;
        float zoom = float.IsFinite(snapshot.DirectedCameraZoom) && snapshot.DirectedCameraZoom > 0f ? snapshot.DirectedCameraZoom : 1f;

        var point = new ScenePoint(
            timeMs,
            follows ? ScenePointKind.FollowPlayer : ScenePointKind.CameraPosition,
            snapshot.CameraWorldCenter.x,
            snapshot.CameraWorldCenter.y,
            zoom,
            followed,
            speed,
            SceneEasing.Smooth,
            false);

        var points = new List<ScenePoint>(scene.Points);
        int insertAt = 0;
        while (insertAt < points.Count && points[insertAt].TimeMs <= timeMs)
        {
            insertAt++;
        }

        points.Insert(insertAt, point);
        scene = new MatchScene(points);
        dirty = true;
        feedback = TranslationStrings.ReplayStudio_ScenePointAdded.Format(ReplayStudioContext.FormatTime(timeMs));
        Refresh();
    }

    private static void SaveScene()
    {
        if (loadedFileName.Length == 0)
        {
            feedback = TranslationStrings.ReplayStudio_SceneNoReplayName.LocalizedString;
            Refresh();
            return;
        }

        string path = ScenePath(loadedFileName);
        string temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, MatchSceneCodec.Encode(scene), new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
            dirty = false;
            feedback = TranslationStrings.ReplayStudio_SceneSaved.Format(Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            try
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            catch
            {
                // The primary failure already carries the useful diagnostic; cleanup must not mask it.
            }

            BAUPlugin.Logger.Error(ex, "ReplayScene");
            feedback = TranslationStrings.ReplayStudio_SceneSaveFailed.LocalizedString;
        }

        Refresh();
    }

    private static void ReloadScene()
    {
        string fileName = loadedFileName;
        loadedFileName = string.Empty;
        EnsureLoaded(fileName, forceFeedback: true);
        pointPage = 0;
        Refresh();
    }

    private static void SeekPoint(int row)
    {
        if (row < 0 || row >= PointRows)
            return;

        int index = PointIndices[row];
        if (index < 0 || index >= scene.Points.Count)
            return;

        ReplayStudioIntegration.Control?.Seek(Math.Max(0, scene.Points[index].TimeMs));
    }

    private static void DeletePoint(int row)
    {
        if (row < 0 || row >= PointRows)
            return;

        int index = PointIndices[row];
        if (index < 0 || index >= scene.Points.Count)
            return;

        int deletedTimeMs = scene.Points[index].TimeMs;
        var points = new List<ScenePoint>(scene.Points);
        points.RemoveAt(index);
        scene = new MatchScene(points);
        dirty = true;
        feedback = TranslationStrings.ReplayStudio_ScenePointDeleted.Format(ReplayStudioContext.FormatTime(Math.Max(0, deletedTimeMs)));

        if (scene.Points.Count == 0)
        {
            // Empty can be an authored state too: deleting the final point must not cause the
            // automatic director to reappear on the next Follow toggle as if nothing happened.
            autoSuppressed = true;
            if (followScene)
            {
                followScene = false;
                ReplayStudioIntegration.Control?.SetDirectedSpeed(null);
            }
        }

        Refresh();
    }

    private static void ChangePointPage(int delta)
    {
        int pages = Math.Max(1, (scene.Points.Count + PointRows - 1) / PointRows);
        pointPage = (pointPage + delta + pages) % pages;
        Refresh();
    }

    private static void EnsureDirectionScene(MatchRecord record)
    {
        if (scene.Points.Count != 0 || autoSuppressed)
            return;

        // The automatic director is the default cinematic scene, but it remains generated data:
        // merely watching it does not mark the sidecar dirty. Only explicit generation, editing or
        // presets create something the user is asked to save.
        scene = MatchSceneAuto.Build(record);
    }

    private static void EnsureLoaded(string fileName, bool forceFeedback = false)
    {
        if (string.Equals(loadedFileName, fileName, StringComparison.Ordinal))
            return;

        loadedFileName = fileName;
        scene = MatchScene.Empty;
        dirty = false;
        autoSuppressed = false;
        pointPage = 0;
        if (forceFeedback)
        {
            feedback = string.Empty;
        }

        if (fileName.Length == 0)
            return;

        string path = ScenePath(fileName);
        string legacyPath = LegacyScenePath(fileName);
        string? existing = File.Exists(path) ? path : File.Exists(legacyPath) ? legacyPath : null;
        if (existing == null)
        {
            if (forceFeedback)
            {
                feedback = TranslationStrings.ReplayStudio_SceneNoSidecar.LocalizedString;
            }

            return;
        }

        try
        {
            var decoded = MatchSceneCodec.Decode(File.ReadAllText(existing));
            if (decoded == null)
            {
                feedback = TranslationStrings.ReplayStudio_SceneSidecarUnreadable.LocalizedString;
                return;
            }

            scene = decoded;
            // An empty sidecar is meaningful authored input: the user may deliberately delete every
            // point to keep the camera free. Only a missing sidecar gets the automatic director.
            autoSuppressed = decoded.Points.Count == 0;
            if (forceFeedback)
            {
                feedback = TranslationStrings.ReplayStudio_SceneLoaded.Format(scene.Points.Count);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            BAUPlugin.Logger.Error(ex, "ReplayScene");
            feedback = TranslationStrings.ReplayStudio_SceneLoadFailed.LocalizedString;
        }
    }

    private static void Refresh()
    {
        if (surface == null)
            return;

        int automatic = 0;
        foreach (var point in scene.Points)
        {
            if (point.Auto)
            {
                automatic++;
            }
        }

        int manual = scene.Points.Count - automatic;
        string state = followScene
            ? TranslationStrings.ReplayStudio_SceneStatusFollowing.LocalizedString
            : TranslationStrings.ReplayStudio_SceneStatusOff.LocalizedString;
        string unsaved = dirty
            ? TranslationStrings.ReplayStudio_SceneStatusUnsaved.LocalizedString
            : string.Empty;
        if (statusText != null)
        {
            statusText.text = TranslationStrings.ReplayStudio_SceneStatusLine.Format(state, scene.Points.Count, automatic, manual, unsaved);
        }

        OptionsPageWidgets.SetButtonColor(followButton, followScene ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);
        OptionsPageWidgets.SetButtonLabel(followButton, followScene
            ? TranslationStrings.ReplayStudio_SceneFollowing.LocalizedString
            : TranslationStrings.ReplayStudio_SceneFollow.LocalizedString);

        RefreshPointRows();

        int pages = Math.Max(1, (scene.Points.Count + PointRows - 1) / PointRows);
        bool paginated = scene.Points.Count > PointRows;
        SetPagingButton(previousButton, paginated);
        SetPagingButton(nextButton, paginated);
        if (paginated)
        {
            OptionsPageWidgets.SetButtonLabel(previousButton, $"‹ {pointPage + 1}/{pages}");
            OptionsPageWidgets.SetButtonLabel(nextButton, $"{pointPage + 1}/{pages} ›");
        }

        if (feedbackText != null)
        {
            feedbackText.text = feedback;
        }
    }

    private static void RefreshPointRows()
    {
        int count = scene.Points.Count;
        int pages = Math.Max(1, (count + PointRows - 1) / PointRows);
        pointPage = Math.Clamp(pointPage, 0, pages - 1);
        int first = pointPage * PointRows;

        for (int row = 0; row < PointRows; row++)
        {
            int index = first + row;
            bool visible = index < count;
            PointIndices[row] = visible ? index : -1;
            SetPointWidgetVisible(PointButtons[row], visible);
            SetPointWidgetVisible(DeleteButtons[row], visible);
            if (!visible)
                continue;

            var point = scene.Points[index];
            string kind = point.Kind == ScenePointKind.FollowPlayer
                ? TranslationStrings.ReplayStudio_SceneFollowPlayer.Format(PlainPlayerName(point.FollowPlayerId))
                : point.Kind == ScenePointKind.SpeedOnly
                    ? TranslationStrings.ReplayStudio_SceneKindSpeedOnly.LocalizedString
                    : TranslationStrings.ReplayStudio_SceneKindCamera.LocalizedString;
            string auto = point.Auto
                ? TranslationStrings.ReplayStudio_SceneAuto.LocalizedString
                : TranslationStrings.ReplayStudio_SceneManual.LocalizedString;
            string label = TranslationStrings.ReplayStudio_ScenePointRow.Format(ReplayStudioContext.FormatTime(point.TimeMs), kind, point.Zoom.ToString("0.#", CultureInfo.InvariantCulture), point.Speed.ToString("0.#", CultureInfo.InvariantCulture), auto);
            OptionsPageWidgets.SetButtonLabel(PointButtons[row], label);
            OptionsPageWidgets.SetButtonColor(PointButtons[row], point.Auto ? OptionsPageWidgets.IdleColor : OptionsPageWidgets.SelectedColor);
        }
    }

    private static void SetPointWidgetVisible(ToggleButtonBehaviour? button, bool visible)
    {
        if (button != null && button.gameObject.activeSelf != visible)
        {
            button.gameObject.SetActive(visible);
        }
    }

    private static void SetPagingButton(ToggleButtonBehaviour? button, bool visible)
    {
        SetPointWidgetVisible(button, visible);
    }

    private static string PlainPlayerName(byte playerId)
    {
        var record = ReplayStudioIntegration.Control?.Snapshot.Record;
        if (record == null)
            return "?";

        foreach (var player in record.Players)
        {
            if (player.Id == playerId)
                return ReplayStudioContext.EscapeRichText(player.Name);
        }

        return "?";
    }

    private static List<ScenePoint> SortPoints(List<ScenePoint> points)
    {
        // OrderBy is stable, which matters at duplicate timestamps: automatic points yield to manual
        // points through the second key, while otherwise equal points keep their authored order.
        return [.. points.OrderBy(static point => point.TimeMs).ThenBy(static point => point.Auto ? 0 : 1)];
    }

    private static string ScenePath(string fileName)
    {
        // The integration contract names the user-facing sidecar .htscene even though the payload
        // is the Core codec's plain JSON document. Keeping the codec unchanged preserves its tested
        // format while giving replay artifacts one consistent extension family.
        return Path.Combine(MatchHistoryStore.FolderPath, SafeBaseName(fileName) + ".htscene");
    }

    private static string LegacyScenePath(string fileName)
    {
        // Early Core documentation used .scene.json. Read it as a migration input, but never write
        // it again; saving always produces the canonical .htscene file beside the .htmatch.
        return Path.Combine(MatchHistoryStore.FolderPath, SafeBaseName(fileName) + ".scene.json");
    }

    private static string SafeBaseName(string fileName)
    {
        string safe = Path.GetFileName(fileName);
        string baseName = Path.GetFileNameWithoutExtension(safe);
        return baseName.Length == 0 ? "replay" : baseName;
    }
}
