namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Where every living player stood at the instant of one recorded kill, relative to the victim.
/// Positions come from the interpolated frame at <see cref="TimeMs"/>; only players alive and connected
/// in that frame are classified, and the victim itself never appears in any list.
/// </summary>
/// <param name="TimeMs">Time of the kill, relative to the start of recording.</param>
/// <param name="VictimId">Player id of the kill target.</param>
/// <param name="KillerId">Player id of the killer as recorded on the event, denormalized for display convenience.</param>
/// <param name="VictimX">Victim world x at the death instant (frame position, or the event position as fallback).</param>
/// <param name="VictimY">Victim world y at the death instant.</param>
/// <param name="RoomId">Id of the room the victim died in; null for corridor kills or records without map data.</param>
/// <param name="RoomName">Display name of <see cref="RoomId"/>; null whenever <see cref="RoomId"/> is null.</param>
/// <param name="SameRoom">Players inside the victim's room, ascending by id. Always empty for corridor kills.</param>
/// <param name="Nearby">Players within <see cref="AlibiAnalysis.NearDistance"/> of the victim but outside its room, ascending by id.</param>
/// <param name="FarAway">Every other living connected player, ascending by id.</param>
/// <param name="AloneWithVictim">True when exactly one other player was in the same room or nearby — the classic no-alibi kill.</param>
internal sealed record AlibiReport(
    int TimeMs,
    byte VictimId,
    byte KillerId,
    float VictimX,
    float VictimY,
    string? RoomId,
    string? RoomName,
    IReadOnlyList<byte> SameRoom,
    IReadOnlyList<byte> Nearby,
    IReadOnlyList<byte> FarAway,
    bool AloneWithVictim);
