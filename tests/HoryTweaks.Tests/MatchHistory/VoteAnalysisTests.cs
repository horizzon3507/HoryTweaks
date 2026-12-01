using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Core.MatchHistory.Analysis;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class VoteAnalysisTests
{
    private static MatchPlayer Player(byte id, bool impostor = false) =>
        new(id, $"P{id}", 0, 0, impostor, false, false, MatchPlayerState.Alive, 0, 0, 0, "", "", "");

    private static MatchEvent Ev(int timeMs, MatchEventKind kind, byte actor, byte target, int value = 0) =>
        new(timeMs, kind, actor, target, value, 0f, 0f);

    private static MatchEvent Vote(int timeMs, byte actor, byte target) =>
        Ev(timeMs, MatchEventKind.Vote, actor, target);

    private static MatchRecord Rec(MatchPlayer[] players, MatchEvent[] events) =>
        new(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            60_000,
            0,
            1f,
            false,
            false,
            0,
            true,
            players,
            events,
            [],
            null,
            null,
            null);

    private static VoteDeceptionReport Deception(VoteReport report, byte playerId) =>
        Assert.Single(report.Deception, d => d.PlayerId == playerId);

    [Fact]
    public void Impostor_voting_an_ejected_innocent_scores_full_induction()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Vote(2001, 1, 2),
            Vote(2002, 3, 2),
            Vote(2003, 2, 0),
            Vote(2004, 4, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 2),
            Ev(3100, MatchEventKind.MeetingEnd, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(0, meeting.Index);
        Assert.Equal(1000, meeting.StartTimeMs);
        Assert.Equal(MatchEventKind.EmergencyMeeting, meeting.Kind);
        Assert.Equal(1, meeting.Initiator);
        Assert.Equal(MatchIds.Unknown, meeting.ReportedBody);
        Assert.Equal([0, 1, 2, 3, 4], meeting.Participants);
        Assert.True(meeting.HasVoteData);
        Assert.True(meeting.ResultRecorded);
        Assert.Equal(3000, meeting.ResultTimeMs);
        Assert.Equal(2, meeting.Ejected);
        Assert.False(meeting.EjectedWasImpostor);
        Assert.False(meeting.Tie);

        Assert.Equal(5, meeting.Votes.Count);
        Assert.Equal(VoteVerdict.VotedInnocent, meeting.Votes[0].Verdict);
        Assert.Equal(VoteVerdict.VotedInnocent, meeting.Votes[1].Verdict);
        Assert.Equal(VoteVerdict.VotedInnocent, meeting.Votes[2].Verdict);
        Assert.Equal(VoteVerdict.HitImpostor, meeting.Votes[3].Verdict);
        Assert.Equal(VoteVerdict.Skipped, meeting.Votes[4].Verdict);

        // The impostor fed the cascade: full credit. Crew voters committed the errors instead.
        Assert.Equal(1.0, Deception(report, 0).WrongVotesInduced);
        Assert.Equal(0, Deception(report, 0).WrongVotesCommitted);
        Assert.Equal(1, Deception(report, 1).WrongVotesCommitted);
        Assert.Equal(1, Deception(report, 3).WrongVotesCommitted);
        Assert.Equal(0, Deception(report, 2).WrongVotesCommitted);
        Assert.Equal(0.0, Deception(report, 2).WrongVotesInduced);

        var entry = Assert.Single(Deception(report, 0).Meetings);
        Assert.Equal(0, entry.MeetingIndex);
        Assert.Equal(1000, entry.MeetingTimeMs);
        Assert.Equal(0, entry.WrongVotesCommitted);
        Assert.Equal(1.0, entry.WrongVotesInduced);
    }

    [Fact]
    public void Tie_on_an_innocent_scores_half_induction()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Vote(2001, 1, 2),
            Vote(2002, 2, 0),
            Vote(2003, 3, 0),
            Vote(2004, 4, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown, value: 1)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.True(meeting.Tie);
        Assert.Equal(MatchIds.Unknown, meeting.Ejected);
        Assert.Null(meeting.EjectedWasImpostor);

        // Innocent 2 tied at the top with impostor 0: a wrong majority that failed to eject.
        Assert.Equal(0.5, Deception(report, 0).WrongVotesInduced);
        Assert.Equal(1, Deception(report, 1).WrongVotesCommitted);
        Assert.Equal(0, Deception(report, 3).WrongVotesCommitted);
    }

    [Fact]
    public void Skip_majority_scores_no_induction()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, MatchIds.Skipped),
            Vote(2001, 1, MatchIds.Skipped),
            Vote(2002, 2, MatchIds.Skipped),
            Vote(2003, 3, 1),
            Vote(2004, 4, MatchIds.Missed),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(VoteVerdict.Skipped, meeting.Votes[0].Verdict);
        Assert.Equal(VoteVerdict.NotVoted, meeting.Votes[4].Verdict);

        // Skip strictly dominated the table: the single wrong vote never became a majority.
        foreach (var deception in report.Deception)
        {
            Assert.Equal(0.0, deception.WrongVotesInduced);
        }

        // Voting an innocent is still a committed error even when it changes nothing.
        Assert.Equal(1, Deception(report, 3).WrongVotesCommitted);
    }

    [Fact]
    public void Skip_strictly_dominating_an_innocent_scores_no_half_credit()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Vote(2001, 1, MatchIds.Skipped),
            Vote(2002, 2, MatchIds.Skipped),
            Vote(2003, 3, MatchIds.Skipped),
            Vote(2004, 4, 2),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        // Innocent 2 gathered 2 votes but skip gathered 3: no wrong majority, no credit.
        Assert.Equal(0.0, Deception(report, 0).WrongVotesInduced);
        Assert.Equal(1, Deception(report, 4).WrongVotesCommitted);
    }

    [Fact]
    public void Ejected_impostor_scores_nothing()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 1, 0),
            Vote(2001, 2, 0),
            Vote(2002, 3, 0),
            Vote(2003, 4, 0),
            Vote(2004, 0, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 0)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(0, meeting.Ejected);
        Assert.True(meeting.EjectedWasImpostor);
        Assert.Equal(VoteVerdict.HitImpostor, meeting.Votes[0].Verdict);

        foreach (var deception in report.Deception)
        {
            Assert.Equal(0, deception.WrongVotesCommitted);
            Assert.Equal(0.0, deception.WrongVotesInduced);
        }
    }

    [Fact]
    public void Anonymous_votes_classify_but_never_attribute()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, MatchIds.Unknown, 2),
            Vote(2001, MatchIds.Unknown, 2),
            Vote(2002, MatchIds.Unknown, 2),
            Vote(2003, MatchIds.Unknown, 0),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 2)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(2, meeting.Ejected);
        Assert.False(meeting.EjectedWasImpostor);
        Assert.True(meeting.HasVoteData);
        Assert.Equal(VoteVerdict.VotedInnocent, meeting.Votes[0].Verdict);

        // An innocent was ejected, yet anonymity hides who fed the cascade: nobody can be credited.
        foreach (var deception in report.Deception)
        {
            Assert.Equal(0, deception.WrongVotesCommitted);
            Assert.Equal(0.0, deception.WrongVotesInduced);
        }
    }

    [Fact]
    public void Two_impostors_voting_the_ejected_innocent_both_score()
    {
        MatchPlayer[] players =
            [Player(0, impostor: true), Player(1, impostor: true), Player(2), Player(3), Player(4), Player(5)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.BodyReport, 2, 5),
            Vote(2000, 0, 3),
            Vote(2001, 1, 3),
            Vote(2002, 2, 3),
            Vote(2003, 4, 3),
            Vote(2004, 3, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 3)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(MatchEventKind.BodyReport, meeting.Kind);
        Assert.Equal(5, meeting.ReportedBody);

        // Timing inside a vote is not recorded, so each impostor takes the full credit.
        Assert.Equal(1.0, Deception(report, 0).WrongVotesInduced);
        Assert.Equal(1.0, Deception(report, 1).WrongVotesInduced);
        Assert.Equal(1, Deception(report, 2).WrongVotesCommitted);
        Assert.Equal(1, Deception(report, 4).WrongVotesCommitted);
    }

    [Fact]
    public void Dead_disconnected_and_ejected_players_leave_later_meetings()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(100, MatchEventKind.Kill, 0, 4),
            Ev(150, MatchEventKind.Disconnect, 3, MatchIds.Unknown),
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Vote(2001, 1, 2),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 2),
            Ev(5000, MatchEventKind.EmergencyMeeting, 0, MatchIds.Unknown),
            Vote(6000, 0, MatchIds.Skipped),
            Vote(6001, 1, MatchIds.Skipped),
            Ev(7000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        Assert.Equal(2, report.Meetings.Count);
        // Player 4 died and player 3 disconnected before the first meeting.
        Assert.Equal([0, 1, 2], report.Meetings[0].Participants);
        // Player 2 was ejected in the first meeting and is gone from the second.
        Assert.Equal([0, 1], report.Meetings[1].Participants);
        Assert.Equal(1, report.Meetings[1].Index);
    }

    [Fact]
    public void Meetings_without_vote_data_are_listed_and_score_nothing()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown),
            Ev(3100, MatchEventKind.MeetingEnd, MatchIds.Unknown, MatchIds.Unknown),
            Ev(5000, MatchEventKind.BodyReport, 1, 2)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        Assert.Equal(2, report.Meetings.Count);

        var first = report.Meetings[0];
        Assert.False(first.HasVoteData);
        Assert.Empty(first.Votes);
        Assert.True(first.ResultRecorded);

        // The record ends mid-meeting: still listed, result missing, nothing breaks.
        var second = report.Meetings[1];
        Assert.False(second.HasVoteData);
        Assert.False(second.ResultRecorded);
        Assert.Null(second.ResultTimeMs);
        Assert.Equal(MatchIds.Unknown, second.Ejected);
        Assert.Null(second.EjectedWasImpostor);

        foreach (var deception in report.Deception)
        {
            Assert.Equal(0, deception.WrongVotesCommitted);
            Assert.Equal(0.0, deception.WrongVotesInduced);
        }
    }

    [Fact]
    public void Missed_and_dead_votes_count_as_not_voted()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 1, MatchIds.Missed),
            Vote(2001, 2, MatchIds.DeadVote),
            Vote(2002, 3, MatchIds.Skipped),
            Vote(2003, 0, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(VoteVerdict.NotVoted, meeting.Votes[0].Verdict);
        Assert.Equal(VoteVerdict.NotVoted, meeting.Votes[1].Verdict);
        Assert.Equal(VoteVerdict.Skipped, meeting.Votes[2].Verdict);
    }

    [Fact]
    public void Deception_entries_track_their_meeting_across_the_match()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2), Player(3), Player(4)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Vote(2001, 1, 2),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 2),
            Ev(5000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(6000, 0, 4),
            Vote(6001, 1, 4),
            Ev(7000, MatchEventKind.MeetingResult, MatchIds.Unknown, 4)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        Assert.Equal(2, report.Meetings.Count);

        var impostor = Deception(report, 0);
        Assert.Equal(2.0, impostor.WrongVotesInduced);
        Assert.Equal(2, impostor.Meetings.Count);
        Assert.Equal(0, impostor.Meetings[0].MeetingIndex);
        Assert.Equal(1000, impostor.Meetings[0].MeetingTimeMs);
        Assert.Equal(1, impostor.Meetings[1].MeetingIndex);
        Assert.Equal(5000, impostor.Meetings[1].MeetingTimeMs);

        var crew = Deception(report, 1);
        Assert.Equal(2, crew.WrongVotesCommitted);
        Assert.Equal(2, crew.Meetings.Count);
    }

    [Fact]
    public void Vote_for_an_unknown_player_id_is_unresolved()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchEvent[] events =
        [
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 1, 50),
            Vote(2001, 2, MatchIds.Skipped),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, MatchIds.Unknown)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Equal(VoteVerdict.Unknown, meeting.Votes[0].Verdict);
        Assert.Equal(0, Deception(report, 1).WrongVotesCommitted);
    }

    [Fact]
    public void Record_without_meetings_yields_empty_meetings_but_full_roster()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1)];
        var report = VoteAnalysis.Build(Rec(players, []));

        Assert.Empty(report.Meetings);
        Assert.Equal(2, report.Deception.Count);
        Assert.Equal(0.0, Deception(report, 0).WrongVotesInduced);
    }

    [Fact]
    public void Orphan_votes_outside_any_meeting_are_ignored()
    {
        MatchPlayer[] players = [Player(0, impostor: true), Player(1), Player(2)];
        MatchEvent[] events =
        [
            Vote(500, 0, 2),
            Ev(1000, MatchEventKind.EmergencyMeeting, 1, MatchIds.Unknown),
            Vote(2000, 0, 2),
            Ev(3000, MatchEventKind.MeetingResult, MatchIds.Unknown, 2)
        ];

        var report = VoteAnalysis.Build(Rec(players, events));

        var meeting = Assert.Single(report.Meetings);
        Assert.Single(meeting.Votes);
    }
}
