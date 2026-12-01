using HoryTweaks.Core.MatchHistory;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchHistoryRetentionTests
{
    private static readonly DateTime Start = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static List<string> Names(int count)
    {
        return [.. Enumerable.Range(0, count).Select(i => MatchHistoryRetention.FileNameFor(Start.AddMinutes(i)))];
    }

    private static List<(string FileName, long SizeBytes)> Files(int count, long sizeBytes = 1)
    {
        return [.. Names(count).Select(name => (name, sizeBytes))];
    }

    [Fact]
    public void Retention_defaults_are_100_matches_or_512_mib()
    {
        Assert.Equal(100, MatchHistoryRetention.MaxMatches);
        Assert.Equal(512L * 1024 * 1024, MatchHistoryRetention.MaxTotalBytes);
    }

    [Fact]
    public void SelectForDeletion_keeps_the_newest_and_returns_the_oldest()
    {
        var files = Files(MatchHistoryRetention.MaxMatches + 5);
        var shuffled = files.OrderBy(_ => Guid.NewGuid()).ToList();

        var deleted = MatchHistoryRetention.SelectForDeletion(shuffled);

        var expected = files.Take(5).Select(f => f.FileName).Reverse().ToList();
        Assert.Equal(expected.OrderBy(n => n, StringComparer.Ordinal), deleted.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void Foreign_files_are_never_selected_or_counted()
    {
        var files = Files(MatchHistoryRetention.MaxMatches);
        files.Add(("notes.txt", 10L));
        files.Add(("match-bad.htmatch", 10L));
        files.Add((MatchHistoryRetention.FileNameFor(Start) + ".tmp", 10L));

        Assert.Empty(MatchHistoryRetention.SelectForDeletion(files));
        Assert.Equal(MatchHistoryRetention.MaxMatches, MatchHistoryRetention.NewestFirst(files.Select(f => f.FileName)).Count);
    }

    [Fact]
    public void NewestFirst_orders_by_start_time()
    {
        var names = Names(3);

        Assert.Equal([names[2], names[1], names[0]], MatchHistoryRetention.NewestFirst(names));
    }

    [Fact]
    public void FileNameFor_produces_a_match_file_name()
    {
        Assert.True(MatchHistoryRetention.IsMatchFile(MatchHistoryRetention.FileNameFor(new DateTime(2025, 12, 31, 23, 59, 59, 999, DateTimeKind.Utc))));
    }

    [Fact]
    public void FileNameFor_formats_the_utc_timestamp()
    {
        Assert.Equal(
            "match-20251231T235959007Z.htmatch",
            MatchHistoryRetention.FileNameFor(new DateTime(2025, 12, 31, 23, 59, 59, 7, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData("match-20251231T235959007Z.htmatch", true)]
    [InlineData("match-2025123T235959007Z.htmatch", false)]
    [InlineData("match-20251231T23595900Z.htmatch", false)]
    [InlineData("match-20251231T2359590070Z.htmatch", false)]
    [InlineData("match-20251231t235959007Z.htmatch", false)]
    [InlineData("match-20251231T235959007z.htmatch", false)]
    [InlineData("match-20251231T235959007Z.HTMATCH", false)]
    [InlineData("match-20251231T235959007Z.htmatch.bak", false)]
    [InlineData("match-20251231T235959007Z.htmatch ", false)]
    [InlineData("xmatch-20251231T235959007Z.htmatch", false)]
    public void IsMatchFile_matches_only_the_exact_pattern(string name, bool expected)
    {
        Assert.Equal(expected, MatchHistoryRetention.IsMatchFile(name));
    }

    [Fact]
    public void SelectForDeletion_returns_the_oldest_matches_newest_first()
    {
        var files = Files(MatchHistoryRetention.MaxMatches + 5);

        var deleted = MatchHistoryRetention.SelectForDeletion(files);

        Assert.Equal(files.Take(5).Select(f => f.FileName).Reverse(), deleted);
    }

    [Fact]
    public void SelectForDeletion_honours_a_custom_count_limit()
    {
        var files = Files(5);

        Assert.Equal(
            [files[2].FileName, files[1].FileName, files[0].FileName],
            MatchHistoryRetention.SelectForDeletion(files, maxMatches: 2));
    }

    [Fact]
    public void SelectForDeletion_enforces_the_total_byte_cap_newest_first()
    {
        const long size = 150L * 1024 * 1024;
        var files = Files(6, size);

        var deleted = MatchHistoryRetention.SelectForDeletion(files, maxMatches: 100, maxTotalBytes: 512L * 1024 * 1024);

        Assert.Equal([files[2].FileName, files[1].FileName, files[0].FileName], deleted);
    }

    [Fact]
    public void SelectForDeletion_keeps_files_that_exactly_fill_the_byte_cap()
    {
        const long size = 256L * 1024 * 1024;
        var files = Files(2, size);

        Assert.Empty(MatchHistoryRetention.SelectForDeletion(files, maxMatches: 100, maxTotalBytes: 512L * 1024 * 1024));
    }

    [Fact]
    public void SelectForDeletion_keeps_the_newest_match_even_when_it_exceeds_the_byte_cap()
    {
        var files = Files(2, 600L * 1024 * 1024);

        var deleted = MatchHistoryRetention.SelectForDeletion(files, maxMatches: 100, maxTotalBytes: 512L * 1024 * 1024);

        Assert.Equal([files[0].FileName], deleted);
    }

    [Fact]
    public void SelectForDeletion_treats_negative_sizes_as_zero()
    {
        var files = Files(2, -100);

        Assert.Empty(MatchHistoryRetention.SelectForDeletion(files, maxMatches: 2, maxTotalBytes: 1));
    }

    [Fact]
    public void SelectForDeletion_returns_empty_when_the_limits_are_not_exceeded()
    {
        Assert.Empty(MatchHistoryRetention.SelectForDeletion(Files(MatchHistoryRetention.MaxMatches)));
        Assert.Empty(MatchHistoryRetention.SelectForDeletion([]));
        Assert.Empty(MatchHistoryRetention.NewestFirst([]));
    }

    [Fact]
    public void SelectForDeletion_deletes_every_match_when_count_limit_is_zero()
    {
        var files = Files(3);

        Assert.Equal(
            [files[2].FileName, files[1].FileName, files[0].FileName],
            MatchHistoryRetention.SelectForDeletion(files, maxMatches: 0));
    }

    [Fact]
    public void NewestFirst_orders_matches_within_the_same_second()
    {
        var start = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var a = MatchHistoryRetention.FileNameFor(start.AddMilliseconds(1));
        var b = MatchHistoryRetention.FileNameFor(start.AddMilliseconds(20));
        var c = MatchHistoryRetention.FileNameFor(start.AddMilliseconds(300));

        Assert.Equal([c, b, a], MatchHistoryRetention.NewestFirst([a, c, b]));
    }
}
