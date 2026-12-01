using AmongUs.GameOptions;
using UnityEngine;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.Moderation;
using HoryTweaks.Game;
using HoryTweaks.Game.Players;
using HoryTweaks.Infrastructure.Configuration;
using HoryTweaks.Infrastructure.UnityInterop;
using HoryTweaks.Utilities;

namespace HoryTweaks.Features.MatchHistory;

/// <summary>
/// Records events and player positions of the current match in memory. Nothing recorded is exposed
/// while the match runs: the only output is <see cref="Finish"/>, which saves the match after it ended.
/// </summary>
internal static class MatchRecorder
{
    private const string LogTag = "MatchHistory";

    private static bool armed;
    private static bool recording;
    private static DateTime startedUtc;
    private static float startTime;
    private static int nextSampleMs;
    private static byte mapId;
    private static float mapScale;
    private static bool mapFlipX;
    private static bool hideAndSeek;
    private static MatchSetup? setup;
    private static MatchMapData? mapData;
    private static MatchSystemKind? openSystem;
    private static readonly List<MatchEvent> events = [];
    private static readonly List<MatchFrame> frames = [];
    private static readonly List<MatchCameraSample> cameraSamples = [];
    private static readonly HashSet<SystemTypes> activeSabotages = [];
    private static readonly HashSet<byte> tasksDonePlayers = [];
    private static readonly Dictionary<nint, bool> doorStates = [];
    private static int lastTaskCompleteKey = -1;
    private static int lastTaskCompleteMs;

    private static int ElapsedMs => (int)Math.Min((Time.realtimeSinceStartup - startTime) * 1000f, int.MaxValue);

    /// <summary>
    /// Prepares recording for the ship that just spawned. Recording begins once the intro has finished.
    /// </summary>
    internal static void Arm()
    {
        Discard();
        armed = true;
    }

    /// <summary>
    /// Starts recording when the match is ready, stops on abnormal state changes and samples positions.
    /// </summary>
    internal static void Tick()
    {
        if (!recording)
        {
            if (MatchHistoryRules.ShouldBeginRecording(BAUConfigs.MatchHistory.Value, armed, GameState.IsFreePlay,
                MatchHistoryGameState.Current, GameState.IsShip, GameState.IsInIntro))
            {
                Begin();
            }

            return;
        }

        var state = MatchHistoryGameState.Current;
        if (state != ClientGameState.Started)
        {
            // Ended: wait for EndGameManager to call Finish. Anything else means the match was abandoned.
            if (state != ClientGameState.Ended)
            {
                if (IsViablePartial())
                {
                    FinishInternal(partial: true);
                }
                else
                {
                    Discard();
                }
            }

            return;
        }

        int now = ElapsedMs;
        if (now > MatchHistoryRules.MaxDurationMs || now < nextSampleMs)
            return;

        Sample(now);
        nextSampleMs = now + MatchHistoryRules.SampleIntervalMs;
    }

    /// <summary>
    /// Adds an event to the current recording. No-op when not recording or over the limits.
    /// </summary>
    internal static void Record(MatchEventKind kind, byte actor, byte target, int value = 0, Vector2 position = default, string? text = null)
    {
        if (!recording || events.Count >= MatchHistoryRules.MaxEvents)
            return;

        int now = ElapsedMs;
        if (now > MatchHistoryRules.MaxDurationMs)
            return;

        events.Add(new MatchEvent(now, kind, actor, target, value, position.x, position.y, text));
    }

    /// <summary>
    /// Records a chat message as it reaches the local chat UI. Command output injected by the mod
    /// never flows through the game's chat pipeline, so it never lands here.
    /// </summary>
    internal static void RecordChatMessage(PlayerControl sourcePlayer, string chatText)
    {
        if (string.IsNullOrEmpty(chatText))
            return;

        byte actor = sourcePlayer != null ? sourcePlayer.PlayerId : MatchIds.Unknown;
        Record(MatchEventKind.ChatMessage, actor, MatchIds.Unknown, text: chatText);
    }

    /// <summary>
    /// Records one task completion. The completion index is positional in the player's networked
    /// task list (per the game's protocol documentation), so the type is resolved through the synced
    /// task data: the entry at the completed index yields a type id that <see cref="ShipStatus.GetTaskById"/>
    /// maps back to the task prefab - the same decode the game itself uses when instantiating tasks.
    /// Live task objects only exist for the local player, so the positional lookup there is just a
    /// fallback. When neither path resolves, the event is dropped rather than stored with a wrong
    /// type. The type ordinal goes to value and its name to text.
    /// </summary>
    internal static void RecordTaskComplete(PlayerControl player, uint idx)
    {
        if (player == null || player.Data == null || player.isDummy || player.notRealPlayer)
            return;

        TaskTypes? taskType = ResolveTaskTypeFromData(player, idx);
        if (taskType == null && player.myTasks != null && idx < player.myTasks.Count)
        {
            var task = player.myTasks[(int)idx];
            if (task != null)
            {
                taskType = task.TaskType;
            }
        }

        if (taskType == null)
            return;

        // RPC loopback can deliver one completion twice; no legitimate flow repeats the same
        // task index within half a second, so only immediate echoes are dropped.
        int key = (player.PlayerId << 16) | (int)(idx & 0xFFFF);
        int now = ElapsedMs;
        if (key == lastTaskCompleteKey && now - lastTaskCompleteMs < 500)
            return;

        lastTaskCompleteKey = key;
        lastTaskCompleteMs = now;
        Record(MatchEventKind.TaskComplete, player.PlayerId, MatchIds.Unknown, (int)taskType.Value, player.GetCustomPosition(), taskType.Value.ToString());
    }

    /// <summary>
    /// Resolves the type of a completed task from synced task data, available for every player
    /// on every client. Null when any link of the chain is missing.
    /// </summary>
    private static TaskTypes? ResolveTaskTypeFromData(PlayerControl player, uint idx)
    {
        try
        {
            var tasks = player.Data.Tasks;
            if (tasks == null || idx >= tasks.Count)
                return null;

            var ship = ShipStatus.Instance;
            if (ship == null)
                return null;

            var prefab = ship.GetTaskById(tasks[(int)idx].TypeId);
            return prefab != null ? prefab.TaskType : null;
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return null;
        }
    }

    /// <summary>
    /// Records a door state transition. Repeat notifications of the same state are dropped,
    /// so redundant sync traffic never double-records. The actor is not knowable at the door.
    /// </summary>
    internal static void RecordDoorTransition(nint doorKey, int doorId, bool open, Vector2 position)
    {
        if (!recording)
            return;

        if (doorStates.TryGetValue(doorKey, out bool lastOpen) && lastOpen == open)
            return;

        doorStates[doorKey] = open;
        Record(open ? MatchEventKind.DoorOpen : MatchEventKind.DoorClose, MatchIds.Unknown, MatchIds.Unknown, doorId, position);
    }

    /// <summary>
    /// Records a one-shot usage of a zipline. Zipline rides have no networked end signal,
    /// so only the start is stored.
    /// </summary>
    internal static void RecordZiplineUse(PlayerControl player)
    {
        if (player == null || player.Data == null || player.isDummy || player.notRealPlayer)
            return;

        Record(MatchEventKind.SystemUseStart, player.PlayerId, MatchIds.Unknown, (int)MatchSystemKind.Zipline, player.GetCustomPosition());
    }

    /// <summary>
    /// Records the milestone of a player finishing all of their tasks, once per player.
    /// </summary>
    internal static void RecordTasksDone(PlayerControl player)
    {
        if (player == null || player.Data == null || player.isDummy || player.notRealPlayer
            || player.Data.Role == null || player.Data.Role.IsImpostor || !player.AllTasksCompleted())
            return;

        if (tasksDonePlayers.Add(player.PlayerId))
        {
            Record(MatchEventKind.TasksDone, player.PlayerId, MatchIds.Unknown, position: player.GetCustomPosition());
        }
    }

    /// <summary>
    /// Drops the current recording without saving.    /// (player exited or disconnected mid-match), any viable partial POV video is still finalized.
    /// </summary>
    internal static void Discard()
    {
        armed = false;
        recording = false;
        events.Clear();
        frames.Clear();
        cameraSamples.Clear();
        activeSabotages.Clear();
        tasksDonePlayers.Clear();
        doorStates.Clear();
        setup = null;
        mapData = null;
        openSystem = null;
        lastTaskCompleteKey = -1;
    }

    /// <summary>
    /// Stops recording immediately when the option is switched off. Switching it on takes effect next match.
    /// </summary>
    internal static void OnConfigToggled()
    {
        if (!BAUConfigs.MatchHistory.Value)
        {
            Discard();
        }
    }

    /// <summary>
    /// Saves the finished match. Called from the end game screen, after the match is over.
    /// </summary>
    internal static void Finish()
    {
        FinishInternal(partial: false);
    }

    /// <summary>
    /// A recording is worth saving mid-exit once the match ran long enough to contain real gameplay.
    /// </summary>
    private static bool IsViablePartial()
    {
        return recording && frames.Count > 0 && ElapsedMs >= MatchHistoryRules.MinPartialSaveMs;
    }

    private static void FinishInternal(bool partial)
    {
        if (!recording)
            return;

        try
        {
            // A system left open when the match ended would otherwise render as used forever.
            if (openSystem.HasValue)
            {
                var localAtFinish = PlayerControl.LocalPlayer;
                byte localId = localAtFinish != null ? localAtFinish.PlayerId : MatchIds.Unknown;
                Vector2 position = localAtFinish != null ? localAtFinish.GetCustomPosition() : default;
                Record(MatchEventKind.SystemUseEnd, localId, MatchIds.Unknown, (int)openSystem.Value, position);
                openSystem = null;
            }

            var winners = !partial && EndGameResult.CachedWinners != null ? EndGameResult.CachedWinners.ToArray() : Array.Empty<CachedPlayerData>();
            var localPlayer = PlayerControl.LocalPlayer;
            var players = new List<MatchPlayer>();
            var allPlayers = GameData.Instance != null ? GameData.Instance.AllPlayers.ToArray() : Array.Empty<NetworkedPlayerInfo>();

            foreach (var data in allPlayers)
            {
                if (data == null || (data.Object != null && (data.Object.isDummy || data.Object.notRealPlayer)))
                    continue;

                try
                {
                    var outfit = data.DefaultOutfit;
                    int colorId = outfit != null ? outfit.ColorId : -1;
                    var extended = data.ExtendedData();
                    int kills = extended != null && extended.RoleInfo != null ? extended.RoleInfo.Kills : 0;

                    // Dead players carry a ghost role at finish time; prefer their living role.
                    int roleType = (int)data.RoleType;
                    if (data.RoleType.IsGhostRole() && extended != null && extended.RoleInfo != null
                        && extended.RoleInfo.DeadDisplayRole != 0)
                    {
                        roleType = (int)extended.RoleInfo.DeadDisplayRole;
                    }
                    var state = data.Disconnected
                        ? MatchPlayerState.Disconnected
                        : data.IsDead ? MatchPlayerState.Dead : MatchPlayerState.Alive;

                    players.Add(new MatchPlayer(
                        data.PlayerId,
                        ModerationHistory.StripRichText(data.PlayerName),
                        colorId,
                        roleType,
                        data.Role != null && data.Role.IsImpostor,
                        winners.Any(w => w.PlayerName == data.PlayerName && w.ColorId == colorId),
                        localPlayer != null && data.PlayerId == localPlayer.PlayerId,
                        state,
                        kills,
                        data.Tasks != null ? data.Tasks.WhereIl2Cpp(task => task.Complete).Count : 0,
                        data.Tasks?.Count ?? 0,
                        outfit?.HatId ?? "",
                        outfit?.SkinId ?? "",
                        outfit?.VisorId ?? "",
                        outfit?.PetId ?? "",
                        outfit?.NamePlateId ?? ""));
                }
                catch (Exception ex)
                {
                    // One bad player entry must not lose the whole recording.
                    BAUPlugin.Logger.Error(ex, LogTag);
                }
            }

            var record = new MatchRecord(
                startedUtc,
                Math.Min(ElapsedMs, MatchHistoryRules.MaxDurationMs),
                mapId,
                mapScale,
                mapFlipX,
                hideAndSeek,
                partial ? MatchHistoryRules.PartialGameOverReason : (int)EndGameResult.CachedGameOverReason,
                !partial && winners.Any(w => w.IsYou),
                players,
                [.. events],
                [.. frames],
                Setup: setup,
                CameraSamples: [.. cameraSamples],
                MapData: mapData);

            Task.Run(() => MatchHistoryStore.Save(record));
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }
        finally
        {
            Discard();
        }
    }

    private static void Begin()
    {
        var ship = ShipStatus.Instance;
        if (ship == null)
            return;

        Discard();
        startedUtc = DateTime.UtcNow;
        startTime = Time.realtimeSinceStartup;
        nextSampleMs = 0;
        mapId = GameState.GetActiveMapId;
        mapScale = ship.MapScale;
        mapFlipX = Mathf.Sign(ship.transform.localScale.x) < 0f;
        hideAndSeek = GameState.IsHideNSeek;
        setup = CaptureSetup();
        mapData = CaptureMapData(ship);
        recording = true;
        Record(MatchEventKind.MatchStart, MatchIds.Unknown, MatchIds.Unknown);
    }

    /// <summary>
    /// Snapshots the lobby options that shape replay interpretation. Null when the options
    /// cannot be read; individual values fall back to the game's own defaults when missing.
    /// </summary>
    private static MatchSetup? CaptureSetup()
    {
        try
        {
            var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.CurrentGameOptions : null;
            if (options == null)
                return null;

            options.TryGetFloat(FloatOptionNames.CrewLightMod, out float crewVision);
            options.TryGetFloat(FloatOptionNames.ImpostorLightMod, out float impostorVision);
            options.TryGetFloat(FloatOptionNames.PlayerSpeedMod, out float playerSpeed);
            options.TryGetFloat(FloatOptionNames.KillCooldown, out float killCooldown);
            options.TryGetInt(Int32OptionNames.NumImpostors, out int numImpostors);
            options.TryGetBool(BoolOptionNames.ConfirmImpostor, out bool confirmEjects);
            options.TryGetBool(BoolOptionNames.AnonymousVotes, out bool anonymousVotes);
            options.TryGetInt(Int32OptionNames.NumCommonTasks, out int commonTasks);
            options.TryGetInt(Int32OptionNames.NumLongTasks, out int longTasks);
            options.TryGetInt(Int32OptionNames.NumShortTasks, out int shortTasks);

            return new MatchSetup(
                crewVision,
                impostorVision,
                playerSpeed,
                killCooldown,
                numImpostors,
                confirmEjects,
                anonymousVotes,
                commonTasks,
                longTasks,
                shortTasks);
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return null;
        }
    }

    /// <summary>
    /// Captures the map's static geometry from the live ship: room polygons in world space and
    /// task console locations. Best effort per item - one malformed room or console never voids
    /// the rest. Colliders other than box/polygon fall back to their world bounds rectangle.
    /// </summary>
    private static MatchMapData? CaptureMapData(ShipStatus ship)
    {
        try
        {
            var rooms = new List<MatchRoomData>();
            foreach (var room in UnityEngine.Object.FindObjectsOfType<PlainShipRoom>())
            {
                try
                {
                    if (room == null || room.roomArea == null)
                        continue;

                    var polygon = ExtractPolygon(room.roomArea);
                    if (polygon.Count >= 6)
                    {
                        rooms.Add(new MatchRoomData(room.RoomId.ToString(), polygon));
                    }
                }
                catch (Exception ex)
                {
                    BAUPlugin.Logger.Error(ex, LogTag);
                }
            }

            var tasks = new List<MatchTaskData>();
            IEnumerable<Console>? consoles = ship.AllConsoles;
            if (consoles == null || !consoles.Any())
            {
                consoles = ship.GetComponentsInChildren<Console>(true);
            }

            if (consoles != null)
            {
                foreach (var console in consoles)
                {
                    try
                    {
                        if (console == null || console.TaskTypes == null || console.TaskTypes.Length == 0)
                            continue;

                        var position = (Vector2)console.transform.position;
                        var emitted = new HashSet<TaskTypes>();
                        foreach (var taskType in console.TaskTypes)
                        {
                            if (emitted.Add(taskType))
                            {
                                tasks.Add(new MatchTaskData(taskType.ToString(), position.x, position.y));
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        BAUPlugin.Logger.Error(ex, LogTag);
                    }
                }
            }

            return new MatchMapData(rooms, tasks);
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return null;
        }
    }

    /// <summary>
    /// Flattens a collider into a world-space x,y polygon. Box colliders emit their four
    /// transformed corners, polygon colliders their transformed outline; anything else
    /// degrades to the axis-aligned world bounds.
    /// </summary>
    private static List<float> ExtractPolygon(Collider2D collider)
    {
        var polygon = new List<float>();

        if (collider is BoxCollider2D box)
        {
            Vector2 half = box.size * 0.5f;
            Vector2 center = box.offset;
            Vector2[] corners =
            [
                center + new Vector2(-half.x, -half.y),
                center + new Vector2(half.x, -half.y),
                center + new Vector2(half.x, half.y),
                center + new Vector2(-half.x, half.y)
            ];

            foreach (var corner in corners)
            {
                var world = (Vector2)box.transform.TransformPoint(corner);
                polygon.Add(world.x);
                polygon.Add(world.y);
            }

            return polygon;
        }

        if (collider is PolygonCollider2D poly && poly.pathCount > 0)
        {
            var points = poly.GetPath(0);
            foreach (var point in points)
            {
                var world = (Vector2)poly.transform.TransformPoint(point + poly.offset);
                polygon.Add(world.x);
                polygon.Add(world.y);
            }

            return polygon;
        }

        var bounds = collider.bounds;
        Vector2 min = bounds.min;
        Vector2 max = bounds.max;
        polygon.Add(min.x); polygon.Add(min.y);
        polygon.Add(max.x); polygon.Add(min.y);
        polygon.Add(max.x); polygon.Add(max.y);
        polygon.Add(min.x); polygon.Add(max.y);
        return polygon;
    }

    private static void Sample(int now)
    {
        foreach (var type in SystemAndTaskTypeUtils.AllSabotages)
        {
            bool active = SystemAndTaskTypeUtils.IsSystemActive(type);
            if (active == activeSabotages.Contains(type))
                continue;

            if (active)
            {
                activeSabotages.Add(type);
            }
            else
            {
                activeSabotages.Remove(type);
            }

            Record(active ? MatchEventKind.SabotageStart : MatchEventKind.SabotageEnd, MatchIds.Unknown, MatchIds.Unknown, (int)type);
        }

        ReconcileSystemUse();

        if (MeetingHud.Instance != null || ExileController.Instance != null)
            return;

        var positions = new List<MatchPosition>(BAUPlugin.AllPlayerControls.Count);
        foreach (var player in BAUPlugin.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.Disconnected || player.isDummy || player.notRealPlayer)
                continue;

            var flags = MatchPositionFlags.None;
            if (player.Data.IsDead)
            {
                flags |= MatchPositionFlags.Dead;
            }

            if (player.inVent)
            {
                flags |= MatchPositionFlags.InVent;
            }

            var position = player.GetCustomPosition();
            positions.Add(new MatchPosition(player.PlayerId, position.x, position.y, flags));
        }

        frames.Add(new MatchFrame(now, positions));

        var camera = Camera.main;
        if (camera != null)
        {
            var cameraPosition = (Vector2)camera.transform.position;
            cameraSamples.Add(new MatchCameraSample(now, cameraPosition.x, cameraPosition.y, camera.orthographicSize));
        }
    }

    /// <summary>
    /// Diffs the currently open system against the tracked one and records the start/end edges.
    /// Runs on the position-sample cadence, before the meeting early-out, so usages interrupted
    /// by a meeting still get their end within a sample or two. Only the local player's usage is
    /// observable: system minigames and the map overlay exist purely client-side.
    /// </summary>
    private static void ReconcileSystemUse()
    {
        var observed = ObserveOpenSystem();
        if (observed == openSystem)
            return;

        var localPlayer = PlayerControl.LocalPlayer;
        byte localId = localPlayer != null ? localPlayer.PlayerId : MatchIds.Unknown;
        Vector2 position = localPlayer != null ? localPlayer.GetCustomPosition() : default;
        if (openSystem.HasValue)
        {
            Record(MatchEventKind.SystemUseEnd, localId, MatchIds.Unknown, (int)openSystem.Value, position);
        }

        if (observed.HasValue)
        {
            Record(MatchEventKind.SystemUseStart, localId, MatchIds.Unknown, (int)observed.Value, position);
        }

        openSystem = observed;
    }

    /// <summary>
    /// Identifies the interactive system the local player currently has open, if any.
    /// Minigame-backed systems (cameras, vitals, doorlog, binoculars) surface through
    /// <see cref="Minigame.Instance"/>; the admin table and the sabotage interface are
    /// overlays of <see cref="MapBehaviour"/> instead of minigames of their own.
    /// </summary>
    private static MatchSystemKind? ObserveOpenSystem()
    {
        var minigame = Minigame.Instance;
        if (minigame != null && minigame.isActiveAndEnabled)
        {
            if (minigame is SurveillanceMinigame or PlanetSurveillanceMinigame or FungleSurveillanceMinigame)
                return MatchSystemKind.SecurityCameras;

            if (minigame is VitalsMinigame)
                return MatchSystemKind.Vitals;

            if (minigame is SecurityLogGame)
                return MatchSystemKind.Doorlog;

            if (minigame is TelescopeGame)
                return MatchSystemKind.Binoculars;

            // A non-system minigame (task, emergency confirm) blocks every system, so it counts as closed.
            return null;
        }

        var map = MapBehaviour.Instance;
        if (map != null && map.IsOpen)
        {
            if (map.infectedOverlay != null && map.infectedOverlay.isActiveAndEnabled)
                return MatchSystemKind.SabotageMap;

            if (map.countOverlay != null && map.countOverlay.isActiveAndEnabled)
                return MatchSystemKind.AdminMap;
        }

        return null;
    }
}
