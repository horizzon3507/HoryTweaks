namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Reconstructs every meeting of a recorded match — participants, votes, ejection and real role of the
/// ejected — and scores the deception behind each vote. Meetings recorded before votes were captured
/// are still listed, flagged as carrying no vote data, and simply score nothing.
/// </summary>
internal static class VoteAnalysis
{
    /// <summary>
    /// Deception credit for an impostor vote on an innocent who topped the vote table but was not ejected.
    /// </summary>
    internal const double PartialInductionCredit = 0.5;

    /// <summary>
    /// Builds the full vote reconstruction of a match. Never throws on malformed or truncated event streams:
    /// orphan votes are ignored, meetings missing their result are reported as-is.
    /// </summary>
    internal static VoteReport Build(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var impostorById = new Dictionary<byte, bool>(record.Players.Count);
        foreach (var player in record.Players)
        {
            impostorById[player.Id] = player.IsImpostor;
        }

        var meetings = ScanMeetings(record, impostorById);
        var deception = ScoreDeception(record, meetings, impostorById);
        return new VoteReport(meetings, deception);
    }

    private static List<VoteMeeting> ScanMeetings(MatchRecord record, Dictionary<byte, bool> impostorById)
    {
        var meetings = new List<VoteMeeting>();
        var eliminated = new HashSet<byte>();
        MeetingBuilder? open = null;

        foreach (var matchEvent in record.Events)
        {
            switch (matchEvent.Kind)
            {
                case MatchEventKind.Kill:
                    eliminated.Add(matchEvent.Target);
                    break;

                case MatchEventKind.Disconnect:
                    eliminated.Add(matchEvent.Actor);
                    break;

                case MatchEventKind.Ejected:
                    eliminated.Add(matchEvent.Target);
                    break;

                case MatchEventKind.BodyReport:
                case MatchEventKind.EmergencyMeeting:
                    if (open != null)
                    {
                        // A meeting never closes twice in a clean recording; if one is still open the
                        // record is corrupt or truncated, so close it as-is before starting the next.
                        meetings.Add(open.Finish(impostorById));
                    }

                    if (matchEvent.Kind == MatchEventKind.BodyReport)
                    {
                        // The reported body was necessarily dead before the meeting opened, even in
                        // records too old or too corrupt to carry the kill event itself.
                        eliminated.Add(matchEvent.Target);
                    }

                    open = new MeetingBuilder(meetings.Count, matchEvent, SnapshotParticipants(record, eliminated));
                    break;

                case MatchEventKind.Vote:
                    open?.AddVote(matchEvent, impostorById);
                    break;

                case MatchEventKind.MeetingResult:
                    if (open != null)
                    {
                        open.SetResult(matchEvent);
                        eliminated.Add(matchEvent.Target);
                        meetings.Add(open.Finish(impostorById));
                        open = null;
                    }
                    else
                    {
                        eliminated.Add(matchEvent.Target);
                    }

                    break;

                case MatchEventKind.MeetingEnd:
                    if (open != null)
                    {
                        meetings.Add(open.Finish(impostorById));
                        open = null;
                    }

                    break;
            }
        }

        if (open != null)
            meetings.Add(open.Finish(impostorById));

        return meetings;
    }

    private static byte[] SnapshotParticipants(MatchRecord record, HashSet<byte> eliminated)
    {
        var participants = new List<byte>(record.Players.Count);
        foreach (var player in record.Players)
        {
            if (!eliminated.Contains(player.Id))
                participants.Add(player.Id);
        }

        return participants.ToArray();
    }

    private static IReadOnlyList<VoteDeceptionReport> ScoreDeception(
        MatchRecord record,
        List<VoteMeeting> meetings,
        Dictionary<byte, bool> impostorById)
    {
        var committedTotals = new Dictionary<byte, int>();
        var inducedTotals = new Dictionary<byte, double>();
        var entriesByPlayer = new Dictionary<byte, List<VoteDeceptionEntry>>();

        foreach (var meeting in meetings)
        {
            if (!meeting.HasVoteData)
                continue;

            var committedDelta = new Dictionary<byte, int>();
            var inducedDelta = new Dictionary<byte, double>();

            foreach (var vote in meeting.Votes)
            {
                // Only confirmed non-impostors err; an impostor voting an innocent is manipulating,
                // and that credit is scored below rather than double-counted as a mistake.
                if (vote.Verdict == VoteVerdict.VotedInnocent
                    && impostorById.TryGetValue(vote.Actor, out bool voterIsImpostor)
                    && !voterIsImpostor)
                {
                    committedDelta[vote.Actor] = committedDelta.GetValueOrDefault(vote.Actor) + 1;
                }
            }

            if (meeting.ResultRecorded)
            {
                if (meeting.Ejected != MatchIds.Unknown
                    && impostorById.TryGetValue(meeting.Ejected, out bool ejectedIsImpostor)
                    && !ejectedIsImpostor)
                {
                    // An innocent was ejected: every impostor who voted for them started or fed the
                    // cascade. Vote timing is not recorded, so each of them takes the full credit.
                    ScoreInduction(meeting, meeting.Ejected, 1.0, impostorById, inducedDelta);
                }
                else if (meeting.Ejected == MatchIds.Unknown)
                {
                    ScoreWrongMajority(meeting, impostorById, inducedDelta);
                }
            }

            MergeDeltas(meeting, committedDelta, inducedDelta, committedTotals, inducedTotals, entriesByPlayer);
        }

        var playerIds = new SortedSet<byte>();
        foreach (var player in record.Players)
        {
            playerIds.Add(player.Id);
        }

        foreach (var id in committedTotals.Keys)
        {
            playerIds.Add(id);
        }

        foreach (var id in inducedTotals.Keys)
        {
            playerIds.Add(id);
        }

        var reports = new List<VoteDeceptionReport>(playerIds.Count);
        foreach (var id in playerIds)
        {
            reports.Add(new VoteDeceptionReport(
                id,
                committedTotals.GetValueOrDefault(id),
                inducedTotals.GetValueOrDefault(id),
                entriesByPlayer.TryGetValue(id, out var entries) ? entries : (IReadOnlyList<VoteDeceptionEntry>)[]));
        }

        return reports;
    }

    /// <summary>
    /// Nobody was ejected, yet an innocent may still have topped the vote table — the manipulation worked,
    /// the execution merely failed. The bar is the highest count any option reached, skip included: when
    /// skip strictly dominates, the table never truly rallied behind the innocent and nobody is credited.
    /// </summary>
    private static void ScoreWrongMajority(
        VoteMeeting meeting,
        Dictionary<byte, bool> impostorById,
        Dictionary<byte, double> inducedDelta)
    {
        var countByTarget = new Dictionary<byte, int>();
        int skipCount = 0;
        int maxPlayerCount = 0;

        foreach (var vote in meeting.Votes)
        {
            if (vote.Target == MatchIds.Skipped)
            {
                skipCount++;
            }
            else if (IsPlayerTarget(vote.Target))
            {
                int count = countByTarget.GetValueOrDefault(vote.Target) + 1;
                countByTarget[vote.Target] = count;
                if (count > maxPlayerCount)
                    maxPlayerCount = count;
            }
        }

        if (maxPlayerCount == 0)
            return;

        int bar = Math.Max(maxPlayerCount, skipCount);
        foreach (var (target, count) in countByTarget)
        {
            if (count != bar)
                continue;

            if (!impostorById.TryGetValue(target, out bool targetIsImpostor) || targetIsImpostor)
                continue;

            ScoreInduction(meeting, target, PartialInductionCredit, impostorById, inducedDelta);
        }
    }

    /// <summary>
    /// Credits every confirmed impostor who voted for <paramref name="target"/> in this meeting.
    /// Anonymous votes carry no actor and can never be attributed, so they score nothing.
    /// </summary>
    private static void ScoreInduction(
        VoteMeeting meeting,
        byte target,
        double credit,
        Dictionary<byte, bool> impostorById,
        Dictionary<byte, double> inducedDelta)
    {
        foreach (var vote in meeting.Votes)
        {
            if (vote.Target != target)
                continue;

            if (impostorById.TryGetValue(vote.Actor, out bool voterIsImpostor) && voterIsImpostor)
            {
                inducedDelta[vote.Actor] = inducedDelta.GetValueOrDefault(vote.Actor) + credit;
            }
        }
    }

    private static void MergeDeltas(
        VoteMeeting meeting,
        Dictionary<byte, int> committedDelta,
        Dictionary<byte, double> inducedDelta,
        Dictionary<byte, int> committedTotals,
        Dictionary<byte, double> inducedTotals,
        Dictionary<byte, List<VoteDeceptionEntry>> entriesByPlayer)
    {
        foreach (var (actor, committed) in committedDelta)
        {
            committedTotals[actor] = committedTotals.GetValueOrDefault(actor) + committed;
            double induced = inducedDelta.GetValueOrDefault(actor);
            AddEntry(entriesByPlayer, actor, new VoteDeceptionEntry(meeting.Index, meeting.StartTimeMs, committed, induced));
        }

        foreach (var (actor, induced) in inducedDelta)
        {
            if (committedDelta.ContainsKey(actor))
            {
                // Already merged into that player's entry above.
                inducedTotals[actor] = inducedTotals.GetValueOrDefault(actor) + induced;
                continue;
            }

            inducedTotals[actor] = inducedTotals.GetValueOrDefault(actor) + induced;
            AddEntry(entriesByPlayer, actor, new VoteDeceptionEntry(meeting.Index, meeting.StartTimeMs, 0, induced));
        }
    }

    private static void AddEntry(Dictionary<byte, List<VoteDeceptionEntry>> entriesByPlayer, byte playerId, VoteDeceptionEntry entry)
    {
        if (!entriesByPlayer.TryGetValue(playerId, out var entries))
        {
            entries = [];
            entriesByPlayer[playerId] = entries;
        }

        entries.Add(entry);
    }

    private static bool IsPlayerTarget(byte target)
    {
        // Vote targets below MatchIds.DeadVote are real player ids; the rest are the special sentinels.
        return target < MatchIds.DeadVote;
    }

    private static VoteVerdict Classify(byte target, Dictionary<byte, bool> impostorById)
    {
        if (target == MatchIds.Skipped)
            return VoteVerdict.Skipped;

        if (target is MatchIds.Missed or MatchIds.DeadVote or MatchIds.Unknown)
            return VoteVerdict.NotVoted;

        if (impostorById.TryGetValue(target, out bool isImpostor))
            return isImpostor ? VoteVerdict.HitImpostor : VoteVerdict.VotedInnocent;

        return VoteVerdict.Unknown;
    }

    /// <summary>
    /// Mutable assembly state of one meeting while the event stream is scanned.
    /// </summary>
    private sealed class MeetingBuilder
    {
        private readonly MatchEvent _start;
        private readonly byte[] _participants;
        private readonly List<VoteCast> _votes = [];
        private MatchEvent? _result;

        internal MeetingBuilder(int index, MatchEvent start, byte[] participants)
        {
            Index = index;
            _start = start;
            _participants = participants;
        }

        internal int Index { get; }

        internal void AddVote(MatchEvent voteEvent, Dictionary<byte, bool> impostorById)
        {
            _votes.Add(new VoteCast(voteEvent.Actor, voteEvent.Target, Classify(voteEvent.Target, impostorById)));
        }

        internal void SetResult(MatchEvent result)
        {
            _result = result;
        }

        internal VoteMeeting Finish(Dictionary<byte, bool> impostorById)
        {
            byte ejected = MatchIds.Unknown;
            bool tie = false;
            bool overruled = false;
            int? resultTime = null;
            if (_result != null)
            {
                ejected = _result.Target;
                tie = (_result.Value & 1) != 0;
                overruled = (_result.Value & 2) != 0;
                resultTime = _result.TimeMs;
            }

            bool? ejectedWasImpostor = null;
            if (ejected != MatchIds.Unknown && impostorById.TryGetValue(ejected, out bool ejectedIsImpostor))
                ejectedWasImpostor = ejectedIsImpostor;

            return new VoteMeeting(
                Index,
                _start.TimeMs,
                _start.Kind,
                _start.Actor,
                _start.Kind == MatchEventKind.BodyReport ? _start.Target : MatchIds.Unknown,
                _participants,
                _votes.ToArray(),
                _votes.Count > 0,
                _result != null,
                resultTime,
                ejected,
                ejectedWasImpostor,
                tie,
                overruled);
        }
    }
}
