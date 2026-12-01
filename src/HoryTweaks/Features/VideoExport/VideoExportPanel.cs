using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Generated;
using HoryTweaks.Features.Hud;
using HoryTweaks.Features.MatchHistory;
using HoryTweaks.Features.ReplayStudio;
using HoryTweaks.Infrastructure.Platform;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Small in-studio export dialog. It is deliberately built by cloning the existing studio button:
/// the export integration owns no menu chrome, but the placeholder action gives it a live template
/// at exactly the moment the user opens the dialog.
/// </summary>
internal static class VideoExportPanel
{
    private const float ConfigWidth = 5.4f;
    private const float ConfigHeight = 2.9f;
    private const float ProgressWidth = 4.7f;
    private const float ProgressHeight = 0.95f;
    private const int SortingBoost = 80;

    private static GameObject? configRoot;
    private static GameObject? progressRoot;
    private static TextMeshPro? rangeText;
    private static TextMeshPro? statusText;
    private static ToggleButtonBehaviour? presetButton;
    private static ToggleButtonBehaviour? formatButton;
    private static ToggleButtonBehaviour? cancelButton;
    private static ToggleButtonBehaviour? openFolderButton;
    private static ToggleButtonBehaviour? closeButton;
    private static Transform? cachedStagePanel;
    private static string openFolderPath = string.Empty;
    private static bool inputBlockerRegistered;

    private static int startMs;
    private static int endMs;
    private static bool portrait;
    private static int rangePreset;

    /// <summary>Opens the export configuration dialog for the currently open replay.</summary>
    internal static void Open(ReplayStudioSnapshot snapshot)
    {
        // The studio itself is gated before a replay can open; this second check is the privacy
        // boundary for the export path if game state changes while the menu object is still alive.
        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current))
        {
            BetterNotificationManager.Notify(TranslationStrings.ReplayStudio_ExportUnavailableState.LocalizedString, 3f);
            return;
        }

        if (VideoExportRunner.IsRunning)
        {
            BetterNotificationManager.Notify(TranslationStrings.ReplayStudio_ExportAlreadyRunning.LocalizedString, 2.5f);
            return;
        }

        CloseVisualOnly();
        EnsureInputBlocker();

        var match = ReplayStudioContext.MatchRoot();
        var stage = match != null ? match.Find("MapPanel") : null;
        var template = match != null ? ReplayStudioContext.Template(match) : null;
        if (match == null || stage == null || template == null)
        {
            BetterNotificationManager.Notify(TranslationStrings.ReplayStudio_ExportUnavailable.LocalizedString, 3f);
            return;
        }

        cachedStagePanel = stage;

        // The conservative default is the complete match: exporting nothing implicitly is safer
        // than guessing which moment matters. The range button then cycles to current-position clips.
        startMs = 0;
        endMs = Math.Max(snapshot.Record.DurationMs, 1_000);
        portrait = false;
        rangePreset = 2;

        BuildConfig(match, template);
        BuildProgress(match, template);
    }

    /// <summary>Shows the small progress surface below the captured map panel.</summary>
    internal static void ShowProgress(string backendName, int totalFrames)
    {
        if (configRoot != null)
        {
            configRoot.SetActive(false);
        }

        if (progressRoot != null)
        {
            progressRoot.SetActive(true);
        }

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
        }

        if (openFolderButton != null)
        {
            openFolderButton.gameObject.SetActive(false);
        }

        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(false);
        }

        if (statusText != null)
        {
            statusText.text = TranslationStrings.ReplayStudio_ExportPreparing.Format(backendName, totalFrames);
        }
    }

    internal static void UpdateProgress(int writtenFrames, int totalFrames)
    {
        if (statusText == null)
            return;

        int percent = totalFrames <= 0 ? 0 : writtenFrames * 100 / totalFrames;
        statusText.text = TranslationStrings.ReplayStudio_ExportProgress.Format(writtenFrames, totalFrames, percent);
    }

    internal static void ExportSucceeded(string finalPath, string folder)
    {
        openFolderPath = folder;
        if (statusText != null)
        {
            statusText.text = TranslationStrings.ReplayStudio_ExportComplete.Format(finalPath);
        }

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(false);
        }

        if (openFolderButton != null)
        {
            openFolderButton.gameObject.SetActive(true);
        }

        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(true);
        }
    }

    internal static void ExportFailed(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }

        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(false);
        }

        if (openFolderButton != null)
        {
            openFolderButton.gameObject.SetActive(false);
        }

        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(true);
        }
    }

    private static void InitializeRange(ReplayStudioSnapshot snapshot)
    {
        int duration = Math.Max(snapshot.Record.DurationMs, 1_000);
        int now = Math.Clamp((int)snapshot.TimeMs, 0, duration);
        startMs = Math.Max(0, now - 10_000);
        endMs = Math.Min(duration, now + 10_000);
        if (endMs - startMs < 1_000)
        {
            startMs = Math.Max(0, endMs - 1_000);
        }
    }

    private static void BuildConfig(Transform parent, ToggleButtonBehaviour template)
    {
        configRoot = NewModalRoot(parent, "ReplayExportConfig", new Vector3(0f, 0.18f, -7f));
        var root = configRoot.transform;
        CreateBackdrop(root, template, new Vector2(ConfigWidth, ConfigHeight), new Color(0f, 0f, 0f, 0.93f));

        var title = CreateText(root, template, "ExportTitle", new Vector3(0f, 1.16f, -0.02f), new Vector2(4.8f, 0.35f), 0.66f, TextAlignmentOptions.Center);
        if (title != null)
        {
            title.text = $"<color=#ffffbe><b>{TranslationStrings.ReplayStudio_ExportTitle.LocalizedString}</b></color>";
        }

        rangeText = CreateText(root, template, "ExportRange", new Vector3(0f, 0.78f, -0.02f), new Vector2(4.9f, 0.3f), 0.5f, TextAlignmentOptions.Center);

        CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportStartMinus.LocalizedString, new Vector3(-1.72f, 0.38f, -0.02f), 0.42f, () => AdjustStart(-5_000));
        CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportStartPlus.LocalizedString, new Vector3(-0.86f, 0.38f, -0.02f), 0.42f, () => AdjustStart(5_000));
        CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportEndMinus.LocalizedString, new Vector3(0.86f, 0.38f, -0.02f), 0.42f, () => AdjustEnd(-5_000));
        CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportEndPlus.LocalizedString, new Vector3(1.72f, 0.38f, -0.02f), 0.42f, () => AdjustEnd(5_000));

        presetButton = CreateModalButton(root, template, string.Empty, new Vector3(-1.1f, -0.12f, -0.02f), 1.05f, CycleRangePreset);
        formatButton = CreateModalButton(root, template, string.Empty, new Vector3(1.1f, -0.12f, -0.02f), 0.9f, ToggleFormat);
        CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportStart.LocalizedString, new Vector3(0f, -0.67f, -0.02f), 1.0f, StartExport);
        CreateModalButton(root, template, TranslationStrings.ReplayStudio_Close.LocalizedString, new Vector3(0f, -1.16f, -0.02f), 0.62f, Close);

        UpdateLabels();
    }

    private static void BuildProgress(Transform parent, ToggleButtonBehaviour template)
    {
        progressRoot = NewModalRoot(parent, "ReplayExportProgress", new Vector3(0f, -2.78f, -7f));
        progressRoot.SetActive(false);
        var root = progressRoot.transform;
        CreateBackdrop(root, template, new Vector2(ProgressWidth, ProgressHeight), new Color(0f, 0f, 0f, 0.9f));

        statusText = CreateText(root, template, "ExportStatus", new Vector3(0f, 0.18f, -0.02f), new Vector2(4.35f, 0.42f), 0.43f, TextAlignmentOptions.Center);
        cancelButton = CreateModalButton(root, template, TranslationStrings.ReplayStudio_ExportCancel.LocalizedString, new Vector3(0f, -0.21f, -0.02f), 0.55f, VideoExportRunner.CancelActive);
        openFolderButton = CreateModalButton(root, template, TranslationStrings.MatchHistory_OpenFolder.LocalizedString, new Vector3(-0.72f, -0.21f, -0.02f), 0.72f, OpenFolder);
        closeButton = CreateModalButton(root, template, TranslationStrings.ReplayStudio_Close.LocalizedString, new Vector3(0.72f, -0.21f, -0.02f), 0.52f, Close);
        openFolderButton?.gameObject.SetActive(false);
        closeButton?.gameObject.SetActive(false);
    }

    private static GameObject NewModalRoot(Transform parent, string name, Vector3 localPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static void CreateBackdrop(Transform parent, ToggleButtonBehaviour template, Vector2 size, Color color)
    {
        var go = new GameObject("Backdrop")
        {
            layer = template.gameObject.layer
        };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = ReplayStudioSprites.Square();
        renderer.color = color;
        if (template.Background != null)
        {
            renderer.sortingLayerID = template.Background.sortingLayerID;
            renderer.sortingOrder = template.Background.sortingOrder + SortingBoost - 5;
        }
    }

    private static TextMeshPro? CreateText(Transform parent, ToggleButtonBehaviour template, string name, Vector3 position, Vector2 size, float fontScale, TextAlignmentOptions alignment)
    {
        var text = OptionsPageWidgets.CreateText(parent, template, name, position, size, fontScale, alignment);
        if (text != null)
        {
            RaiseSorting(text.gameObject, template);
        }

        return text;
    }

    private static ToggleButtonBehaviour? CreateModalButton(Transform parent, ToggleButtonBehaviour template, string label, Vector3 position, float widthScale, Action onClick)
    {
        var button = OptionsPageWidgets.CreateButton(parent, template, label, position, widthScale, onClick);
        if (button != null)
        {
            RaiseSorting(button.gameObject, template);
        }

        return button;
    }

    private static void RaiseSorting(GameObject go, ToggleButtonBehaviour template)
    {
        int baseOrder = template.Background != null ? template.Background.sortingOrder : 0;
        foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (template.Background != null)
            {
                renderer.sortingLayerID = template.Background.sortingLayerID;
            }

            renderer.sortingOrder = baseOrder + SortingBoost + Mathf.Max(0, renderer.sortingOrder - baseOrder);
        }
    }

    private static void AdjustStart(int deltaMs)
    {
        var control = ReplayStudioIntegration.Control;
        int duration = control?.Snapshot.Record.DurationMs ?? int.MaxValue;
        startMs = Math.Clamp(startMs + deltaMs, 0, Math.Max(0, duration - 1_000));
        if (endMs - startMs < 1_000)
        {
            endMs = Math.Min(duration, startMs + 1_000);
        }

        rangePreset = -1;
        UpdateLabels();
    }

    private static void AdjustEnd(int deltaMs)
    {
        var control = ReplayStudioIntegration.Control;
        int duration = control?.Snapshot.Record.DurationMs ?? int.MaxValue;
        endMs = Math.Clamp(endMs + deltaMs, Math.Min(startMs + 1_000, duration), duration);
        rangePreset = -1;
        UpdateLabels();
    }

    private static void CycleRangePreset()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var snapshot = control.Snapshot;
        rangePreset = (rangePreset + 1) % 3;
        if (rangePreset == 0)
        {
            InitializeRange(snapshot);
        }
        else if (rangePreset == 1)
        {
            int now = Math.Clamp((int)snapshot.TimeMs, 0, snapshot.Record.DurationMs);
            startMs = Math.Max(0, now - 30_000);
            endMs = Math.Min(snapshot.Record.DurationMs, now + 30_000);
        }
        else
        {
            startMs = 0;
            endMs = snapshot.Record.DurationMs;
        }

        if (endMs - startMs < 1_000)
        {
            startMs = Math.Max(0, endMs - 1_000);
        }

        UpdateLabels();
    }

    private static void ToggleFormat()
    {
        portrait = !portrait;
        UpdateLabels();
    }

    private static void UpdateLabels()
    {
        if (rangeText != null)
        {
            rangeText.text = TranslationStrings.ReplayStudio_ExportRangeLine.Format(FormatTime(startMs), FormatTime(endMs), FormatTime(endMs - startMs)); // TODO(integration): localize
        }

        if (presetButton != null)
        {
            string label = rangePreset switch
            {
                0 => TranslationStrings.ReplayStudio_ExportRangeClip.LocalizedString,
                1 => TranslationStrings.ReplayStudio_ExportRangeThirty.LocalizedString,
                2 => TranslationStrings.ReplayStudio_ExportRangeFull.LocalizedString,
                _ => TranslationStrings.ReplayStudio_ExportRangeCustom.LocalizedString
            };
            OptionsPageWidgets.SetButtonLabel(presetButton, label);
        }

        if (formatButton != null)
        {
            OptionsPageWidgets.SetButtonLabel(formatButton, portrait
                ? TranslationStrings.ReplayStudio_ExportFormat916.LocalizedString
                : TranslationStrings.ReplayStudio_ExportFormat169.LocalizedString);
        }
    }

    private static void StartExport()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null || cachedStagePanel == null)
        {
            Close();
            return;
        }

        int width = portrait ? 1080 : 1920;
        int height = portrait ? 1920 : 1080;
        var options = new VideoExportOptions(startMs, endMs, portrait, width, height, 30);
        if (!VideoExportRunner.Start(control, cachedStagePanel, control.Snapshot.FileName, options, out string error))
        {
            if (statusText != null)
            {
                statusText.text = error;
            }

            BetterNotificationManager.Notify(error, 3f);
        }
    }

    private static void OpenFolder()
    {
        if (!string.IsNullOrWhiteSpace(openFolderPath) && !ShellOpener.TryOpen(openFolderPath, isDirectory: true))
        {
            BetterNotificationManager.Notify(TranslationStrings.ReplayStudio_ExportOpenFolderFailed.LocalizedString, 2.5f);
        }
    }

    private static void Close()
    {
        if (VideoExportRunner.IsRunning)
        {
            VideoExportRunner.CancelActive();
        }

        CloseVisualOnly();
    }

    private static void CloseVisualOnly()
    {
        if (configRoot != null)
        {
            UnityEngine.Object.Destroy(configRoot);
        }

        if (progressRoot != null)
        {
            UnityEngine.Object.Destroy(progressRoot);
        }

        configRoot = null;
        progressRoot = null;
        rangeText = null;
        statusText = null;
        presetButton = null;
        formatButton = null;
        cancelButton = null;
        openFolderButton = null;
        closeButton = null;
        cachedStagePanel = null;
        openFolderPath = string.Empty;
    }

    private static void EnsureInputBlocker()
    {
        if (inputBlockerRegistered)
            return;

        inputBlockerRegistered = true;
        ReplayStudioIntegration.RegisterInputBlocker(BlocksScreenPoint);
    }

    private static bool BlocksScreenPoint(Vector3 screenPosition)
    {
        return Blocks(configRoot, screenPosition, ConfigWidth, ConfigHeight)
            || Blocks(progressRoot, screenPosition, ProgressWidth, ProgressHeight);
    }

    private static bool Blocks(GameObject? root, Vector3 screenPosition, float width, float height)
    {
        if (root == null || !root.activeInHierarchy)
            return false;

        return ReplayStudioInput.TryGetScreenLocal(screenPosition, root.transform, out var local)
            && Mathf.Abs(local.x) <= width * 0.5f
            && Mathf.Abs(local.y) <= height * 0.5f;
    }

    private static string FormatTime(int ms)
    {
        int seconds = Math.Max(ms, 0) / 1000;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
