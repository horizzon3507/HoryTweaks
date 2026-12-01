namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// Client-side game state, mirrored from <c>InnerNetClient.GameStates</c> so the rules stay Unity-free.
/// </summary>
internal enum ClientGameState
{
    NotJoined,
    Joined,
    Started,
    Ended
}

/// <summary>
/// Kinds of events stored in a match record. Values are persisted; never renumber.
/// </summary>
internal enum MatchEventKind
{
    Kill = 1,
    BodyReport = 2,
    EmergencyMeeting = 3,
    Vote = 4,
    MeetingResult = 5,
    VentEnter = 6,
    VentExit = 7,
    SabotageStart = 8,
    SabotageEnd = 9,
    Disconnect = 10,
    Shapeshift = 11,
    ShapeshiftRevert = 12,
    Vanish = 13,
    Appear = 14,
    MatchStart = 15,
    MeetingEnd = 16,
    Ejected = 17,
    Protect = 18,
    KillBlocked = 19,
    TasksDone = 20,
    ChatMessage = 21,
    TaskComplete = 22,
    DoorOpen = 23,
    DoorClose = 24,
    SystemUseStart = 25,
    SystemUseEnd = 26
}

/// <summary>
/// Interactive systems whose usage is recorded as <see cref="MatchEventKind.SystemUseStart"/>/<see cref="MatchEventKind.SystemUseEnd"/>.
/// Values are persisted; never renumber.
/// </summary>
internal enum MatchSystemKind
{
    AdminMap = 1,
    SecurityCameras = 2,
    Vitals = 3,
    Doorlog = 4,
    SabotageMap = 5,
    Binoculars = 6,
    Zipline = 7
}

/// <summary>
/// State of a player when the match ended.
/// </summary>
internal enum MatchPlayerState
{
    Alive = 0,
    Dead = 1,
    Disconnected = 2
}

/// <summary>
/// Per-sample player flags.
/// </summary>
[Flags]
internal enum MatchPositionFlags : byte
{
    None = 0,
    Dead = 1,
    InVent = 2
}

/// <summary>
/// Special player ids. They mirror <c>PlayerVoteArea.HasNotVoted/MissedVote/SkippedVote/DeadVote</c>.
/// </summary>
internal static class MatchIds
{
    internal const byte Unknown = 255;
    internal const byte Missed = 254;
    internal const byte Skipped = 253;
    internal const byte DeadVote = 252;
}

/// <summary>
/// A player of a recorded match. Only name, color and cosmetics identify other players.
/// </summary>
internal sealed record MatchPlayer(
    byte Id,
    string Name,
    int ColorId,
    int RoleType,
    bool IsImpostor,
    bool Won,
    bool IsLocal,
    MatchPlayerState FinalState,
    int Kills,
    int TasksDone,
    int TasksTotal,
    string HatId,
    string SkinId,
    string VisorId,
    string PetId = "",
    string NamePlateId = "");

/// <summary>
/// A timeline event. <see cref="TimeMs"/> is relative to the start of recording.
/// <see cref="Text"/> carries the payload of text-bearing events (chat messages); null otherwise.
/// </summary>
internal sealed record MatchEvent(int TimeMs, MatchEventKind Kind, byte Actor, byte Target, int Value, float X, float Y, string? Text = null);

/// <summary>
/// Lobby options that shape how a recorded match is interpreted: vision radii drive the per-player
/// vision overlay, the rest feeds summary and scoring heuristics. Absent in pre-v3 records.
/// </summary>
internal sealed record MatchSetup(
    float CrewmateVision,
    float ImpostorVision,
    float PlayerSpeed,
    float KillCooldown,
    int ImpostorCount,
    bool ConfirmEjects,
    bool AnonymousVotes,
    int CommonTasks,
    int LongTasks,
    int ShortTasks);

/// <summary>
/// The local player's camera at one point in time. <see cref="Size"/> is the orthographic half-height,
/// the zoom proxy. Lets the studio replay the match through the recorder's own eyes.
/// </summary>
internal readonly record struct MatchCameraSample(int TimeMs, float X, float Y, float Size);

/// <summary>
/// One room of the map as a world-space polygon. <see cref="Polygon"/> is a flat x,y pair list
/// (x1, y1, x2, y2, …). Captured from the live ship so replays stay self-contained even for
/// modded maps; <see cref="Name"/> is the game's own room id, translated at display time.
/// </summary>
internal sealed record MatchRoomData(string Id, IReadOnlyList<float> Polygon);

/// <summary>
/// One task console location. <see cref="TaskType"/> is the game's task type name
/// (e.g. <c>FixWiring</c>), translated at display time.
/// </summary>
internal sealed record MatchTaskData(string TaskType, float X, float Y);

/// <summary>
/// Static geometry of the played map: room polygons for alibi analysis and task console
/// locations for heatmaps. Captured at record time; absent in pre-v3 records.
/// </summary>
internal sealed record MatchMapData(
    IReadOnlyList<MatchRoomData> Rooms,
    IReadOnlyList<MatchTaskData> Tasks);

/// <summary>
/// One player's world position in a frame.
/// </summary>
internal readonly record struct MatchPosition(byte PlayerId, float X, float Y, MatchPositionFlags Flags);

/// <summary>
/// Positions of every connected player at one point in time.
/// </summary>
internal sealed record MatchFrame(int TimeMs, IReadOnlyList<MatchPosition> Positions);

/// <summary>
/// A complete recorded match. <see cref="Setup"/> is null and <see cref="CameraSamples"/> empty
/// for records written before format version 3.
/// </summary>
internal sealed record MatchRecord(
    DateTime StartedUtc,
    int DurationMs,
    byte MapId,
    float MapScale,
    bool MapFlipX,
    bool HideAndSeek,
    int GameOverReason,
    bool LocalWon,
    IReadOnlyList<MatchPlayer> Players,
    IReadOnlyList<MatchEvent> Events,
    IReadOnlyList<MatchFrame> Frames,
    MatchSetup? Setup = null,
    IReadOnlyList<MatchCameraSample>? CameraSamples = null,
    MatchMapData? MapData = null);
