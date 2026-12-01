using System.Text;
using HoryTweaks.Core.MatchHistory.Share;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Generated;
using HoryTweaks.Features.MatchHistory;
using HoryTweaks.Infrastructure.Platform;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Privacy-first sharing overlay of the replay studio. It never reloads match data from disk: the
/// record has already passed the studio's single CanView gate, and sharing transforms only that
/// in-memory immutable copy before writing a new artifact beside the replay.
/// </summary>
internal static class ReplayStudioSharePanel
{
    private const float PanelWidth = 4.9f;
    private const float PanelHeight = 3.55f;

    private static ReplayStudioPanelSurface? surface;
    private static TextMeshPro? feedbackText;
    private static ToggleButtonBehaviour? namesButton;
    private static ToggleButtonBehaviour? chatButton;
    private static bool hideNames = true;
    private static bool hideChat = true;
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
        ReplayStudioScenePanel.ClosePanel();
        if (!EnsurePanel())
            return;

        surface!.SetVisible(true);
        feedback = string.Empty;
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

    internal static void Tick()
    {
        if (surface == null || surface.Root != null)
            return;

        surface = null;
        feedbackText = null;
        namesButton = null;
        chatButton = null;
        feedback = string.Empty;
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
            "SharePanel",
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
            title.text = TranslationStrings.ReplayStudio_ShareTitle.LocalizedString;
        }

        surface.CreateButton("×", new Vector3(2.13f, 1.53f, 0f), 0.28f, ClosePanel);

        var description = surface.CreateText(
            "Description",
            new Vector3(0f, 1.13f, 0f),
            new Vector2(4.45f, 0.48f),
            0.4f,
            TextAlignmentOptions.Center);
        if (description != null)
        {
            description.text = TranslationStrings.ReplayStudio_ShareGuide.LocalizedString;
        }

        namesButton = surface.CreateButton(
            string.Empty,
            new Vector3(-1.05f, 0.66f, 0f),
            1.0f,
            ToggleNames);
        chatButton = surface.CreateButton(
            string.Empty,
            new Vector3(1.05f, 0.66f, 0f),
            1.0f,
            ToggleChat);

        surface.CreateButton(TranslationStrings.ReplayStudio_ShareGenerateFile.LocalizedString, new Vector3(-1.05f, 0.16f, 0f), 1.0f, GenerateShareFile);
        surface.CreateButton(TranslationStrings.ReplayStudio_ShareGenerateHtml.LocalizedString, new Vector3(1.05f, 0.16f, 0f), 1.0f, GenerateHtml);
        surface.CreateButton(TranslationStrings.ReplayStudio_OpenReplayFolder.LocalizedString, new Vector3(0f, -0.31f, 0f), 1.1f, OpenReplayFolder);

        feedbackText = surface.CreateText(
            "Feedback",
            new Vector3(-2.2f, -1.06f, 0f),
            new Vector2(4.4f, 1.12f),
            0.39f,
            TextAlignmentOptions.TopLeft);

        surface.SetVisible(false);
        return true;
    }

    private static void ToggleNames()
    {
        hideNames = !hideNames;
        feedback = hideNames
            ? TranslationStrings.ReplayStudio_ShareNamesWillHide.LocalizedString
            : TranslationStrings.ReplayStudio_ShareNamesWillShow.LocalizedString;
        Refresh();
    }

    private static void ToggleChat()
    {
        hideChat = !hideChat;
        feedback = hideChat
            ? TranslationStrings.ReplayStudio_ShareChatRemoved.LocalizedString
            : TranslationStrings.ReplayStudio_ShareChatIncluded.LocalizedString;
        Refresh();
    }

    private static void GenerateShareFile()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var snapshot = control.Snapshot;
        string path = ArtifactPath(snapshot.FileName, ShareFileCodec.Extension);
        string temporary = path + ".tmp";
        try
        {
            var filtered = MatchAnonymizer.Anonymize(snapshot.Record, hideNames, hideChat);
            byte[] bytes = ShareFileCodec.Write(filtered);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);

            feedback = TranslationStrings.ReplayStudio_ShareCreated.Format(Path.GetFileName(path), FormatSize(bytes.Length));
            if (ShellOpener.TryOpen(Path.GetDirectoryName(path)!, isDirectory: true))
            {
                feedback += "\n" + TranslationStrings.ReplayStudio_ShareOpenedFolder.LocalizedString;
            }
            else
            {
                feedback += "\n" + TranslationStrings.ReplayStudio_ShareOpenFailedCopied.LocalizedString;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            CleanupTemporary(temporary);
            BAUPlugin.Logger.Error(ex, "ReplayShare");
            feedback = TranslationStrings.ReplayStudio_ShareFileFailed.LocalizedString;
        }

        Refresh();
    }

    private static void GenerateHtml()
    {
        var control = ReplayStudioIntegration.Control;
        if (control == null)
            return;

        var snapshot = control.Snapshot;
        string path = ArtifactPath(snapshot.FileName, ".html");
        string temporary = path + ".tmp";
        try
        {
            // Null map art is deliberate here: extracting a perfectly aligned live map capture is a
            // rendering integration of its own. The Core HTML player degrades to its dark positional
            // field without weakening the replay data or privacy contract.
            string html = HtmlShareBuilder.Build(snapshot.Record, null, hideNames, hideChat);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, html, new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);

            feedback = TranslationStrings.ReplayStudio_ShareCreated.Format(Path.GetFileName(path), FormatSize(new FileInfo(path).Length));
            if (ShellOpener.TryOpen(path, isDirectory: false))
            {
                feedback += "\n" + TranslationStrings.ReplayStudio_ShareOpenedHtml.LocalizedString;
            }
            else
            {
                feedback += "\n" + TranslationStrings.ReplayStudio_ShareOpenHtmlFailedCopied.LocalizedString;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            CleanupTemporary(temporary);
            BAUPlugin.Logger.Error(ex, "ReplayShare");
            feedback = TranslationStrings.ReplayStudio_ShareHtmlFailed.LocalizedString;
        }

        Refresh();
    }

    private static void OpenReplayFolder()
    {
        string folder = MatchHistoryStore.FolderPath;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            BAUPlugin.Logger.Error(ex, "ReplayShare");
        }

        feedback = ShellOpener.TryOpen(folder, isDirectory: true)
            ? TranslationStrings.ReplayStudio_ShareOpenedFolder.LocalizedString
            : TranslationStrings.ReplayStudio_ShareOpenFailedCopied.LocalizedString;
        Refresh();
    }

    private static void Refresh()
    {
        if (surface == null)
            return;

        OptionsPageWidgets.SetButtonLabel(namesButton, hideNames
            ? TranslationStrings.ReplayStudio_ShareNamesHidden.LocalizedString
            : TranslationStrings.ReplayStudio_ShareNamesShown.LocalizedString);
        OptionsPageWidgets.SetButtonColor(namesButton, hideNames ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);

        OptionsPageWidgets.SetButtonLabel(chatButton, hideChat
            ? TranslationStrings.ReplayStudio_ShareChatHidden.LocalizedString
            : TranslationStrings.ReplayStudio_ShareChatShown.LocalizedString);
        OptionsPageWidgets.SetButtonColor(chatButton, hideChat ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);

        if (feedbackText != null)
        {
            feedbackText.text = feedback;
        }
    }

    private static string ArtifactPath(string fileName, string extension)
    {
        return Path.Combine(MatchHistoryStore.FolderPath, SafeBaseName(fileName) + extension);
    }

    private static string SafeBaseName(string fileName)
    {
        string safe = Path.GetFileName(fileName);
        string baseName = Path.GetFileNameWithoutExtension(safe);
        return baseName.Length == 0 ? "replay" : baseName;
    }

    private static void CleanupTemporary(string temporary)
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
            // Cleanup is best-effort; the original write error is the actionable failure.
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes >= 1024 * 1024)
        {
            return (bytes / 1024d / 1024d).ToString("0.0") + " MiB";
        }

        if (bytes >= 1024)
        {
            return (bytes / 1024d).ToString("0.0") + " KiB";
        }

        return bytes + " B";
    }
}
