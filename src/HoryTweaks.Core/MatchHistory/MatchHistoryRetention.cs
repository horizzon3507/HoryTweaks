using System.Globalization;
using System.Text.RegularExpressions;

namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// File naming and retention for saved matches. Names sort chronologically, so ordinal order is age order.
/// </summary>
internal static class MatchHistoryRetention
{
    /// <summary>
    /// Maximum number of matches kept on disk.
    /// </summary>
    internal const int MaxMatches = 100;

    /// <summary>
    /// Maximum cumulative size of kept match replays (512 MiB).
    /// </summary>
    internal const long MaxTotalBytes = 512L * 1024 * 1024;

    private static readonly Regex MatchFilePattern = new(@"^match-\d{8}T\d{9}Z\.htmatch$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Builds the file name for a match that started at <paramref name="startedUtc"/>.
    /// </summary>
    internal static string FileNameFor(DateTime startedUtc)
    {
        return "match-" + startedUtc.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture) + ".htmatch";
    }

    /// <summary>
    /// Determines whether a file name was produced by <see cref="FileNameFor"/>.
    /// </summary>
    internal static bool IsMatchFile(string fileName)
    {
        return MatchFilePattern.IsMatch(fileName);
    }

    /// <summary>
    /// Returns the match files among <paramref name="fileNames"/>, newest first.
    /// </summary>
    internal static IReadOnlyList<string> NewestFirst(IEnumerable<string> fileNames)
    {
        return [.. fileNames.Where(IsMatchFile).OrderByDescending(name => name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Selects oldest match files to delete so both the count limit and total byte cap are respected.
    /// The newest valid match is always kept when <paramref name="maxMatches"/> is positive, even if it
    /// alone exceeds <paramref name="maxTotalBytes"/>; otherwise saving a large replay would delete itself.
    /// </summary>
    internal static IReadOnlyList<string> SelectForDeletion(
        IEnumerable<(string FileName, long SizeBytes)> files,
        int maxMatches = MaxMatches,
        long maxTotalBytes = MaxTotalBytes)
    {
        var ordered = files
            .Where(f => IsMatchFile(f.FileName))
            .OrderByDescending(f => f.FileName, StringComparer.Ordinal)
            .ToList();

        if (maxMatches <= 0)
            return [.. ordered.Select(f => f.FileName)];

        var delete = new List<string>();
        int kept = 0;
        long totalBytes = 0;

        foreach (var (fileName, sizeBytes) in ordered)
        {
            long safeSize = Math.Max(sizeBytes, 0L);
            bool withinCount = kept < maxMatches;
            bool withinBytes = kept == 0 || (maxTotalBytes > 0 && safeSize <= maxTotalBytes - totalBytes);

            if (withinCount && withinBytes)
            {
                kept++;
                totalBytes += safeSize;
            }
            else
            {
                delete.Add(fileName);
            }
        }

        return delete;
    }
}
