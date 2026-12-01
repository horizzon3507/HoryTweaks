namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// What one recorded vote effectively was, judged by its target alone.
/// </summary>
internal enum VoteVerdict
{
    /// <summary>The vote targeted a player who was an impostor.</summary>
    HitImpostor,

    /// <summary>The vote targeted a player who was not an impostor.</summary>
    VotedInnocent,

    /// <summary>The voter actively skipped (<see cref="MatchIds.Skipped"/>).</summary>
    Skipped,

    /// <summary>No effective vote: missed the window, dead vote, or otherwise empty.</summary>
    NotVoted,

    /// <summary>The target is a player id that does not belong to this match, so no verdict is possible.</summary>
    Unknown
}

/// <summary>
/// One vote cast in a meeting. <see cref="Actor"/> is <see cref="MatchIds.Unknown"/> when the lobby
/// had anonymous votes enabled; attribution-dependent analysis then silently skips it.
/// </summary>
internal sealed record VoteCast(byte Actor, byte Target, VoteVerdict Verdict);

/// <summary>
/// One reconstructed meeting, from the report or emergency button that opened it to the recorded result.
/// </summary>
/// <param name="Index">Zero-based order of the meeting within the match.</param>
/// <param name="StartTimeMs">Time of the body report or emergency call, relative to the start of recording.</param>
/// <param name="Kind"><see cref="MatchEventKind.BodyReport"/> or <see cref="MatchEventKind.EmergencyMeeting"/>.</param>
/// <param name="Initiator">Player who reported the body or pressed the button.</param>
/// <param name="ReportedBody">Victim of the reported body, or <see cref="MatchIds.Unknown"/> for emergency meetings.</param>
/// <param name="Participants">Players still alive and connected when the meeting started, in match roster order.</param>
/// <param name="Votes">Every vote recorded for this meeting, in event order.</param>
/// <param name="HasVoteData">False for meetings from older records that predate vote recording; they are listed but carry no data.</param>
/// <param name="ResultRecorded">Whether a <see cref="MatchEventKind.MeetingResult"/> event exists for this meeting.</param>
/// <param name="ResultTimeMs">Time of the result event, or null when the record was truncated before it.</param>
/// <param name="Ejected">Ejected player id, or <see cref="MatchIds.Unknown"/> when nobody was ejected (or no result was recorded).</param>
/// <param name="EjectedWasImpostor">Real role of the ejected player; null when nobody was ejected or the player is unknown.</param>
/// <param name="Tie">The result was a tie.</param>
/// <param name="Overruled">The result was overruled.</param>
internal sealed record VoteMeeting(
    int Index,
    int StartTimeMs,
    MatchEventKind Kind,
    byte Initiator,
    byte ReportedBody,
    IReadOnlyList<byte> Participants,
    IReadOnlyList<VoteCast> Votes,
    bool HasVoteData,
    bool ResultRecorded,
    int? ResultTimeMs,
    byte Ejected,
    bool? EjectedWasImpostor,
    bool Tie,
    bool Overruled);

/// <summary>
/// One player's deception-relevant score within a single meeting. Only meetings where the player
/// committed wrong votes or induced them carry an entry.
/// </summary>
internal sealed record VoteDeceptionEntry(
    int MeetingIndex,
    int MeetingTimeMs,
    int WrongVotesCommitted,
    double WrongVotesInduced);

/// <summary>
/// Deception scorecard of one player. <see cref="WrongVotesCommitted"/> counts votes on innocent players
/// cast by confirmed non-impostors — impostors voting innocents are manipulating, not erring, and their
/// credit lives in <see cref="WrongVotesInduced"/>: +1 per vote on an ejected innocent, +0.5 per vote on an
/// innocent who topped the vote table without being ejected.
/// </summary>
internal sealed record VoteDeceptionReport(
    byte PlayerId,
    int WrongVotesCommitted,
    double WrongVotesInduced,
    IReadOnlyList<VoteDeceptionEntry> Meetings);

/// <summary>
/// Full vote reconstruction of a recorded match: every meeting plus the per-player deception scorecard.
/// </summary>
internal sealed record VoteReport(
    IReadOnlyList<VoteMeeting> Meetings,
    IReadOnlyList<VoteDeceptionReport> Deception);
