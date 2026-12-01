using AmongUs.GameOptions;
using HarmonyLib;
using HoryTweaks.Core.Formatting;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Features.GameSummary;
using HoryTweaks.Features.Hud;
using HoryTweaks.Features.ReplayStudio;
using HoryTweaks.Game;
using HoryTweaks.Generated;
using HoryTweaks.Infrastructure.UnityInterop;
using HoryTweaks.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HoryTweaks.Features.MatchHistory;

/// <summary>
/// Match history page inside the Tweaks options tab: a list of saved matches and, for one match,
/// a timeline with a 2D replay drawn on the map. Only usable outside of running matches.
/// </summary>
internal static class MatchHistoryMenu
{
    private const string LogTag = "MatchHistory";
    private const float ConfirmWindowSeconds = 8f;
    private const int EntriesPerPage = 6;
    private const int EventLines = 4;
    private const float PanelWidth = 5.2f;
    private const float PanelHeight = 2.45f;
    private const float PanelCenterY = 0.62f;
    private const float TimelineWidth = 4.8f;
    private const float TimelineY = -0.78f;
    private const float DotSize = 0.12f;
    private const float Z = -6f;

    private const float MarkerHeight = 2.6f;
    private const float BodyHeight = 1.8f;
    private const float IconHeight = 1.2f;
    private const float DefaultCrewmateVision = 1f;
    private const float DefaultImpostorVision = 1.5f;
    // MatchSetup stores the lobby multiplier, not the ship-specific serialized MaxLightRadius.
    // Three world units is the nominal 1x radius used as the replay approximation.
    private const float NominalVisionWorldRadius = 3f;

    private static readonly float[] Speeds = [0.25f, 0.5f, 1f, 2f, 4f, 8f];

    private static GameObject? root;
    private static GameObject? listRoot;
    private static GameObject? matchRoot;
    private static ToggleButtonBehaviour? template;
    private static readonly List<GameObject> hiddenSiblings = [];

    // List screen
    private static IReadOnlyList<MatchHistoryListItem> entries = [];
    private static int page;
    private static ToggleButtonBehaviour? deleteButton;
    private static float pendingDeleteUntil;

    // Match screen
    private static MatchRecord? record;
    private static MatchSampler? sampler;
    private static readonly Dictionary<byte, MatchPlayer> players = [];
    private static string currentMatchFileName = string.Empty;
    private static float timeMs;
    private static bool playing;
    private static int speedIndex;
    private static float? directedSpeed;
    private static TextMeshPro? headerText;
    private static TextMeshPro? timeText;
    private static TextMeshPro? eventText;
    private static ToggleButtonBehaviour? playButton;
    private static ToggleButtonBehaviour? speedButton;
    private static ToggleButtonBehaviour? freeButton;
    private static ToggleButtonBehaviour? fitButton;
    private static ToggleButtonBehaviour? followButton;
    private static ToggleButtonBehaviour? visionButton;
    private static Transform? mapPanel;
    private static Transform? cameraRig;
    private static Transform? mapRoot;
    private static Transform? markers;
    private static Transform? rosterRoot;
    private static GameObject? background;
    private static float mapFitScale = 1f;
    private static float markersScale = 1f;
    private static float fittedContentWidth = PanelWidth;
    private static float fittedContentHeight = PanelHeight;
    private static bool mapReady;
    private static string mapStatus = string.Empty;
    private static AsyncOperationHandle<GameObject>? mapHandle;
    private static readonly Dictionary<byte, MatchHistoryAssets.PlayerMarker> playerMarkers = [];
    private static readonly Dictionary<byte, SpriteRenderer> ventIcons = [];
    private static readonly Dictionary<byte, SpriteRenderer> roleIcons = [];
    private static readonly Dictionary<byte, SpriteRenderer> bodies = [];
    private static readonly HashSet<byte> invisible = [];
    private static readonly Dictionary<byte, byte> shifted = [];
    private static readonly Dictionary<byte, Vector2> bodyPositions = [];
    private static readonly HashSet<byte> visible = [];
    private static readonly HashSet<byte> deadOrGone = [];
    private static readonly Dictionary<byte, int> tasksCompleted = [];
    private static readonly Dictionary<byte, MotionState> motionStates = [];
    private static int renderedEventIndex = -1;
    private static int eventStateIndex = -1;
    private static int markerLayer;
    private static int markerSortingLayerId;
    private static int markerSortingOrder;

    // Studio services. The camera and trail objects are reusable and allocation-free; the view-
    // specific timeline, overlays and vision layer are recreated with each match hierarchy.
    private static readonly ReplayStudioCamera studioCamera = new();
    private static readonly ReplayStudioTrail studioTrail = new();
    private static ReplayStudioTimeline? timeline;
    private static ReplayStudioOverlays? overlays;
    private static ReplayStudioVision? playerVision;

    // Mouse state for the two direct-manipulation surfaces (map and timeline).
    private static bool mapPointerDown;
    private static bool mapDragging;
    private static Vector3 mapPointerDownScreen;
    private static Vector3 mapPointerPreviousScreen;
    private static bool timelinePointerDown;
    private static bool timelineScrubbed;
    private static bool timelineResumePlaying;

    // Camera/vision render state.
    private static bool visionEnabled;
    private static bool visionActiveNow;
    private static Vector2 visionCenterMarker;
    private static float visionRadiusMarker;
    private static Vector2 followedMapPoint;
    private static bool followedPointAvailable;

    // Text/cache state used to avoid string construction in the per-frame render path.
    private static string headerBaseText = string.Empty;
    private static string? renderedMapStatus;
    private static int renderedTimeSecond = -1;
    private static int renderedTimeSpeed = -1;
    private static float renderedEffectiveSpeed = -1f;
    private static int cameraChromeKey = -1;

    private struct MotionState
    {
        internal float X;
        internal float Y;
        internal bool HasValue;
        internal bool FacingLeft;
    }

    /// <summary>
    /// Checks the anti-cheat gate and tells the player why the page cannot open.
    /// </summary>
    internal static bool CanOpenWithNotice()
    {
        bool canView = MatchHistoryRules.CanView(MatchHistoryGameState.Current);
        if (!canView)
        {
            BetterNotificationManager.Notify(TranslationStrings.MatchHistory_InGame.LocalizedString, 2.5f);
        }

        return canView;
    }

    /// <summary>
    /// Drops references to the previous options menu. Called when a new OptionsMenuBehaviour starts.
    /// </summary>
    internal static void Reset()
    {
        ReleaseMap();
        root = null;
        listRoot = null;
        matchRoot = null;
        template = null;
        hiddenSiblings.Clear();
        entries = [];
        deleteButton = null;
        pendingDeleteUntil = 0f;
        ClearMatchState();
    }

    internal static void Open(OptionsMenuBehaviour optionsMenu)
    {
        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current))
            return;

        try
        {
            OpenPage(optionsMenu);
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            try
            {
                Close();
            }
            catch (Exception closeEx)
            {
                BAUPlugin.Logger.Error(closeEx, LogTag);
            }
        }
    }

    private static void OpenPage(OptionsMenuBehaviour optionsMenu)
    {
        var tab = OptionsMenuBehaviourPatch.BetterOptionsTab;
        if (tab == null || tab.Content == null)
            return;

        if (root == null)
        {
            template = optionsMenu.DisableMouseMovement;
            if (template == null)
                return;

            root = new GameObject("MatchHistory");
            root.transform.SetParent(tab.Content.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localScale = Vector3.one;
        }

        hiddenSiblings.Clear();
        var content = tab.Content.transform;
        for (int i = 0; i < content.childCount; i++)
        {
            var child = content.GetChild(i).gameObject;
            if (child == root || !child.activeSelf)
                continue;

            child.SetActive(false);
            hiddenSiblings.Add(child);
        }

        root.SetActive(true);
        entries = MatchHistoryStore.ListAll();
        page = 0;
        pendingDeleteUntil = 0f;
        BuildList();
    }

    /// <summary>
    /// Closes the page, releases the map asset and drops all loaded match data.
    /// </summary>
    internal static void Close()
    {
        CloseMatch();

        if (listRoot != null)
        {
            listRoot.DestroyObj();
        }

        listRoot = null;
        deleteButton = null;
        entries = [];
        pendingDeleteUntil = 0f;

        if (root != null)
        {
            root.SetActive(false);
        }

        foreach (var sibling in hiddenSiblings)
        {
            if (sibling != null)
            {
                sibling.SetActive(true);
            }
        }

        hiddenSiblings.Clear();
    }

    /// <summary>
    /// Per-frame update driven by the options menu: enforces the gate and advances playback.
    /// </summary>
    internal static void Tick()
    {
        if (root == null || !root.activeInHierarchy)
            return;

        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current))
        {
            Close();
            return;
        }

        if (pendingDeleteUntil > 0f && Time.unscaledTime > pendingDeleteUntil)
        {
            pendingDeleteUntil = 0f;
            UpdateDeleteButton();
        }

        if (record == null || matchRoot == null)
            return;

        PollMap();
        HandleStudioInput();

        if (playing)
        {
            timeMs += Time.unscaledDeltaTime * 1000f * CurrentPlaybackSpeed();
            if (timeMs >= record.DurationMs)
            {
                timeMs = record.DurationMs;
                SetPlaying(false);
            }
        }

        Render();
    }

    #region List screen

    private static void BuildList()
    {
        if (root == null || template == null)
            return;

        if (listRoot != null)
        {
            listRoot.DestroyObj();
        }

        listRoot = new GameObject("List");
        listRoot.transform.SetParent(root.transform, false);
        listRoot.transform.localPosition = Vector3.zero;
        listRoot.transform.localScale = Vector3.one;
        var parent = listRoot.transform;

        var title = OptionsPageWidgets.CreateText(parent, template, "Title", new Vector3(0f, 2.05f, Z), new Vector2(4.8f, 0.5f), 0.8f, TextAlignmentOptions.Center);
        if (title != null)
        {
            title.text = entries.Count == 0
                ? TranslationStrings.MatchHistory_Empty.LocalizedString
                : $"<color=#ffffbe>{TranslationStrings.MatchHistory_Title.LocalizedString}</color>";
        }

        int pages = Math.Max(1, (entries.Count + EntriesPerPage - 1) / EntriesPerPage);
        page = Math.Clamp(page, 0, pages - 1);

        for (int i = 0; i < EntriesPerPage; i++)
        {
            int index = page * EntriesPerPage + i;
            if (index >= entries.Count)
                break;

            var entry = entries[index];
            string label = EntryLabel(entry.Record);
            var fileName = entry.FileName;
            var button = OptionsPageWidgets.CreateButton(parent, template, label, new Vector3(0f, 1.55f - 0.45f * i, Z), 1.6f, () => OpenMatch(fileName));
            OptionsPageWidgets.SetButtonColor(button, entry.Record.LocalWon ? OptionsPageWidgets.SelectedColor : OptionsPageWidgets.IdleColor);
        }

        if (page > 0)
        {
            OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.BetterOption_Previous.LocalizedString, new Vector3(-1.6f, -1.45f, Z), 0.6f, () => ChangePage(-1));
        }

        if (page < pages - 1)
        {
            OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.BetterOption_Next.LocalizedString, new Vector3(1.6f, -1.45f, Z), 0.6f, () => ChangePage(1));
        }

        if (entries.Count > 0)
        {
            var pageText = OptionsPageWidgets.CreateText(parent, template, "Page", new Vector3(0f, -1.45f, Z), new Vector2(2f, 0.4f), 0.7f, TextAlignmentOptions.Center);
            if (pageText != null)
            {
                pageText.text = TranslationStrings.MatchHistory_Page.Format(page + 1, pages);
            }
        }

        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ModerationCenter_Back.LocalizedString, new Vector3(-2f, -2.5f, Z), 0.6f, Close);
        if (!BAUPlugin.ModInfo.Starlight)
        {
            OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_OpenFolder.LocalizedString, new Vector3(-0.2f, -2.5f, Z), 0.7f, OpenMatchHistoryFolder);
        }
        deleteButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_DeleteAll.LocalizedString, new Vector3(1.6f, -2.5f, Z), 0.6f, RequestDeleteAll);
        UpdateDeleteButton();
    }

    private static void OpenMatchHistoryFolder()
    {
        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current))
            return;

        string folder = HoryTweaks.Infrastructure.Persistence.BetterDataManager.Folders.matchHistoryFolderPath;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        if (!HoryTweaks.Infrastructure.Platform.ShellOpener.TryOpen(folder, isDirectory: true))
        {
            BetterNotificationManager.Notify(TranslationStrings.Shell_OpenFailed.LocalizedString, 2.5f);
        }
    }

    private static string EntryLabel(MatchRecord match)
    {
        return string.Join(" · ",
            match.StartedUtc.ToLocalTime().ToString("dd/MM HH:mm"),
            MapName(match.MapId),
            match.HideAndSeek ? ModeName()
                : match.GameOverReason == MatchHistoryRules.PartialGameOverReason ? TranslationStrings.MatchHistory_Incomplete.LocalizedString
                : match.LocalWon ? TranslationStrings.MatchHistory_Win.LocalizedString
                : TranslationStrings.MatchHistory_Loss.LocalizedString,
            FormatTime(match.DurationMs));
    }

    private static void ChangePage(int delta)
    {
        page += delta;
        pendingDeleteUntil = 0f;
        BuildList();
    }

    private static void RequestDeleteAll()
    {
        if (pendingDeleteUntil > 0f && Time.unscaledTime <= pendingDeleteUntil)
        {
            pendingDeleteUntil = 0f;
            MatchHistoryStore.DeleteAll();
            BetterNotificationManager.Notify(TranslationStrings.MatchHistory_Deleted.LocalizedString, 2.5f);
            entries = MatchHistoryStore.ListAll();
            page = 0;
            BuildList();
            return;
        }

        pendingDeleteUntil = Time.unscaledTime + ConfirmWindowSeconds;
        UpdateDeleteButton();
    }

    private static void UpdateDeleteButton()
    {
        bool pending = pendingDeleteUntil > 0f;
        OptionsPageWidgets.SetButtonLabel(deleteButton, pending
            ? TranslationStrings.MatchHistory_ConfirmDelete.LocalizedString
            : TranslationStrings.MatchHistory_DeleteAll.LocalizedString);
        OptionsPageWidgets.SetButtonColor(deleteButton, pending ? OptionsPageWidgets.DangerColor : OptionsPageWidgets.IdleColor);
    }

    #endregion

    #region Match screen

    private static void OpenMatch(string fileName)
    {
        if (root == null || template == null)
            return;

        var loaded = MatchHistoryStore.Load(fileName);
        if (loaded == null)
        {
            BetterNotificationManager.Notify(TranslationStrings.MatchHistory_LoadFailed.LocalizedString, 2.5f);
            return;
        }

        CloseMatch();
        record = loaded;
        currentMatchFileName = fileName;
        sampler = new MatchSampler(loaded);
        MatchHistoryAssets.RefreshSceneAssets();
        foreach (var player in loaded.Players)
        {
            players[player.Id] = player;
        }

        pendingDeleteUntil = 0f;
        UpdateDeleteButton();
        if (listRoot != null)
        {
            listRoot.SetActive(false);
        }

        BuildMatch(loaded);
        StartMapLoad(loaded);
        Render();
    }

    private static void CloseMatch()
    {
        ReleaseMap();

        if (matchRoot != null)
        {
            matchRoot.DestroyObj();
        }

        matchRoot = null;
        ClearMatchState();

        if (listRoot != null)
        {
            listRoot.SetActive(true);
        }
    }

    private static void ClearMatchState()
    {
        record = null;
        sampler = null;
        currentMatchFileName = string.Empty;
        players.Clear();
        playerMarkers.Clear();
        ventIcons.Clear();
        roleIcons.Clear();
        bodies.Clear();
        invisible.Clear();
        shifted.Clear();
        bodyPositions.Clear();
        visible.Clear();
        deadOrGone.Clear();
        tasksCompleted.Clear();
        motionStates.Clear();
        renderedEventIndex = -1;
        eventStateIndex = -1;
        timeMs = 0f;
        playing = false;
        speedIndex = 2;
        directedSpeed = null;
        headerText = null;
        timeText = null;
        eventText = null;
        playButton = null;
        speedButton = null;
        freeButton = null;
        fitButton = null;
        followButton = null;
        visionButton = null;
        mapPanel = null;
        cameraRig = null;
        mapRoot = null;
        markers = null;
        rosterRoot = null;
        background = null;
        mapReady = false;
        mapStatus = string.Empty;
        mapFitScale = 1f;
        markersScale = 1f;
        fittedContentWidth = PanelWidth;
        fittedContentHeight = PanelHeight;
        studioCamera.Reset();
        studioTrail.Reset();
        timeline = null;
        overlays = null;
        playerVision = null;
        mapPointerDown = false;
        mapDragging = false;
        timelinePointerDown = false;
        timelineScrubbed = false;
        timelineResumePlaying = false;
        visionEnabled = false;
        visionActiveNow = false;
        visionCenterMarker = Vector2.zero;
        visionRadiusMarker = 0f;
        followedMapPoint = Vector2.zero;
        followedPointAvailable = false;
        headerBaseText = string.Empty;
        renderedMapStatus = null;
        renderedTimeSecond = -1;
        renderedTimeSpeed = -1;
        renderedEffectiveSpeed = -1f;
        cameraChromeKey = -1;
        ReplayStudioIntegration.SetControl(null);
    }

    private static void BuildMatch(MatchRecord match)
    {
        if (root == null || template == null)
            return;

        matchRoot = new GameObject("Match");
        matchRoot.transform.SetParent(root.transform, false);
        matchRoot.transform.localPosition = Vector3.zero;
        matchRoot.transform.localScale = Vector3.one;
        var parent = matchRoot.transform;

        markerLayer = template.gameObject.layer;
        markerSortingLayerId = template.Background != null ? template.Background.sortingLayerID : 0;
        markerSortingOrder = template.Background != null ? template.Background.sortingOrder : 0;

        headerBaseText = BuildHeaderBase(match);
        headerText = OptionsPageWidgets.CreateText(parent, template, "Header", new Vector3(0f, 2.1f, Z), new Vector2(5.2f, 0.55f), 0.65f, TextAlignmentOptions.Center);
        if (headerText != null)
        {
            headerText.text = headerBaseText;
        }

        var panel = NewChild(parent, "MapPanel", new Vector3(0f, PanelCenterY, Z));
        mapPanel = panel;

        // The mask is deliberately outside the camera rig: the map may pan underneath it, but the
        // viewport itself never moves. All world-space replay renderers use VisibleInsideMask.
        var maskTransform = NewChild(panel, "MapMask", Vector3.zero);
        var mask = maskTransform.gameObject.AddComponent<SpriteMask>();
        mask.sprite = ReplayStudioSprites.Square();
        maskTransform.localScale = new Vector3(PanelWidth, PanelHeight, 1f);

        cameraRig = NewChild(panel, "CameraRig", Vector3.zero);
        mapRoot = NewChild(cameraRig, "MapRoot", Vector3.zero);
        markers = NewChild(mapRoot, "Markers", Vector3.zero);

        playerVision = new ReplayStudioVision();
        playerVision.Ensure(panel, PanelWidth, PanelHeight, markerLayer, markerSortingLayerId, markerSortingOrder + 16);

        overlays = new ReplayStudioOverlays();
        overlays.Build(panel, template, PanelWidth, PanelHeight, markerLayer, markerSortingLayerId, markerSortingOrder + 24, PlayerName);

        var roster = MatchHistoryRoster.Build(panel, match.Players, template, markerLayer, markerSortingLayerId, markerSortingOrder + 20);
        rosterRoot = roster != null ? roster.transform : null;
        if (roster != null)
        {
            // The roster is a compact click target along the lower edge, not part of the world: it
            // must not pan with the camera or compete with the killfeed/chat overlays at the sides.
            roster.transform.localScale = new Vector3(0.66f, 0.66f, 1f);
            roster.transform.localPosition = new Vector3(0f, -0.88f, 0f);
        }

        timeline = new ReplayStudioTimeline();
        timeline.Build(parent, new Vector3(0f, TimelineY, Z), TimelineWidth, match.Events, match.DurationMs, markerLayer, markerSortingLayerId, markerSortingOrder + 6);

        timeText = OptionsPageWidgets.CreateText(parent, template, "Time", new Vector3(-1.45f, -1.05f, Z), new Vector2(2.4f, 0.3f), 0.6f, TextAlignmentOptions.Left);
        eventText = OptionsPageWidgets.CreateText(parent, template, "Events", new Vector3(0f, -1.42f, Z), new Vector2(5f, 0.72f), 0.58f, TextAlignmentOptions.TopLeft);

        const float controlsY = -1.9f;
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_PrevEvent.LocalizedString, new Vector3(-2.05f, controlsY, Z), 0.4f, PreviousEvent);
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_Back10.LocalizedString, new Vector3(-1.05f, controlsY, Z), 0.4f, () => Seek(timeMs - 10_000f));
        playButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_Play.LocalizedString, new Vector3(0f, controlsY, Z), 0.4f, TogglePlay);
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_Forward10.LocalizedString, new Vector3(1.05f, controlsY, Z), 0.4f, () => Seek(timeMs + 10_000f));
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_NextEvent.LocalizedString, new Vector3(2.05f, controlsY, Z), 0.4f, NextEvent);

        const float cameraRowY = -2.24f;
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ModerationCenter_Back.LocalizedString, new Vector3(-2.15f, cameraRowY, Z), 0.42f, CloseMatch);
        speedButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_Speed.Format(SpeedText()), new Vector3(-1.48f, cameraRowY, Z), 0.44f, CycleSpeed);

        freeButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_CameraFree.LocalizedString, new Vector3(-0.86f, cameraRowY, Z), 0.36f, UseFreeCameraMode);
        fitButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_CameraMap.LocalizedString, new Vector3(-0.34f, cameraRowY, Z), 0.36f, ShowWholeMap);
        followButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_CameraFollow.LocalizedString, new Vector3(0.24f, cameraRowY, Z), 0.42f, FollowNextPlayer);
        visionButton = OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_VisionViewAs.LocalizedString, new Vector3(0.94f, cameraRowY, Z), 0.48f, TogglePlayerVision);

        const float integrationRowY = -2.56f;
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.MatchHistory_CopySummary.LocalizedString, new Vector3(-1.82f, integrationRowY, Z), 0.52f, CopyCurrentMatchSummary);

        // Analysis/Scene/Share are wired through ReplayStudioFeatureRegistration; Export remains owned by the video-export feature.
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_ActionAnalysis.LocalizedString, new Vector3(-0.92f, integrationRowY, Z), 0.5f, () => ReplayStudioIntegration.TryInvoke(ReplayStudioAction.Analysis));
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_ActionScene.LocalizedString, new Vector3(0f, integrationRowY, Z), 0.42f, () => ReplayStudioIntegration.TryInvoke(ReplayStudioAction.Scene));
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_ActionExport.LocalizedString, new Vector3(0.84f, integrationRowY, Z), 0.44f, () => ReplayStudioIntegration.TryInvoke(ReplayStudioAction.Export));
        OptionsPageWidgets.CreateButton(parent, template, TranslationStrings.ReplayStudio_ActionShare.LocalizedString, new Vector3(1.74f, integrationRowY, Z), 0.44f, () => ReplayStudioIntegration.TryInvoke(ReplayStudioAction.Share));

        ReplayStudioIntegration.SetControl(new StudioControl());
        UpdateCameraChrome(true);
    }

    private static void CopyCurrentMatchSummary()
    {
        if (record == null)
            return;

        var (team, tag, _) = GameSummaryPatch.GetWinInfo((GameOverReason)record.GameOverReason);
        var summaryPlayers = new List<MatchSummaryPlayer>(record.Players.Count);
        foreach (var player in record.Players)
        {
            string status = player.FinalState switch
            {
                MatchPlayerState.Disconnected => TranslationStrings.DC.LocalizedString,
                MatchPlayerState.Dead => TranslationStrings.Dead.LocalizedString,
                _ => TranslationStrings.Alive.LocalizedString
            };
            string roleName = ((RoleTypes)player.RoleType).GetRoleName();
            summaryPlayers.Add(new MatchSummaryPlayer(
                player.Name,
                roleName,
                player.IsImpostor,
                player.Kills,
                player.TasksDone,
                player.TasksTotal,
                status));
        }

        string formatted = MatchSummaryFormatter.Format(
            MapName(record.MapId),
            team,
            tag,
            record.DurationMs,
            summaryPlayers,
            GameSummaryPatch.CreateSummaryLabels());

        GUIUtility.systemCopyBuffer = formatted;
        BetterNotificationManager.Notify(TranslationStrings.MatchHistory_SummaryCopied.LocalizedString, 2.5f);
    }

    private static void TogglePlay()
    {
        if (record == null)
            return;

        if (!playing && timeMs >= record.DurationMs)
        {
            timeMs = 0f;
        }

        SetPlaying(!playing);
    }

    private static void SetPlaying(bool value)
    {
        playing = value;
        OptionsPageWidgets.SetButtonLabel(playButton, playing
            ? TranslationStrings.MatchHistory_Pause.LocalizedString
            : TranslationStrings.MatchHistory_Play.LocalizedString);
    }

    private static void CycleSpeed()
    {
        speedIndex = (speedIndex + 1) % Speeds.Length;
        OptionsPageWidgets.SetButtonLabel(speedButton, TranslationStrings.MatchHistory_Speed.Format(SpeedText()));
    }

    private static void Seek(float target)
    {
        if (record == null)
            return;

        timeMs = Math.Clamp(target, 0f, record.DurationMs);
    }

    private static void PreviousEvent()
    {
        if (record == null)
            return;

        Seek(sampler?.PreviousEventTime((int)timeMs) ?? 0);
    }

    private static void NextEvent()
    {
        if (record == null)
            return;

        int? next = sampler?.NextEventTime((int)timeMs);
        if (next != null)
        {
            Seek(next.Value);
        }
    }

    #endregion

    #region Map

    private static void StartMapLoad(MatchRecord match)
    {
        var client = AmongUsClient.Instance;
        var prefab = client != null && match.MapId < client.ShipPrefabs.Count ? client.ShipPrefabs[match.MapId] : null;
        if (prefab == null)
        {
            UseFallbackMap();
            return;
        }

        try
        {
            // Global Addressables API: never touches the game's own AssetReference state.
            mapHandle = Addressables.LoadAssetAsync<GameObject>(prefab.RuntimeKey);
            mapStatus = TranslationStrings.MatchHistory_LoadingMap.LocalizedString;
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            UseFallbackMap();
        }
    }

    private static void PollMap()
    {
        if (mapReady || mapHandle == null || !mapHandle.IsDone)
            return;

        if (mapHandle.Status != AsyncOperationStatus.Succeeded || !TryBuildBackground(mapHandle.Result))
        {
            UseFallbackMap();
        }
    }

    private static bool TryBuildBackground(GameObject? prefab)
    {
        if (prefab == null || mapRoot == null || markers == null)
            return false;

        var ship = prefab.GetComponent<ShipStatus>();
        if (ship == null)
            return false;

        var map = ship.MapPrefab;
        if (map == null)
            return false;

        var rend = map.ColorControl != null ? map.ColorControl.rend : null;
        if (rend == null || rend.sprite == null)
        {
            rend = LargestRenderer(map);
        }

        if (rend == null || rend.sprite == null)
            return false;

        var mapTransform = map.transform;
        Vector3 bgPos = mapTransform.InverseTransformPoint(rend.transform.position);
        Vector3 bgScale = Ratio(rend.transform.lossyScale, mapTransform.lossyScale);

        var bgRenderer = CreateRenderer(mapRoot, "Background", rend.sprite, Color.white, 1, SpriteMaskInteraction.VisibleInsideMask);
        background = bgRenderer.gameObject;
        bgRenderer.transform.localPosition = new Vector3(bgPos.x, bgPos.y, 0f);
        bgRenderer.transform.localScale = bgScale;

        var herePoint = mapTransform.Find("HereIndicatorParent");
        Vector3 markersPos = herePoint != null ? mapTransform.InverseTransformPoint(herePoint.position) : Vector3.zero;
        Vector3 markersLocalScale = herePoint != null ? Ratio(herePoint.lossyScale, mapTransform.lossyScale) : Vector3.one;
        markers.localPosition = new Vector3(markersPos.x, markersPos.y, -0.1f);
        markers.localScale = markersLocalScale;

        if (record != null)
        {
            MatchHistoryMapOverlay.Draw(mapRoot, ship, map, record.MapScale, record.MapFlipX, markerSortingLayerId, markerSortingOrder, SpriteMaskInteraction.VisibleInsideMask);
        }

        var bounds = rend.sprite.bounds;
        var size = Vector3.Scale(bounds.size, bgScale);
        var center = bgPos + Vector3.Scale(bounds.center, bgScale);
        ApplyFit(size.x, size.y, center.x, center.y);

        markersScale = Mathf.Abs(markersLocalScale.x) > 0.0001f ? Mathf.Abs(markersLocalScale.x) : 1f;
        mapStatus = string.Empty;
        mapReady = true;
        return true;
    }

    private static SpriteRenderer? LargestRenderer(MapBehaviour map)
    {
        SpriteRenderer? largest = null;
        float largestArea = 0f;
        foreach (var candidate in map.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (candidate == null || candidate.sprite == null)
                continue;

            var size = Vector3.Scale(candidate.sprite.bounds.size, candidate.transform.lossyScale);
            float area = Mathf.Abs(size.x * size.y);
            if (area > largestArea)
            {
                largestArea = area;
                largest = candidate;
            }
        }

        return largest;
    }

    private static void UseFallbackMap()
    {
        ReleaseMap();
        mapReady = true;
        mapStatus = string.Empty;

        if (markers == null || record == null)
            return;

        markers.localPosition = Vector3.zero;
        markers.localScale = Vector3.one;
        markersScale = 1f;

        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var frame in record.Frames)
        {
            foreach (var position in frame.Positions)
            {
                var point = ToMap(position.X, position.Y);
                minX = Math.Min(minX, point.x);
                minY = Math.Min(minY, point.y);
                maxX = Math.Max(maxX, point.x);
                maxY = Math.Max(maxY, point.y);
            }
        }

        if (minX > maxX)
        {
            minX = maxX = minY = maxY = 0f;
        }

        // Without the real map prefab, the bundled map render stands in for it, stretched over
        // the recorded play area so markers still land roughly where they happened.
        var embedded = MatchHistoryAssets.EmbeddedMap(record.MapId);
        if (embedded != null && mapRoot != null)
        {
            float width = Math.Max(maxX - minX, 1f) * 1.15f;
            float height = Math.Max(maxY - minY, 1f) * 1.15f;
            float centerX = (minX + maxX) / 2f;
            float centerY = (minY + maxY) / 2f;

            var bgRenderer = CreateRenderer(mapRoot, "Background", embedded, Color.white, 1, SpriteMaskInteraction.VisibleInsideMask);
            background = bgRenderer.gameObject;
            var bounds = embedded.bounds;
            float scaleX = width / Math.Max(bounds.size.x, 0.0001f);
            float scaleY = height / Math.Max(bounds.size.y, 0.0001f);
            bgRenderer.transform.localPosition = new Vector3(centerX - bounds.center.x * scaleX, centerY - bounds.center.y * scaleY, 0f);
            bgRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            ApplyFit(width, height, centerX, centerY);
            DrawFallbackVents();
            return;
        }

        mapStatus = TranslationStrings.MatchHistory_MapUnavailable.LocalizedString;
        ApplyFit(Math.Max(maxX - minX, 1f), Math.Max(maxY - minY, 1f), (minX + maxX) / 2f, (minY + maxY) / 2f);
        DrawFallbackVents();
    }

    // Without the real prefab there is no vent data, so vent positions come from
    // the recorded VentEnter events themselves.
    private static void DrawFallbackVents()
    {
        if (markers == null || record == null)
            return;

        var sprite = Utils.LoadSprite("HoryTweaks.Resources.Images.Icons.Vent.png", 380f);
        if (sprite == null)
            return;

        float size = 0.35f / Math.Max(sprite.bounds.size.y * mapFitScale, 0.0001f);
        var seen = new HashSet<(int, int)>();
        foreach (var matchEvent in record.Events)
        {
            if (matchEvent.Kind != MatchEventKind.VentEnter)
                continue;

            var point = ToMap(matchEvent.X, matchEvent.Y);
            if (!seen.Add(((int)(point.x * 2f), (int)(point.y * 2f))))
                continue;

            var icon = CreateRenderer(markers, "MapVent", sprite, new Color(1f, 1f, 1f, 0.4f), 2, SpriteMaskInteraction.VisibleInsideMask);
            icon.transform.localPosition = new Vector3(point.x, point.y, -0.05f);
            icon.transform.localScale = new Vector3(size, size, 1f);
        }
    }

    private static void ApplyFit(float width, float height, float centerX, float centerY)
    {
        if (mapRoot == null)
            return;

        float scale = Math.Min(PanelWidth / Math.Max(width, 0.0001f), PanelHeight / Math.Max(height, 0.0001f));
        mapFitScale = scale;
        mapRoot.localScale = new Vector3(scale, scale, 1f);
        mapRoot.localPosition = new Vector3(-centerX * scale, -centerY * scale, 0f);
        fittedContentWidth = width * scale;
        fittedContentHeight = height * scale;
    }

    private static void ReleaseMap()
    {
        // Destroy the renderer first so no sprite of the released asset stays referenced.
        if (background != null)
        {
            background.DestroyObj();
        }

        background = null;

        if (mapHandle != null)
        {
            var handle = mapHandle;
            mapHandle = null;
            try
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
            catch (Exception ex)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }
        }
    }

    private static Vector3 Ratio(Vector3 a, Vector3 b)
    {
        return new Vector3(
            Mathf.Abs(b.x) > 0.0001f ? a.x / b.x : 1f,
            Mathf.Abs(b.y) > 0.0001f ? a.y / b.y : 1f,
            Mathf.Abs(b.z) > 0.0001f ? a.z / b.z : 1f);
    }

    private static Vector2 ToMap(float x, float y)
    {
        if (record == null)
            return Vector2.zero;

        float mapScale = record.MapScale != 0f ? record.MapScale : 1f;
        return new Vector2(x / mapScale * (record.MapFlipX ? -1f : 1f), y / mapScale);
    }

    #endregion

    #region Studio controls and direct input

    private static float CurrentPlaybackSpeed()
    {
        return directedSpeed ?? Speeds[speedIndex];
    }

    private static string SpeedText()
    {
        return FormatSpeed(Speeds[speedIndex]);
    }

    private static string FormatSpeed(float speed)
    {
        return Mathf.Approximately(speed % 1f, 0f) ? ((int)speed).ToString() : speed.ToString("0.##");
    }

    private static void UseFreeCameraMode()
    {
        ReplayStudioIntegration.NotifyManualCameraInput();
        studioCamera.UseFreeCamera();
        visionEnabled = false;
    }

    private static void ShowWholeMap()
    {
        ReplayStudioIntegration.NotifyManualCameraInput();
        studioCamera.ShowWholeMap();
        visionEnabled = false;
    }

    private static void FollowPlayer(byte playerId)
    {
        ReplayStudioIntegration.NotifyManualCameraInput();
        studioCamera.Follow(playerId);
    }

    private static void FollowNextPlayer()
    {
        if (record == null || record.Players.Count == 0)
            return;

        byte chosen = record.Players[0].Id;
        if (studioCamera.Mode == ReplayCameraMode.Follow && studioCamera.FollowedPlayerId is byte current)
        {
            bool takeNext = false;
            bool found = false;
            foreach (var player in record.Players)
            {
                if (takeNext)
                {
                    chosen = player.Id;
                    found = true;
                    break;
                }

                takeNext = player.Id == current;
            }

            if (!found && takeNext)
            {
                chosen = record.Players[0].Id;
            }
        }
        else
        {
            foreach (var player in record.Players)
            {
                if (player.IsLocal)
                {
                    chosen = player.Id;
                    break;
                }
            }
        }

        FollowPlayer(chosen);
    }

    private static void TogglePlayerVision()
    {
        SetVisionEnabled(!visionEnabled);
    }

    private static void SetVisionEnabled(bool enabled)
    {
        if (!enabled)
        {
            visionEnabled = false;
            return;
        }

        if (studioCamera.Mode != ReplayCameraMode.Follow || studioCamera.FollowedPlayerId == null)
        {
            FollowNextPlayer();
        }

        visionEnabled = studioCamera.Mode == ReplayCameraMode.Follow && studioCamera.FollowedPlayerId != null;
    }

    private static void UpdateCameraChrome(bool force)
    {
        int followKey = studioCamera.FollowedPlayerId.HasValue ? studioCamera.FollowedPlayerId.Value + 1 : 0;
        int key = (int)studioCamera.Mode * 512 + followKey * 2 + (visionEnabled ? 1 : 0);
        if (!force && key == cameraChromeKey)
            return;

        cameraChromeKey = key;
        var selected = new Color(0.25f, 0.95f, 0.45f, 1f);
        var idle = Color.white;
        if (freeButton != null)
        {
            OptionsPageWidgets.SetButtonColor(freeButton, studioCamera.Mode == ReplayCameraMode.Free ? selected : idle);
        }

        if (fitButton != null)
        {
            OptionsPageWidgets.SetButtonColor(fitButton, studioCamera.Mode == ReplayCameraMode.Fit ? selected : idle);
        }

        if (followButton != null)
        {
            OptionsPageWidgets.SetButtonColor(followButton, studioCamera.Mode == ReplayCameraMode.Follow ? selected : idle);
        }

        if (visionButton != null)
        {
            OptionsPageWidgets.SetButtonColor(visionButton, visionEnabled ? selected : idle);
            OptionsPageWidgets.SetButtonLabel(visionButton, visionEnabled
                ? TranslationStrings.ReplayStudio_VisionSeeAll.LocalizedString
                : TranslationStrings.ReplayStudio_VisionViewAs.LocalizedString);
        }
    }

    private static void HandleStudioInput()
    {
        if (record == null || mapPanel == null)
            return;

        Vector3 screen = Input.mousePosition;
        bool mouseDown = Input.GetMouseButton(0);
        bool pressed = Input.GetMouseButtonDown(0);
        bool released = Input.GetMouseButtonUp(0);
        bool integrationBlocksPointer = ReplayStudioIntegration.BlocksStudioInput(screen);

        if (pressed && !integrationBlocksPointer)
        {
            bool timelineHit = false;
            if (timeline?.Root != null
                && ReplayStudioInput.TryGetScreenLocal(screen, timeline.Root, out var timelineLocal)
                && timeline.Contains(timelineLocal))
            {
                timelineHit = true;
                timelinePointerDown = true;
                mapPointerDownScreen = screen;
                timelineScrubbed = false;
                timelineResumePlaying = playing;
                if (playing)
                {
                    SetPlaying(false);
                }

                if (timeline.TryHitTick(timelineLocal, out int exactTimeMs))
                {
                    Seek(exactTimeMs);
                }
                else
                {
                    Seek(timeline.TimeAt(timelineLocal));
                }
            }

            if (!timelineHit && ReplayStudioInput.TryGetScreenLocal(screen, mapPanel, out var panelLocal) && PanelContains(panelLocal))
            {
                mapPointerDown = true;
                mapDragging = false;
                mapPointerDownScreen = screen;
                mapPointerPreviousScreen = screen;
            }
        }

        if (timelinePointerDown)
        {
            if (mouseDown && timeline != null && ReplayStudioInput.TryGetScreenLocal(screen, timeline.Root!, out var timelineLocal))
            {
                if ((screen - mapPointerDownScreen).sqrMagnitude > 16f)
                {
                    timelineScrubbed = true;
                }

                if (timeline.Contains(timelineLocal))
                {
                    Seek(timeline.TimeAt(timelineLocal));
                }
            }

            if (!mouseDown)
            {
                if (released && !timelineScrubbed && timeline != null
                    && ReplayStudioInput.TryGetScreenLocal(screen, timeline.Root!, out var releaseLocal)
                    && timeline.TryHitTick(releaseLocal, out int exactTimeMs))
                {
                    Seek(exactTimeMs);
                }

                if (timelineResumePlaying && timeMs < record.DurationMs)
                {
                    SetPlaying(true);
                }

                timelinePointerDown = false;
                timelineScrubbed = false;
                timelineResumePlaying = false;
            }
        }
        else if (mapPointerDown)
        {
            if (mouseDown)
            {
                if (ReplayStudioInput.TryGetScreenDeltaLocal(mapPointerPreviousScreen, screen, mapPanel, out var delta))
                {
                    if (!mapDragging && (screen - mapPointerDownScreen).sqrMagnitude > 25f)
                    {
                        mapDragging = true;
                    }

                    if (mapDragging)
                    {
                        ReplayStudioIntegration.NotifyManualCameraInput();
                        byte? followedBefore = studioCamera.FollowedPlayerId;
                        studioCamera.PanBy(delta);
                        if (followedBefore != null && studioCamera.FollowedPlayerId == null)
                        {
                            visionEnabled = false;
                        }

                        studioCamera.ClampPan(fittedContentWidth, fittedContentHeight, PanelWidth, PanelHeight);
                    }
                }

                mapPointerPreviousScreen = screen;
            }

            if (!mouseDown)
            {
                if (released && !mapDragging)
                {
                    HandleMapClick(screen);
                }

                mapPointerDown = false;
                mapDragging = false;
            }
        }

        float scroll = Input.mouseScrollDelta.y;
        if (!integrationBlocksPointer
            && !timelinePointerDown
            && Mathf.Abs(scroll) > 0.01f
            && ReplayStudioInput.TryGetScreenLocal(screen, mapPanel, out var zoomPoint)
            && PanelContains(zoomPoint))
        {
            ReplayStudioIntegration.NotifyManualCameraInput();
            studioCamera.ZoomAt(zoomPoint, scroll);
            studioCamera.ClampPan(fittedContentWidth, fittedContentHeight, PanelWidth, PanelHeight);
        }
    }

    private static bool PanelContains(Vector2 local)
    {
        return Mathf.Abs(local.x) <= PanelWidth * 0.5f && Mathf.Abs(local.y) <= PanelHeight * 0.5f;
    }

    private static void HandleMapClick(Vector3 screen)
    {
        if (rosterRoot != null
            && ReplayStudioInput.TryGetScreenLocal(screen, rosterRoot, out var rosterLocal)
            && MatchHistoryRoster.TryGetPlayerAtLocal(rosterRoot, rosterLocal, out byte rosterPlayer))
        {
            FollowPlayer(rosterPlayer);
            return;
        }

        if (mapPanel == null || !ReplayStudioInput.TryGetScreenLocal(screen, mapPanel, out var click))
            return;

        float bestDistanceSquared = 0.12f;
        byte bestPlayer = 0;
        bool found = false;
        foreach (var (playerId, marker) in playerMarkers)
        {
            if (marker == null || !marker.Root.activeSelf)
                continue;

            Vector3 panelPoint = mapPanel.InverseTransformPoint(marker.Root.transform.position);
            float dx = panelPoint.x - click.x;
            float dy = panelPoint.y - click.y;
            float distanceSquared = dx * dx + dy * dy;
            if (distanceSquared < bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                bestPlayer = playerId;
                found = true;
            }
        }

        if (found)
        {
            FollowPlayer(bestPlayer);
        }
    }

    /// <summary>
    /// Resolves the replay-world position currently shown at the centre of the viewport. This inverse
    /// of the marker → map-root → camera-rig chain is needed only at integration boundaries (scene
    /// authoring); keeping it here prevents panel widgets from learning the map fitting math.
    /// </summary>
    private static Vector2 CameraWorldCenter()
    {
        if (record == null || mapRoot == null || markers == null)
            return Vector2.zero;

        float zoom = Mathf.Max(studioCamera.Zoom, 0.0001f);
        Vector2 rigPoint = -studioCamera.Pan / zoom;

        Vector3 rootPosition = mapRoot.localPosition;
        Vector3 rootScale = mapRoot.localScale;
        Vector3 markerPosition = markers.localPosition;
        Vector3 markerScale = markers.localScale;

        float markerX = 0f;
        float markerY = 0f;
        if (Mathf.Abs(rootScale.x) > 0.0001f && Mathf.Abs(markerScale.x) > 0.0001f)
        {
            float inRootX = (rigPoint.x - rootPosition.x) / rootScale.x;
            markerX = (inRootX - markerPosition.x) / markerScale.x;
        }

        if (Mathf.Abs(rootScale.y) > 0.0001f && Mathf.Abs(markerScale.y) > 0.0001f)
        {
            float inRootY = (rigPoint.y - rootPosition.y) / rootScale.y;
            markerY = (inRootY - markerPosition.y) / markerScale.y;
        }

        float worldScale = record.MapScale != 0f ? record.MapScale : 1f;
        return new Vector2(
            markerX * worldScale * (record.MapFlipX ? -1f : 1f),
            markerY * worldScale);
    }

    /// <summary>
    /// Converts one replay-world unit into viewport panel units at studio zoom 1. The scene codec
    /// uses gameplay-style zoom units, so this conversion is what keeps a preset framed like a
    /// gameplay camera instead of incorrectly treating studio zoom 1 (whole-map fit) as gameplay zoom 1.
    /// </summary>
    private static float PanelUnitsPerWorldUnit()
    {
        if (record == null || mapRoot == null || markers == null)
            return 0f;

        float worldScale = Mathf.Abs(record.MapScale) > 0.0001f ? Mathf.Abs(record.MapScale) : 1f;
        float scale = Mathf.Abs(mapRoot.localScale.y * markers.localScale.y) / worldScale;
        return float.IsFinite(scale) ? scale : 0f;
    }

    private static float DirectedToStudioZoom(float directedZoom)
    {
        const float gameplayWorldHeight = 6f; // Among Us gameplay cameras use orthographic half-height 3.
        float panelPerWorld = PanelUnitsPerWorldUnit();
        if (panelPerWorld <= 0.0001f)
            return directedZoom;

        float studioZoomAtGameplayScale = PanelHeight / (gameplayWorldHeight * panelPerWorld);
        return directedZoom * studioZoomAtGameplayScale;
    }

    private static float StudioToDirectedZoom(float studioZoom)
    {
        const float gameplayWorldHeight = 6f;
        float panelPerWorld = PanelUnitsPerWorldUnit();
        if (panelPerWorld <= 0.0001f)
            return studioZoom;

        float studioZoomAtGameplayScale = PanelHeight / (gameplayWorldHeight * panelPerWorld);
        return studioZoomAtGameplayScale > 0.0001f ? studioZoom / studioZoomAtGameplayScale : studioZoom;
    }

    /// <summary>
    /// Stable control object handed to later analysis/scene/export/share integrations while a replay
    /// is open. It exposes state snapshots and a small verb set without leaking Unity object ownership.
    /// </summary>
    private sealed class StudioControl : IReplayStudioControl
    {
        public ReplayStudioSnapshot Snapshot => new(
            record!,
            currentMatchFileName,
            timeMs,
            playing,
            CurrentPlaybackSpeed(),
            studioCamera.Mode,
            studioCamera.FollowedPlayerId,
            studioCamera.Zoom,
            StudioToDirectedZoom(studioCamera.Zoom),
            studioCamera.Pan,
            CameraWorldCenter(),
            visionEnabled,
            studioCamera.Mode == ReplayCameraMode.Follow);

        public void Seek(float targetTimeMs) => MatchHistoryMenu.Seek(targetTimeMs);
        public void SetPlaying(bool value) => MatchHistoryMenu.SetPlaying(value);
        public void ShowWholeMap() => MatchHistoryMenu.ShowWholeMap();
        public void UseFreeCamera() => MatchHistoryMenu.UseFreeCameraMode();
        public void FollowPlayer(byte playerId) => MatchHistoryMenu.FollowPlayer(playerId);
        public void SetVisionEnabled(bool enabled) => MatchHistoryMenu.SetVisionEnabled(enabled);

        public void SetDirectedSpeed(float? speed)
        {
            // Invalid input clears the channel rather than poisoning playback for the whole session:
            // a corrupt or hand-edited scene must fail harmlessly at the edge where it is applied.
            directedSpeed = speed is float value && float.IsFinite(value) && value > 0f ? value : null;
        }

        public void SetDirectedCamera(float worldX, float worldY, float zoom, byte? followPlayerId)
        {
            if (!float.IsFinite(zoom) || zoom <= 0f)
                return;

            float studioZoom = DirectedToStudioZoom(zoom);
            if (!float.IsFinite(studioZoom) || studioZoom <= 0f)
                return;

            if (followPlayerId is byte followed)
            {
                studioCamera.FollowAt(followed, studioZoom);
                if (mapRoot != null && markers != null)
                {
                    // Live replay positions win whenever the target exists. The baked scene hint is
                    // still useful for disconnects and other gaps: without it the camera would freeze
                    // at the last successful follow frame even though the scene carries a best guess.
                    Vector2? markerPoint = TryGetPlayerMapPoint(followed, out var followedPoint)
                        ? followedPoint
                        : float.IsFinite(worldX) && float.IsFinite(worldY)
                            ? ToMap(worldX, worldY)
                            : null;
                    if (markerPoint.HasValue)
                    {
                        studioCamera.CenterOn(ReplayStudioCamera.MarkerToRigLocal(markerPoint.Value, mapRoot, markers));
                    }
                }
            }
            else
            {
                if (!float.IsFinite(worldX) || !float.IsFinite(worldY) || mapRoot == null || markers == null)
                    return;

                var markerPoint = ToMap(worldX, worldY);
                var rigPoint = ReplayStudioCamera.MarkerToRigLocal(markerPoint, mapRoot, markers);
                studioCamera.CenterFreeOn(rigPoint, studioZoom);
            }

            // The integration tick runs after the studio render pass but before Unity renders the
            // frame. Applying immediately is what makes scene interpolation visually continuous;
            // deferring to the next studio Tick would show every directed camera move one frame late.
            if (cameraRig != null)
            {
                studioCamera.ClampPan(fittedContentWidth, fittedContentHeight, PanelWidth, PanelHeight);
                studioCamera.Apply(cameraRig);
            }
        }
    }

    #endregion

    #region Rendering

    private static string BuildHeaderBase(MatchRecord match)
    {
        var (team, tag, color) = GameSummaryPatch.GetWinInfo((GameOverReason)match.GameOverReason);
        return $"{MapName(match.MapId)} · <color={color}>{team}</color> · {tag} · {FormatTime(match.DurationMs)}";
    }

    private static void Render()
    {
        if (record == null)
            return;

        int now = (int)timeMs;
        RenderHeader();
        timeline?.SetProgress(record.DurationMs > 0 ? timeMs / record.DurationMs : 0f);
        RenderTime(now);

        int lastEvent = sampler != null ? sampler.EventIndex(now) : MatchPlayback.EventIndexAtOrBefore(record.Events, now);
        UpdateEventState(lastEvent);
        RenderEventText(lastEvent);

        followedPointAvailable = false;
        visionActiveNow = false;
        if (mapReady)
        {
            RenderMarkers(now);
        }

        UpdateStudioCameraAndVision();
        UpdatePlaybackOverlays(now, lastEvent);
        UpdateCameraChrome(false);
    }

    private static void RenderHeader()
    {
        if (headerText == null || string.Equals(renderedMapStatus, mapStatus, StringComparison.Ordinal))
            return;

        renderedMapStatus = mapStatus;
        headerText.text = mapStatus.Length == 0 ? headerBaseText : $"{headerBaseText}\n<size=80%>{mapStatus}</size>";
    }

    private static void RenderTime(int now)
    {
        int second = Math.Max(now, 0) / 1000;
        float effectiveSpeed = CurrentPlaybackSpeed();
        if (timeText == null || (second == renderedTimeSecond && speedIndex == renderedTimeSpeed && Mathf.Approximately(effectiveSpeed, renderedEffectiveSpeed)))
            return;

        renderedTimeSecond = second;
        renderedTimeSpeed = speedIndex;
        renderedEffectiveSpeed = effectiveSpeed;
        timeText.text = $"{FormatTime(now)} / {FormatTime(record!.DurationMs)} · {FormatSpeed(effectiveSpeed)}";
    }

    private static void UpdateEventState(int lastEvent)
    {
        if (record == null)
            return;

        if (lastEvent < eventStateIndex)
        {
            invisible.Clear();
            shifted.Clear();
            bodyPositions.Clear();
            deadOrGone.Clear();
            tasksCompleted.Clear();
            eventStateIndex = -1;
        }

        for (int i = eventStateIndex + 1; i <= lastEvent; i++)
        {
            ApplyEventToState(record.Events[i]);
        }

        eventStateIndex = lastEvent;
    }

    private static void ApplyEventToState(MatchEvent matchEvent)
    {
        switch (matchEvent.Kind)
        {
            case MatchEventKind.Vanish:
                invisible.Add(matchEvent.Actor);
                break;
            case MatchEventKind.Appear:
                invisible.Remove(matchEvent.Actor);
                break;
            case MatchEventKind.Shapeshift:
                shifted[matchEvent.Actor] = matchEvent.Target;
                break;
            case MatchEventKind.ShapeshiftRevert:
                shifted.Remove(matchEvent.Actor);
                break;
            case MatchEventKind.Kill:
                if (!players.TryGetValue(matchEvent.Actor, out var killer) || killer.RoleType != (int)RoleTypes.Viper)
                {
                    bodyPositions[matchEvent.Target] = new Vector2(matchEvent.X, matchEvent.Y);
                }

                deadOrGone.Add(matchEvent.Target);
                break;
            case MatchEventKind.MeetingResult:
            case MatchEventKind.Ejected:
                if (matchEvent.Target != MatchIds.Unknown)
                {
                    deadOrGone.Add(matchEvent.Target);
                }

                break;
            case MatchEventKind.Disconnect:
                deadOrGone.Add(matchEvent.Actor);
                break;
            case MatchEventKind.BodyReport:
            case MatchEventKind.EmergencyMeeting:
                bodyPositions.Clear();
                break;
            case MatchEventKind.TaskComplete:
                tasksCompleted.TryGetValue(matchEvent.Actor, out int done);
                tasksCompleted[matchEvent.Actor] = done + 1;
                break;
            case MatchEventKind.TasksDone:
                tasksCompleted[matchEvent.Actor] = players.TryGetValue(matchEvent.Actor, out var taskPlayer)
                    ? Math.Max(taskPlayer.TasksTotal, 1)
                    : 1;
                break;
        }
    }

    private static void RenderEventText(int lastEvent)
    {
        if (eventText == null || record == null || lastEvent == renderedEventIndex)
            return;

        renderedEventIndex = lastEvent;
        var lines = new List<string>(EventLines);
        for (int i = lastEvent; i >= 0 && lines.Count < EventLines; i--)
        {
            var matchEvent = record.Events[i];
            if (matchEvent.Kind == MatchEventKind.Ejected)
                continue;

            lines.Insert(0, $"{FormatTime(matchEvent.TimeMs)}  {DescribeEvent(matchEvent)}");
        }

        eventText.text = string.Join("\n", lines);
    }

    private static void RenderMarkers(int now)
    {
        if (record == null || markers == null || sampler == null)
            return;

        sampler.Sample(now);
        DetermineFollowedPoint();
        UpdateVisionAvailability();

        float unit = DotSize / Math.Max(mapFitScale * markersScale, 0.0001f);
        RenderBodies(unit);
        RenderPlayers(unit);
        RenderTrail(now, unit);
    }

    private static void DetermineFollowedPoint()
    {
        followedPointAvailable = false;
        if (studioCamera.FollowedPlayerId is not byte followed)
            return;

        followedPointAvailable = TryGetPlayerMapPoint(followed, out followedMapPoint);
    }

    /// <summary>
    /// Samples one player's current marker-space position without changing the interactive follow
    /// state. Directed scenes need the same live position immediately after they switch targets;
    /// waiting for the next render pass would reintroduce the one-frame lag the integration tick
    /// ordering exists to avoid.
    /// </summary>
    private static bool TryGetPlayerMapPoint(byte playerId, out Vector2 point)
    {
        point = Vector2.zero;
        if (sampler == null)
            return false;

        foreach (var position in sampler.Positions)
        {
            if (position.PlayerId != playerId)
                continue;

            point = ToMap(position.X, position.Y);
            return true;
        }

        return false;
    }

    private static void UpdateVisionAvailability()
    {
        visionActiveNow = visionEnabled
            && studioCamera.Mode == ReplayCameraMode.Follow
            && studioCamera.FollowedPlayerId.HasValue
            && followedPointAvailable;

        if (!visionActiveNow)
            return;

        visionCenterMarker = followedMapPoint;
        visionRadiusMarker = VisionRadiusFor(studioCamera.FollowedPlayerId.GetValueOrDefault());
    }

    private static void RenderBodies(float unit)
    {
        var bodySprite = MatchHistoryAssets.DeadBodySprite();
        foreach (var (_, body) in bodies)
        {
            if (body != null && body.gameObject.activeSelf)
            {
                body.gameObject.SetActive(false);
            }
        }

        if (bodySprite == null)
            return;

        float bodyUnit = unit * BodyHeight / Math.Max(bodySprite.bounds.size.y, 0.0001f);
        float visionRadiusSquared = visionRadiusMarker * visionRadiusMarker;
        foreach (var (playerId, position) in bodyPositions)
        {
            if (!bodies.TryGetValue(playerId, out var body) || body == null)
            {
                body = CreateRenderer(markers!, $"Body{playerId}", bodySprite, Color.white, 2, SpriteMaskInteraction.VisibleInsideMask);
                if (MatchHistoryAssets.BodyMaterial() != null)
                {
                    body.sharedMaterial = MatchHistoryAssets.BodyMaterial();
                    PlayerMaterial.SetColors(PlayerColorId(playerId), body);
                }
                else
                {
                    body.color = PlayerColor(playerId);
                }

                bodies[playerId] = body;
            }

            var point = ToMap(position.x, position.y);
            bool shown = true;
            if (visionActiveNow)
            {
                float dx = point.x - visionCenterMarker.x;
                float dy = point.y - visionCenterMarker.y;
                shown = dx * dx + dy * dy <= visionRadiusSquared;
            }

            if (!shown)
                continue;

            body.transform.localPosition = new Vector3(point.x, point.y, -0.1f);
            body.transform.localScale = new Vector3(bodyUnit, bodyUnit, 1f);
            body.gameObject.SetActive(true);
        }
    }

    private static void RenderPlayers(float unit)
    {
        if (sampler == null)
            return;

        visible.Clear();
        float visionRadiusSquared = visionRadiusMarker * visionRadiusMarker;
        foreach (var position in sampler.Positions)
        {
            if (!playerMarkers.TryGetValue(position.PlayerId, out var marker) || marker == null)
            {
                marker = MatchHistoryAssets.CreatePlayerMarker(markers!, position.PlayerId, markerLayer, markerSortingLayerId, markerSortingOrder + 3, SpriteMaskInteraction.VisibleInsideMask);
                if (marker == null)
                    continue;

                playerMarkers[position.PlayerId] = marker;
            }

            MatchHistoryAssets.RefreshRenderersIfHierarchyChanged(marker);
            bool dead = position.Flags.HasFlag(MatchPositionFlags.Dead);
            bool inVent = position.Flags.HasFlag(MatchPositionFlags.InVent);
            bool hidden = invisible.Contains(position.PlayerId);

            byte appearanceId = shifted.TryGetValue(position.PlayerId, out var shiftTarget) ? shiftTarget : position.PlayerId;
            int key = appearanceId * 2 + (dead ? 1 : 0);
            if (marker.AppliedKey != key && players.TryGetValue(appearanceId, out var appearance))
            {
                MatchHistoryAssets.ApplyOutfit(marker, appearance, dead);
                marker.AppliedKey = key;
            }

            float alpha = dead ? 0.45f : inVent ? 0.6f : hidden ? 0.5f : 1f;
            MatchHistoryAssets.SetAlpha(marker, alpha);

            float height = unit * MarkerHeight * (inVent ? 0.7f : 1f);
            var point = ToMap(position.X, position.Y);

            bool outsideVision = false;
            if (visionActiveNow)
            {
                float visionDx = point.x - visionCenterMarker.x;
                float visionDy = point.y - visionCenterMarker.y;
                outsideVision = visionDx * visionDx + visionDy * visionDy > visionRadiusSquared;
            }

            UpdateMarkerMotion(position.PlayerId, point, marker);
            marker.Root.transform.localPosition = new Vector3(point.x, point.y, -0.2f);
            marker.Root.transform.localScale = new Vector3(height / marker.NaturalHeight, height / marker.NaturalHeight, 1f);
            marker.Root.SetActive(true);

            if (outsideVision)
                continue;

            visible.Add(position.PlayerId);
            RenderVentIcon(position.PlayerId, inVent, point, unit);
            RenderRoleIcon(position.PlayerId, point, height, unit);
        }

        foreach (var (playerId, marker) in playerMarkers)
        {
            if (marker != null && !visible.Contains(playerId))
            {
                marker.Root.SetActive(false);
                if (ventIcons.TryGetValue(playerId, out var vent) && vent != null)
                {
                    vent.gameObject.SetActive(false);
                }

                if (roleIcons.TryGetValue(playerId, out var role) && role != null)
                {
                    role.gameObject.SetActive(false);
                }
            }
        }
    }

    private static void UpdateMarkerMotion(byte playerId, Vector2 point, MatchHistoryAssets.PlayerMarker marker)
    {
        motionStates.TryGetValue(playerId, out var previous);
        float dx = point.x - previous.X;
        float dy = point.y - previous.Y;
        bool moving = previous.HasValue && dx * dx + dy * dy > 0.000002f;
        bool facingLeft = previous.HasValue && previous.FacingLeft;
        if (dx < -0.00001f)
        {
            facingLeft = true;
        }
        else if (dx > 0.00001f)
        {
            facingLeft = false;
        }

        motionStates[playerId] = new MotionState { X = point.x, Y = point.y, HasValue = true, FacingLeft = facingLeft };
        MatchHistoryAssets.SetAnimationState(marker, moving, facingLeft);
    }

    private static void RenderTrail(int now, float unit)
    {
        if (record == null || studioCamera.FollowedPlayerId is not byte followed || studioCamera.Mode != ReplayCameraMode.Follow)
        {
            studioTrail.Hide();
            return;
        }

        studioTrail.Update(record, followed, now, true, markers, markerLayer, markerSortingLayerId, markerSortingOrder + 2, unit, PlayerColor(followed), visionActiveNow, visionCenterMarker, visionRadiusMarker);
    }

    private static void UpdateStudioCameraAndVision()
    {
        if (cameraRig != null)
        {
            if (studioCamera.Mode == ReplayCameraMode.Follow && followedPointAvailable && mapRoot != null && markers != null)
            {
                studioCamera.CenterOn(ReplayStudioCamera.MarkerToRigLocal(followedMapPoint, mapRoot, markers));
            }

            studioCamera.ClampPan(fittedContentWidth, fittedContentHeight, PanelWidth, PanelHeight);
            studioCamera.Apply(cameraRig);
        }

        bool showVision = visionActiveNow && playerVision != null && mapRoot != null && markers != null;
        if (!showVision)
        {
            playerVision?.Hide();
            return;
        }

        var rigPoint = ReplayStudioCamera.MarkerToRigLocal(visionCenterMarker, mapRoot!, markers!);
        var panelPoint = new Vector2(
            studioCamera.Pan.x + rigPoint.x * studioCamera.Zoom,
            studioCamera.Pan.y + rigPoint.y * studioCamera.Zoom);
        float radiusPanel = visionRadiusMarker * mapFitScale * markersScale * studioCamera.Zoom;
        playerVision!.Update(true, panelPoint, radiusPanel);
    }

    private static void UpdatePlaybackOverlays(int now, int lastEvent)
    {
        if (overlays == null || record == null)
            return;

        int alive = 0;
        int tasksDone = 0;
        int tasksTotal = 0;
        foreach (var (playerId, player) in players)
        {
            if (!deadOrGone.Contains(playerId))
            {
                alive++;
            }

            tasksCompleted.TryGetValue(playerId, out int done);
            int playerTaskTotal = Math.Max(Math.Max(player.TasksTotal, 0), done);
            tasksTotal += playerTaskTotal;
            tasksDone += Math.Min(done, playerTaskTotal);
        }

        overlays.Update(record.Events, lastEvent, now, alive, players.Count, tasksDone, tasksTotal);
    }

    private static float VisionRadiusFor(byte playerId)
    {
        bool impostor = players.TryGetValue(playerId, out var player) && player.IsImpostor;
        float worldRadius = (impostor
            ? record?.Setup?.ImpostorVision ?? DefaultImpostorVision
            : record?.Setup?.CrewmateVision ?? DefaultCrewmateVision) * NominalVisionWorldRadius;
        float mapScale = record != null && Mathf.Abs(record.MapScale) > 0.0001f ? record.MapScale : 1f;
        return worldRadius / mapScale;
    }

    private static void RenderVentIcon(byte playerId, bool inVent, Vector2 point, float unit)
    {
        if (!inVent)
        {
            if (ventIcons.TryGetValue(playerId, out var hiddenIcon) && hiddenIcon != null)
            {
                hiddenIcon.gameObject.SetActive(false);
            }

            return;
        }

        if (!ventIcons.TryGetValue(playerId, out var icon) || icon == null)
        {
            var sprite = Utils.LoadSprite("HoryTweaks.Resources.Images.Icons.Vent.png", 380);
            if (sprite == null)
                return;

            icon = CreateRenderer(markers!, $"Vent{playerId}", sprite, new Color(1f, 1f, 1f, 0.85f), 4, SpriteMaskInteraction.VisibleInsideMask);
            ventIcons[playerId] = icon;
        }

        icon.transform.localPosition = new Vector3(point.x, point.y, -0.25f);
        icon.transform.localScale = new Vector3(unit, unit, 1f);
        icon.gameObject.SetActive(true);
    }

    private static void RenderRoleIcon(byte playerId, Vector2 point, float markerHeight, float unit)
    {
        if (!players.TryGetValue(playerId, out var player))
            return;

        if (!roleIcons.TryGetValue(playerId, out var icon) || icon == null)
        {
            var sprite = MatchHistoryAssets.RoleIcon(player);
            if (sprite == null)
                return;

            icon = CreateRenderer(markers!, $"Role{playerId}", sprite, Color.white, 4, SpriteMaskInteraction.VisibleInsideMask);
            roleIcons[playerId] = icon;
        }

        float iconUnit = unit * IconHeight / Math.Max(icon.sprite.bounds.size.y, 0.0001f);
        icon.transform.localPosition = new Vector3(point.x, point.y + markerHeight * 0.65f, -0.25f);
        icon.transform.localScale = new Vector3(iconUnit, iconUnit, 1f);
        icon.gameObject.SetActive(true);
    }

    private static string DescribeEvent(MatchEvent matchEvent)
    {
        string actor = PlayerName(matchEvent.Actor);
        string target = PlayerName(matchEvent.Target);

        return matchEvent.Kind switch
        {
            MatchEventKind.Kill => TranslationStrings.MatchHistory_Event_Kill.Format(actor, target),
            MatchEventKind.BodyReport => TranslationStrings.MatchHistory_Event_Report.Format(actor, target),
            MatchEventKind.EmergencyMeeting => TranslationStrings.MatchHistory_Event_Emergency.Format(actor),
            MatchEventKind.Vote when matchEvent.Target is MatchIds.Skipped or MatchIds.Missed => matchEvent.Actor == MatchIds.Unknown
                ? TranslationStrings.MatchHistory_Event_SkipAnonymous.LocalizedString
                : TranslationStrings.MatchHistory_Event_Skip.Format(actor),
            MatchEventKind.Vote => matchEvent.Actor == MatchIds.Unknown
                ? TranslationStrings.MatchHistory_Event_VoteAnonymous.Format(target)
                : TranslationStrings.MatchHistory_Event_Vote.Format(actor, target),
            MatchEventKind.MeetingResult when matchEvent.Target != MatchIds.Unknown => TranslationStrings.MatchHistory_Event_Ejected.Format(target),
            MatchEventKind.MeetingResult when (matchEvent.Value & 1) != 0 => TranslationStrings.MatchHistory_Event_Tie.LocalizedString,
            MatchEventKind.MeetingResult => TranslationStrings.MatchHistory_Event_NoEjection.LocalizedString,
            MatchEventKind.VentEnter => TranslationStrings.MatchHistory_Event_VentEnter.Format(actor),
            MatchEventKind.VentExit => TranslationStrings.MatchHistory_Event_VentExit.Format(actor),
            MatchEventKind.SabotageStart => TranslationStrings.MatchHistory_Event_Sabotage.Format(SystemName(matchEvent.Value)),
            MatchEventKind.SabotageEnd => TranslationStrings.MatchHistory_Event_SabotageFixed.Format(SystemName(matchEvent.Value)),
            MatchEventKind.Disconnect => TranslationStrings.MatchHistory_Event_Disconnect.Format(actor),
            MatchEventKind.Shapeshift => TranslationStrings.MatchHistory_Event_Shapeshift.Format(actor, target),
            MatchEventKind.ShapeshiftRevert => TranslationStrings.MatchHistory_Event_Revert.Format(actor),
            MatchEventKind.Vanish => TranslationStrings.MatchHistory_Event_Vanish.Format(actor),
            MatchEventKind.Appear => TranslationStrings.MatchHistory_Event_Appear.Format(actor),
            MatchEventKind.MatchStart => TranslationStrings.MatchHistory_Event_MatchStart.LocalizedString,
            MatchEventKind.MeetingEnd => TranslationStrings.MatchHistory_Event_MeetingEnd.LocalizedString,
            MatchEventKind.Ejected => TranslationStrings.MatchHistory_Event_Ejected.Format(target),
            MatchEventKind.Protect => TranslationStrings.MatchHistory_Event_Protect.Format(actor, target),
            MatchEventKind.KillBlocked => TranslationStrings.MatchHistory_Event_KillBlocked.Format(actor, target),
            MatchEventKind.TasksDone => TranslationStrings.MatchHistory_Event_TasksDone.Format(actor),
            MatchEventKind.ChatMessage => TranslationStrings.ReplayStudio_EventChat.Format(actor, EscapeRichText(matchEvent.Text ?? string.Empty)),
            MatchEventKind.TaskComplete => TranslationStrings.ReplayStudio_EventTaskComplete.Format(actor),
            MatchEventKind.DoorOpen => TranslationStrings.ReplayStudio_EventDoorOpen.LocalizedString,
            MatchEventKind.DoorClose => TranslationStrings.ReplayStudio_EventDoorClose.LocalizedString,
            MatchEventKind.SystemUseStart => TranslationStrings.ReplayStudio_EventSystemUseStart.Format(actor, InteractiveSystemName(matchEvent.Value)),
            MatchEventKind.SystemUseEnd => TranslationStrings.ReplayStudio_EventSystemUseEnd.Format(actor, InteractiveSystemName(matchEvent.Value)),
            _ => matchEvent.Kind.ToString()
        };
    }

    private static string InteractiveSystemName(int value)
    {
        return (MatchSystemKind)value switch
        {
            MatchSystemKind.AdminMap => TranslationStrings.ReplayStudio_SystemAdmin.LocalizedString,
            MatchSystemKind.SecurityCameras => TranslationStrings.ReplayStudio_SystemCameras.LocalizedString,
            MatchSystemKind.Vitals => TranslationStrings.ReplayStudio_SystemVitals.LocalizedString,
            // TODO(integration): localize the remaining interactive-system names.
            MatchSystemKind.Doorlog => TranslationStrings.ReplayStudio_SystemDoorlog.LocalizedString,
            MatchSystemKind.SabotageMap => TranslationStrings.ReplayStudio_SystemSabotageMap.LocalizedString,
            MatchSystemKind.Binoculars => TranslationStrings.ReplayStudio_SystemBinoculars.LocalizedString,
            MatchSystemKind.Zipline => TranslationStrings.ReplayStudio_SystemZipline.LocalizedString,
            _ => TranslationStrings.ReplayStudio_SystemUnknown.LocalizedString
        };
    }

    private static string EscapeRichText(string value)
    {
        return value.Replace('<', '‹').Replace('>', '›');
    }

    private static string PlayerName(byte playerId)
    {
        if (!players.TryGetValue(playerId, out var player))
            return "???";

        return $"<color={Utils.Color32ToHex(PlayerColor(playerId))}>{player.Name}</color>";
    }

    private static Color32 PlayerColor(byte playerId)
    {
        if (players.TryGetValue(playerId, out var player)
            && player.ColorId >= 0
            && player.ColorId < Palette.PlayerColors.Length)
        {
            return Palette.PlayerColors[player.ColorId];
        }

        return new Color32(255, 255, 255, 255);
    }

    private static int PlayerColorId(byte playerId)
    {
        return players.TryGetValue(playerId, out var player) ? player.ColorId : 0;
    }

    private static string SystemName(int value)
    {
        var type = (SystemTypes)value;
        var translator = TranslationController.Instance;
        return translator != null ? translator.GetString(type) : type.ToString();
    }

    private static string MapName(byte mapId) => Enum.GetName(typeof(MapNames), (int)mapId) ?? "?";

    private static string ModeName()
    {
        var translator = TranslationController.Instance;
        return translator != null ? translator.GetString(StringNames.GameTypeHideAndSeek) : "Hide & Seek";
    }

    private static string FormatTime(int ms)
    {
        int seconds = Math.Max(ms, 0) / 1000;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    #endregion

    #region Unity helpers

    private static Transform NewChild(Transform parent, string name, Vector3 localPosition)
    {
        var go = new GameObject(name);
        if (template != null)
        {
            go.layer = template.gameObject.layer;
        }

        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static SpriteRenderer CreateRenderer(Transform parent, string name, Sprite sprite, Color color, int orderOffset, SpriteMaskInteraction maskInteraction = SpriteMaskInteraction.None)
    {
        var renderer = NewChild(parent, name, Vector3.zero).gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.maskInteraction = maskInteraction;

        if (template != null && template.Background != null)
        {
            renderer.sortingLayerID = template.Background.sortingLayerID;
            renderer.sortingOrder = template.Background.sortingOrder + orderOffset;
        }
        else
        {
            renderer.sortingLayerID = markerSortingLayerId;
            renderer.sortingOrder = markerSortingOrder + orderOffset;
        }

        return renderer;
    }

    private static Sprite GetSquareSprite()
    {
        return ReplayStudioSprites.Square();
    }

    #endregion
}

[HarmonyPatch]
internal static class MatchHistoryMenuPatch
{
    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Update))]
    [HarmonyPostfix]
    private static void OptionsMenuBehaviour_Update_Postfix()
    {
        try
        {
            MatchHistoryMenu.Tick();
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, "MatchHistory");
            MatchHistoryMenu.Close();
        }
    }

    [HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.OnDisable))]
    [HarmonyPostfix]
    private static void OptionsMenuBehaviour_OnDisable_Postfix()
    {
        try
        {
            MatchHistoryMenu.Close();
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, "MatchHistory");
        }
    }
}
