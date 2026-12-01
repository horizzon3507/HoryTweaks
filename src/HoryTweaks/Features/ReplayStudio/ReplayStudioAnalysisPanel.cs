using System.Globalization;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using HoryTweaks.Core.MatchHistory.Share;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Generated;
using HoryTweaks.Utilities;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Investigation overlay of the replay studio. All expensive forensic reconstruction is cached per
/// immutable replay record, while the panel itself is only a visibility toggle over the live studio:
/// opening or closing it therefore never resets playback or touches Unity objects owned by the menu.
/// </summary>
internal static class ReplayStudioAnalysisPanel
{
    private const float PanelWidth = 4.9f;
    private const float PanelHeight = 3.55f;
    private const int RowCount = 5;
    private const int SlotCount = 3;
    private const int HeatmapCols = 28;
    private const int HeatmapRows = 16;

    private enum AnalysisTab
    {
        Alibi = 0,
        Votes = 1,
        Summary = 2,
        Heatmap = 3
    }

    private static readonly ToggleButtonBehaviour?[] TabButtons = new ToggleButtonBehaviour?[4];
    private static readonly ToggleButtonBehaviour?[] RowButtons = new ToggleButtonBehaviour?[RowCount];
    private static readonly ToggleButtonBehaviour?[] SlotButtons = new ToggleButtonBehaviour?[SlotCount];
    private static readonly int[] RowIndices = new int[RowCount];
    private static readonly Dictionary<HeatmapKind, HeatmapGrid> HeatmapCache = [];
    private static readonly ReplayStudioHeatmapOverlay HeatmapOverlay = new();

    private static ReplayStudioPanelSurface? surface;
    private static TextMeshPro? subheaderText;
    private static TextMeshPro? detailText;
    private static TextMeshPro? feedbackText;
    private static AnalysisTab currentTab;
    private static int itemPage;
    private static int selectedAlibi;
    private static int selectedMeeting;
    private static bool copyHideNames = true;
    private static string feedback = string.Empty;

    private static MatchRecord? cacheRecord;
    private static Dictionary<byte, MatchPlayer>? playersById;
    private static IReadOnlyList<AlibiReport>? alibiReports;
    private static VoteReport? voteReport;
    private static HighlightReport? highlightReport;

    /// <summary>
    /// Toggles the analysis overlay. Opening one integration closes the others because all three use
    /// the same screen real estate and their simultaneous input-blocking rectangles would be confusing.
    /// </summary>
    internal static void Toggle(ReplayStudioSnapshot snapshot)
    {
        bool open = surface == null || surface.Root == null || !surface.Root.activeSelf;
        if (!open)
        {
            ClosePanel();
            return;
        }

        ReplayStudioScenePanel.ClosePanel();
        ReplayStudioSharePanel.ClosePanel();
        if (!EnsurePanel())
            return;

        EnsureCache(snapshot.Record);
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
    /// Performs only lifetime maintenance. Analysis content is static for an immutable record, so the
    /// per-frame studio path deliberately does not rebuild forensic reports or allocate display strings.
    /// </summary>
    internal static void Tick()
    {
        if (surface != null && surface.Root == null)
        {
            surface = null;
            subheaderText = null;
            detailText = null;
            feedbackText = null;
            cacheRecord = null;
            playersById = null;
            alibiReports = null;
            voteReport = null;
            highlightReport = null;
            HeatmapCache.Clear();
            feedback = string.Empty;
        }

        if (HeatmapOverlay.VisibleKind != null && !HeatmapOverlay.IsVisible)
        {
            HeatmapOverlay.Clear();
        }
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
            "AnalysisPanel",
            new Vector3(0f, 0.08f, -6.35f),
            PanelWidth,
            PanelHeight);
        if (surface == null)
            return false;

        surface.CreateText(
            "Title",
            new Vector3(0f, 1.55f, 0f),
            new Vector2(3.7f, 0.3f),
            0.58f,
            TextAlignmentOptions.Center)!.text = TranslationStrings.ReplayStudio_AnalysisTitle.LocalizedString;

        surface.CreateButton("×", new Vector3(2.13f, 1.53f, 0f), 0.28f, ClosePanel);

        CreateTabButton(0, TranslationStrings.ReplayStudio_AnalysisAlibi.LocalizedString, -1.65f);
        CreateTabButton(1, TranslationStrings.ReplayStudio_AnalysisVotes.LocalizedString, -0.55f);
        CreateTabButton(2, TranslationStrings.ReplayStudio_AnalysisSummary.LocalizedString, 0.55f);
        CreateTabButton(3, TranslationStrings.ReplayStudio_AnalysisHeatmap.LocalizedString, 1.65f);

        subheaderText = surface.CreateText(
            "Subheader",
            new Vector3(0f, 0.94f, 0f),
            new Vector2(4.55f, 0.27f),
            0.4f,
            TextAlignmentOptions.Center);

        for (int i = 0; i < RowCount; i++)
        {
            int row = i;
            RowButtons[i] = surface.CreateButton(
                string.Empty,
                new Vector3(0f, 0.66f - i * 0.29f, 0f),
                2.18f,
                () => SelectRow(row));
            RowIndices[i] = -1;
        }

        detailText = surface.CreateText(
            "Details",
            new Vector3(-2.22f, -1.0f, 0f),
            new Vector2(4.44f, 0.72f),
            0.37f,
            TextAlignmentOptions.TopLeft);

        for (int i = 0; i < SlotCount; i++)
        {
            int slot = i;
            SlotButtons[i] = surface.CreateButton(
                string.Empty,
                new Vector3(-1.45f + i * 1.45f, -1.43f, 0f),
                0.68f,
                () => ActivateSlot(slot));
        }

        feedbackText = surface.CreateText(
            "Feedback",
            new Vector3(0f, -1.65f, 0f),
            new Vector2(4.55f, 0.18f),
            0.34f,
            TextAlignmentOptions.Center);

        surface.SetVisible(false);
        return true;
    }

    private static void CreateTabButton(int index, string label, float x)
    {
        TabButtons[index] = surface!.CreateButton(label, new Vector3(x, 1.19f, 0f), 0.72f, () => SelectTab((AnalysisTab)index));
    }

    private static void EnsureCache(MatchRecord record)
    {
        if (ReferenceEquals(cacheRecord, record))
            return;

        cacheRecord = record;
        playersById = new Dictionary<byte, MatchPlayer>(record.Players.Count);
        foreach (var player in record.Players)
        {
            playersById[player.Id] = player;
        }

        alibiReports = null;
        voteReport = null;
        highlightReport = null;
        HeatmapCache.Clear();
        selectedAlibi = 0;
        selectedMeeting = 0;
        itemPage = 0;
        feedback = string.Empty;
        HeatmapOverlay.Clear();
    }

    private static void SelectTab(AnalysisTab tab)
    {
        if (currentTab != tab)
        {
            currentTab = tab;
            itemPage = 0;
        }

        Refresh();
    }

    private static void SelectRow(int row)
    {
        if (row < 0 || row >= RowCount)
            return;

        int index = RowIndices[row];
        if (index < 0)
            return;

        switch (currentTab)
        {
            case AnalysisTab.Alibi:
                selectedAlibi = index;
                Refresh();
                break;

            case AnalysisTab.Votes:
                selectedMeeting = index;
                Refresh();
                break;

            case AnalysisTab.Summary:
                var segments = Highlights().BestSegments;
                if (index < segments.Count)
                {
                    SeekAndClose(segments[index].StartMs);
                }

                break;

            case AnalysisTab.Heatmap:
                ApplyHeatmapMode(index);
                Refresh();
                break;
        }
    }

    private static void ActivateSlot(int slot)
    {
        switch (currentTab)
        {
            case AnalysisTab.Alibi:
                if (slot is 0 or 1)
                {
                    ChangePage(slot == 0 ? -1 : 1, Alibi().Count);
                }
                else if (slot == 2 && selectedAlibi < Alibi().Count)
                {
                    SeekAndClose(Alibi()[selectedAlibi].TimeMs);
                }

                break;

            case AnalysisTab.Votes:
                if (slot is 0 or 1)
                {
                    ChangePage(slot == 0 ? -1 : 1, Votes().Meetings.Count);
                }
                else if (slot == 2 && selectedMeeting < Votes().Meetings.Count)
                {
                    SeekAndClose(Votes().Meetings[selectedMeeting].StartTimeMs);
                }

                break;

            case AnalysisTab.Summary:
                if (slot == 0)
                {
                    CopyChapters();
                }
                else if (slot == 1)
                {
                    CopyMarks();
                }
                else if (slot == 2)
                {
                    copyHideNames = !copyHideNames;
                    feedback = copyHideNames
                        ? TranslationStrings.ReplayStudio_ShareNamesWillHide.LocalizedString
                        : TranslationStrings.ReplayStudio_ShareNamesWillShow.LocalizedString;
                }

                Refresh();
                break;

        }
    }

    private static void ChangePage(int delta, int count)
    {
        int pages = Math.Max(1, (count + RowCount - 1) / RowCount);
        itemPage = (itemPage + delta + pages) % pages;
        Refresh();
    }

    private static void Refresh()
    {
        if (surface == null || cacheRecord == null)
            return;

        for (int i = 0; i < TabButtons.Length; i++)
        {
            OptionsPageWidgets.SetButtonColor(TabButtons[i], (AnalysisTab)i == currentTab ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);
        }

        switch (currentTab)
        {
            case AnalysisTab.Alibi:
                RefreshAlibi();
                break;
            case AnalysisTab.Votes:
                RefreshVotes();
                break;
            case AnalysisTab.Summary:
                RefreshSummary();
                break;
            case AnalysisTab.Heatmap:
                RefreshHeatmap();
                break;
        }

        if (feedbackText != null)
        {
            feedbackText.text = feedback;
        }
    }

    private static void RefreshAlibi()
    {
        var reports = Alibi();
        int count = reports.Count;
        ConfigureRows(count, index =>
        {
            var report = reports[index];
            return $"{ReplayStudioContext.FormatTime(report.TimeMs)} · {PlainPlayerName(report.VictimId)}";
        }, count == 0 ? -1 : selectedAlibi);

        if (count == 0)
        {
            SetSubheader(TranslationStrings.ReplayStudio_NoKills.LocalizedString);
            SetDetail(TranslationStrings.ReplayStudio_AlibiEmpty.LocalizedString);
            ConfigureSlots();
            return;
        }

        selectedAlibi = Math.Clamp(selectedAlibi, 0, count - 1);
        var selected = reports[selectedAlibi];
        SetSubheader(TranslationStrings.ReplayStudio_AlibiPage.Format(selectedAlibi + 1, count, itemPage + 1, Math.Max(1, (count + RowCount - 1) / RowCount)));

        string room = selected.RoomName != null
            ? ReplayStudioContext.EscapeRichText(selected.RoomName)
            : TranslationStrings.ReplayStudio_CorridorOrUnknown.LocalizedString;
        string alone = selected.AloneWithVictim
            ? "\n<color=#ff8066><b>" + TranslationStrings.ReplayStudio_AlibiNoAlibi.LocalizedString + "</b></color>"
            : string.Empty;

        SetDetail(
            TranslationStrings.ReplayStudio_AlibiVictimLine.Format(PlayerText(selected.VictimId), "<b>" + room + "</b>", PlayerText(selected.KillerId)) + "\n" +
            $"<color=#ff8066>{TranslationStrings.ReplayStudio_SameRoom.LocalizedString}</color> {PlayerList(selected.SameRoom)}\n" +
            $"<color=#ffd166>{TranslationStrings.ReplayStudio_Nearby.LocalizedString}</color> {PlayerList(selected.Nearby)}\n" +
            $"<color=#9bd7ff>{TranslationStrings.ReplayStudio_FarAway.LocalizedString}</color> {PlayerList(selected.FarAway)}" +
            alone);

        ConfigureSlots(
            (0, "‹", true, false),
            (1, "›", true, false),
            (2, TranslationStrings.ReplayStudio_GoToMoment.LocalizedString, true, false));
    }

    private static void RefreshVotes()
    {
        var report = Votes();
        int count = report.Meetings.Count;
        ConfigureRows(count, index =>
        {
            var meeting = report.Meetings[index];
            string kind = meeting.Kind == MatchEventKind.BodyReport ? TranslationStrings.ReplayStudio_MeetingKindReport.LocalizedString : TranslationStrings.ReplayStudio_MeetingKindButton.LocalizedString;
            return TranslationStrings.ReplayStudio_MeetingHeader.Format(ReplayStudioContext.FormatTime(meeting.StartTimeMs), index + 1, kind);
        }, count == 0 ? -1 : selectedMeeting);

        if (count == 0)
        {
            SetSubheader(TranslationStrings.ReplayStudio_NoMeetings.LocalizedString);
            SetDetail(TranslationStrings.ReplayStudio_VotesEmpty.LocalizedString);
            ConfigureSlots();
            return;
        }

        selectedMeeting = Math.Clamp(selectedMeeting, 0, count - 1);
        var selected = report.Meetings[selectedMeeting];
        SetSubheader(TranslationStrings.ReplayStudio_VotesPage.Format(selectedMeeting + 1, count, itemPage + 1, Math.Max(1, (count + RowCount - 1) / RowCount)));
        SetDetail(BuildMeetingDetail(selected, report));
        ConfigureSlots(
            (0, "‹", true, false),
            (1, "›", true, false),
            (2, TranslationStrings.ReplayStudio_GoToMeeting.LocalizedString, true, false));
    }

    private static void RefreshSummary()
    {
        var report = Highlights();
        var segments = report.BestSegments;
        ConfigureRows(segments.Count, index =>
        {
            var segment = segments[index];
            return $"{ReplayStudioContext.FormatTime(segment.StartMs)}–{ReplayStudioContext.FormatTime(segment.EndMs)} · {HighlightLabel(segment.Label)} · {segment.Score.ToString("0.0", CultureInfo.InvariantCulture)}";
        }, -1);

        string verdict = report.Verdict switch
        {
            HighlightVerdict.NothingWorth => TranslationStrings.ReplayStudio_ScoreNotWorth.LocalizedString,
            HighlightVerdict.ShortClip => TranslationStrings.ReplayStudio_ScoreCutShort.LocalizedString,
            HighlightVerdict.LongVideo => TranslationStrings.ReplayStudio_ScoreLongVideo.LocalizedString,
            _ => TranslationStrings.ReplayStudio_ScoreLongAndShort.LocalizedString
        };

        var chapters = ChapterAnalysis.Build(cacheRecord!, copyHideNames, out bool meetsMinimum);
        string chapterState = meetsMinimum
            ? TranslationStrings.ReplayStudio_ChaptersReady.Format(chapters.Count)
            : TranslationStrings.ReplayStudio_ScoreChaptersFew.Format(chapters.Count, ChapterAnalysis.YouTubeMinimumChapters);

        SetSubheader(TranslationStrings.ReplayStudio_ScoreLine.Format(report.Score.ToString("0.0", CultureInfo.InvariantCulture), verdict));
        SetDetail(
            $"{chapterState}\n" +
            TranslationStrings.ReplayStudio_ScoreHint.LocalizedString);

        ConfigureSlots(
            (0, TranslationStrings.ReplayStudio_CopyChapters.LocalizedString, true, false),
            (1, TranslationStrings.ReplayStudio_CopyMarks.LocalizedString, true, false),
            (2, copyHideNames ? TranslationStrings.ReplayStudio_ShareNamesHidden.LocalizedString : TranslationStrings.ReplayStudio_ShareNamesShown.LocalizedString, true, copyHideNames));
    }

    private static void RefreshHeatmap()
    {
        // The heat modes use the full-height row list rather than five compressed action buttons:
        // every choice remains readable, and the selected row is the toggle state.
        ConfigureRows(5, HeatmapModeName, SelectedHeatmapMode());
        SetSubheader(TranslationStrings.ReplayStudio_HeatmapHint.LocalizedString);

        if (HeatmapOverlay.VisibleKind is HeatmapKind kind && HeatmapCache.TryGetValue(kind, out var grid))
        {
            int total = 0;
            foreach (int count in grid.Cells)
            {
                total += count;
            }

            SetDetail(TranslationStrings.ReplayStudio_HeatmapStats.Format(HeatmapName(kind), total, grid.Max));
        }
        else
        {
            SetDetail(TranslationStrings.ReplayStudio_HeatmapGuide.LocalizedString);
        }

        ConfigureSlots();
    }

    private static void ConfigureRows(int count, Func<int, string> label, int selectedIndex)
    {
        int pages = Math.Max(1, (count + RowCount - 1) / RowCount);
        itemPage = Math.Clamp(itemPage, 0, pages - 1);
        int first = itemPage * RowCount;

        for (int row = 0; row < RowCount; row++)
        {
            int index = first + row;
            bool visible = index < count;
            RowIndices[row] = visible ? index : -1;
            var button = RowButtons[row];
            if (button == null)
                continue;

            if (button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
            }

            if (!visible)
                continue;

            OptionsPageWidgets.SetButtonLabel(button, label(index));
            OptionsPageWidgets.SetButtonColor(button, index == selectedIndex ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);
        }
    }

    private static void ConfigureSlots(params (int Slot, string Label, bool Visible, bool Selected)[] entries)
    {
        for (int slot = 0; slot < SlotCount; slot++)
        {
            bool visible = false;
            string label = string.Empty;
            bool selected = false;
            foreach (var entry in entries)
            {
                if (entry.Slot != slot)
                    continue;

                visible = entry.Visible;
                label = entry.Label;
                selected = entry.Selected;
                break;
            }

            var button = SlotButtons[slot];
            if (button == null)
                continue;

            if (button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
            }

            if (!visible)
                continue;

            OptionsPageWidgets.SetButtonLabel(button, label);
            OptionsPageWidgets.SetButtonColor(button, selected ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);
        }
    }

    private static string BuildMeetingDetail(VoteMeeting meeting, VoteReport report)
    {
        string opener = meeting.Kind == MatchEventKind.BodyReport
            ? TranslationStrings.ReplayStudio_VoteReported.Format(PlayerText(meeting.Initiator), PlayerText(meeting.ReportedBody))
            : TranslationStrings.ReplayStudio_VotePressedButton.Format(PlayerText(meeting.Initiator));

        string result;
        if (!meeting.ResultRecorded)
        {
            result = TranslationStrings.ReplayStudio_ResultNotRecorded.LocalizedString;
        }
        else if (meeting.Ejected != MatchIds.Unknown)
        {
            string role = meeting.EjectedWasImpostor == true
                ? TranslationStrings.ReplayStudio_RoleImpostor.LocalizedString
                : meeting.EjectedWasImpostor == false
                    ? TranslationStrings.ReplayStudio_RoleInnocent.LocalizedString
                    : TranslationStrings.ReplayStudio_UnknownRole.LocalizedString;
            result = TranslationStrings.ReplayStudio_VoteEjected.Format(PlayerText(meeting.Ejected), role);
        }
        else if (meeting.Tie)
        {
            result = TranslationStrings.MatchHistory_Event_Tie.LocalizedString;
        }
        else
        {
            result = TranslationStrings.ReplayStudio_VoteNobodyEjected.LocalizedString;
        }

        var lines = new List<string>
        {
            $"{opener} · {result}"
        };

        if (!meeting.HasVoteData)
        {
            lines.Add(TranslationStrings.ReplayStudio_NoVoteData.LocalizedString);
        }
        else
        {
            int shown = 0;
            foreach (var vote in meeting.Votes)
            {
                if (shown >= 7)
                {
                    lines.Add(TranslationStrings.ReplayStudio_VoteMoreVotes.Format(meeting.Votes.Count - shown));
                    break;
                }

                lines.Add($"{PlayerText(vote.Actor)} → {VoteTargetText(vote.Target)} · {VerdictText(vote.Verdict)}");
                shown++;
            }
        }

        lines.Add(BuildDeceptionRanking(report));
        return string.Join("\n", lines);
    }

    private static string BuildDeceptionRanking(VoteReport report)
    {
        var ranked = new List<VoteDeceptionReport>(report.Deception);
        ranked.Sort(static (a, b) =>
        {
            int induced = b.WrongVotesInduced.CompareTo(a.WrongVotesInduced);
            return induced != 0 ? induced : b.WrongVotesCommitted.CompareTo(a.WrongVotesCommitted);
        });

        int shown = 0;
        var parts = new List<string>();
        foreach (var entry in ranked)
        {
            if (entry.WrongVotesCommitted == 0 && entry.WrongVotesInduced <= 0.0)
                continue;

            parts.Add($"{PlayerText(entry.PlayerId)} +{entry.WrongVotesInduced.ToString("0.#", CultureInfo.InvariantCulture)}/-{entry.WrongVotesCommitted}");
            shown++;
            if (shown == 3)
                break;
        }

        if (parts.Count == 0)
        {
            return TranslationStrings.ReplayStudio_VoteDeceptionEmpty.LocalizedString;
        }

        return TranslationStrings.ReplayStudio_VoteDeception.Format(string.Join(" · ", parts));
    }

    private static void CopyChapters()
    {
        if (cacheRecord == null)
            return;

        var chapters = ChapterAnalysis.Build(cacheRecord, copyHideNames, out _);
        GUIUtility.systemCopyBuffer = ChapterAnalysis.FormatChapters(chapters);
        feedback = chapters.Count == 0
            ? TranslationStrings.ReplayStudio_NoChapters.LocalizedString
            : TranslationStrings.ReplayStudio_ChaptersCopied.Format(chapters.Count);
    }

    private static void CopyMarks()
    {
        if (cacheRecord == null)
            return;

        // Marks are copied outside the machine only by explicit user action, so the panel's privacy
        // choice must apply to them too. Anonymizing a copy first keeps the original replay untouched.
        var source = copyHideNames ? MatchAnonymizer.Anonymize(cacheRecord, hideNames: true, hideChat: false) : cacheRecord;
        var marks = MarkAnalysis.Build(source);
        var localMarks = new List<Mark>(marks.Count);
        foreach (var mark in marks)
        {
            localMarks.Add(mark with { WallClockUtc = mark.WallClockUtc.ToLocalTime() });
        }

        GUIUtility.systemCopyBuffer = MarkAnalysis.FormatMarks(localMarks);
        feedback = localMarks.Count == 0
            ? TranslationStrings.ReplayStudio_NoMarks.LocalizedString
            : TranslationStrings.ReplayStudio_MarksCopied.Format(localMarks.Count);
    }

    private static void ApplyHeatmapMode(int mode)
    {
        if (mode == 0)
        {
            HeatmapOverlay.Hide();
            feedback = TranslationStrings.ReplayStudio_HeatmapOff.LocalizedString;
            return;
        }

        var kind = mode switch
        {
            1 => HeatmapKind.Deaths,
            2 => HeatmapKind.MeetingCalls,
            3 => HeatmapKind.Idle,
            _ => HeatmapKind.TaskWork
        };

        if (cacheRecord == null)
            return;

        if (!HeatmapCache.TryGetValue(kind, out var grid))
        {
            grid = HeatmapAnalysis.Build(cacheRecord, kind, HeatmapCols, HeatmapRows);
            HeatmapCache[kind] = grid;
        }

        var matchRoot = ReplayStudioContext.MatchRoot();
        var markers = matchRoot != null ? ReplayStudioContext.Markers(matchRoot) : null;
        var template = matchRoot != null ? ReplayStudioContext.Template(matchRoot) : null;
        if (markers == null || template == null)
        {
            feedback = TranslationStrings.ReplayStudio_HeatmapNoMap.LocalizedString;
            return;
        }

        int sortingLayer = template.Background != null ? template.Background.sortingLayerID : 0;
        int sortingOrder = (template.Background != null ? template.Background.sortingOrder : 0) + 2;
        bool shown = HeatmapOverlay.Show(grid, kind, cacheRecord, markers, template.gameObject.layer, sortingLayer, sortingOrder);
        feedback = shown
            ? TranslationStrings.ReplayStudio_HeatmapVisible.Format(HeatmapName(kind))
            : TranslationStrings.ReplayStudio_HeatmapNoSamples.Format(HeatmapName(kind));
    }

    private static void SeekAndClose(int timeMs)
    {
        ReplayStudioIntegration.Control?.Seek(timeMs);
        ClosePanel();
    }

    private static IReadOnlyList<AlibiReport> Alibi()
    {
        return alibiReports ??= AlibiAnalysis.Build(cacheRecord!);
    }

    private static VoteReport Votes()
    {
        return voteReport ??= VoteAnalysis.Build(cacheRecord!);
    }

    private static HighlightReport Highlights()
    {
        return highlightReport ??= HighlightAnalysis.Build(cacheRecord!);
    }

    private static void SetSubheader(string value)
    {
        if (subheaderText != null)
        {
            subheaderText.text = value;
        }
    }

    private static void SetDetail(string value)
    {
        if (detailText != null)
        {
            detailText.text = value;
        }
    }

    private static string PlayerList(IReadOnlyList<byte> ids)
    {
        if (ids.Count == 0)
            return TranslationStrings.ReplayStudio_None.LocalizedString;

        var parts = new List<string>(ids.Count);
        foreach (byte id in ids)
        {
            parts.Add(PlayerText(id));
        }

        return string.Join(", ", parts);
    }

    private static string VoteTargetText(byte target)
    {
        return target switch
        {
            MatchIds.Skipped => TranslationStrings.ReplayStudio_VoteSkipped.LocalizedString,
            MatchIds.Missed => TranslationStrings.ReplayStudio_VoteMissed.LocalizedString,
            MatchIds.DeadVote => TranslationStrings.ReplayStudio_VoteDead.LocalizedString,
            _ => PlayerText(target)
        };
    }

    private static string VerdictText(VoteVerdict verdict)
    {
        return verdict switch
        {
            VoteVerdict.HitImpostor => TranslationStrings.ReplayStudio_VoteHitImpostor.LocalizedString,
            VoteVerdict.VotedInnocent => TranslationStrings.ReplayStudio_VoteInnocent.LocalizedString,
            VoteVerdict.Skipped => TranslationStrings.ReplayStudio_VoteSkipped.LocalizedString,
            VoteVerdict.NotVoted => TranslationStrings.ReplayStudio_VoteNone.LocalizedString,
            _ => TranslationStrings.ReplayStudio_Unknown.LocalizedString
        };
    }

    private static int SelectedHeatmapMode()
    {
        return HeatmapOverlay.VisibleKind switch
        {
            null => 0,
            HeatmapKind.Deaths => 1,
            HeatmapKind.MeetingCalls => 2,
            HeatmapKind.Idle => 3,
            _ => 4
        };
    }

    private static string HighlightLabel(string label)
    {
        return label switch
        {
            "death-short" => TranslationStrings.ReplayStudio_ScenePresetDeathShort.LocalizedString,
            "report-reaction" => TranslationStrings.ReplayStudio_ScenePresetReportReaction.LocalizedString,
            "final-stretch" => TranslationStrings.ReplayStudio_ScenePresetFinalStretch.LocalizedString,
            "ejection" => TranslationStrings.ReplayStudio_KindEjection.LocalizedString,
            "critical-sabotage" => TranslationStrings.ReplayStudio_KindCriticalSabotage.LocalizedString,
            _ => label
        };
    }

    private static string HeatmapModeName(int mode)
    {
        return mode switch
        {
            0 => TranslationStrings.ReplayStudio_HeatmapOff.LocalizedString,
            1 => TranslationStrings.ReplayStudio_HeatmapDeaths.LocalizedString,
            2 => TranslationStrings.ReplayStudio_HeatmapMeetings.LocalizedString,
            3 => TranslationStrings.ReplayStudio_HeatmapIdle.LocalizedString,
            _ => TranslationStrings.Tasks.LocalizedString
        };
    }

    private static string HeatmapName(HeatmapKind kind)
    {
        return kind switch
        {
            HeatmapKind.Deaths => TranslationStrings.ReplayStudio_HeatmapDeaths.LocalizedString,
            HeatmapKind.MeetingCalls => TranslationStrings.ReplayStudio_HeatmapMeetings.LocalizedString,
            HeatmapKind.Idle => TranslationStrings.ReplayStudio_HeatmapIdle.LocalizedString,
            HeatmapKind.TaskWork => TranslationStrings.Tasks.LocalizedString,
            _ => kind.ToString()
        };
    }

    private static string PlainPlayerName(byte playerId)
    {
        return playersById != null && playersById.TryGetValue(playerId, out var player)
            ? player.Name
            : "?";
    }

    private static string PlayerText(byte playerId)
    {
        if (playerId == MatchIds.Unknown)
            return TranslationStrings.ReplayStudio_Unknown.LocalizedString;

        if (playersById == null || !playersById.TryGetValue(playerId, out var player))
            return $"#{playerId}";

        Color32 color = player.ColorId >= 0 && player.ColorId < Palette.PlayerColors.Length
            ? Palette.PlayerColors[player.ColorId]
            : new Color32(255, 255, 255, 255);
        return $"<color={Utils.Color32ToHex(color)}>{ReplayStudioContext.EscapeRichText(player.Name)}</color>";
    }
}
