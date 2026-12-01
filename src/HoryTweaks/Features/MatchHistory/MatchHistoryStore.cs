using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Infrastructure.Persistence;

namespace HoryTweaks.Features.MatchHistory;

/// <summary>
/// A saved match together with its file name.
/// </summary>
internal sealed record MatchHistoryEntry(string FileName, MatchRecord Record);

/// <summary>
/// One row in the match history list. POV videos are no longer part of the history; every row is a replay.
/// </summary>
internal sealed record MatchHistoryListItem(string FileName, DateTime StartedUtc, MatchRecord Record);

/// <summary>
/// Disk storage for recorded matches. Reads are gated by <see cref="MatchHistoryRules.CanView"/>
/// so recorded data is never readable while a match is in progress.
/// </summary>
internal static class MatchHistoryStore
{
    private const string LogTag = "MatchHistory";
    private const string TempExtension = ".tmp";
    private const string ReplayFolderName = "ReplaysHT";
    private const string LegacyFolderName = "MatchHistory";
    private const string MigrationSentinelFileName = ".migrated";

    private static readonly object FolderLock = new();
    private static readonly object MigrationLock = new();
    private static string? _folderPath;
    private static bool _migrationChecked;

    /// <summary>
    /// Root folder for replay files: Documents/ReplaysHT, falling back to the legacy Better_Data folder
    /// when the Documents folder cannot be resolved. Resolved once because folder relocation is not supported.
    /// </summary>
    internal static string FolderPath
    {
        get
        {
            string? cached = Volatile.Read(ref _folderPath);
            if (cached != null)
                return cached;

            lock (FolderLock)
            {
                _folderPath ??= ResolveFolderPath();
                return _folderPath;
            }
        }
    }

    /// <summary>
    /// Saves a finished match atomically and prunes files beyond the retention limit.
    /// </summary>
    internal static bool Save(MatchRecord record)
    {
        string? folder = TryGetReadyFolder();
        if (folder == null)
            return false;

        try
        {
            string finalPath = Path.Combine(folder, MatchHistoryRetention.FileNameFor(record.StartedUtc));
            string tempPath = finalPath + TempExtension;
            File.WriteAllBytes(tempPath, MatchRecordCodec.Encode(record));
            File.Move(tempPath, finalPath, true);

            PruneMatches(folder);

            BAUPlugin.Logger.Log($"Saved match history ({record.Events.Count} events, {record.Frames.Count} frames)", LogTag);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return false;
        }
    }

    /// <summary>
    /// Lists saved matches newest first, without position data. Empty while a match is running.
    /// </summary>
    internal static IReadOnlyList<MatchHistoryEntry> List()
    {
        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current))
            return [];

        string? folder = TryGetReadyFolder();
        if (folder == null)
            return [];

        var entries = new List<MatchHistoryEntry>();
        try
        {
            var fileNames = MatchHistoryRetention.NewestFirst(Directory.GetFiles(folder).Select(Path.GetFileName).OfType<string>());
            foreach (string fileName in fileNames)
            {
                var record = ReadRecord(folder, fileName, includeFrames: false);
                if (record != null)
                {
                    entries.Add(new MatchHistoryEntry(fileName, record));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        return entries;
    }

    /// <summary>
    /// Lists every viewable replay newest-first. Kept as a separate row type for callers of the former
    /// combined match/video listing; video rows no longer exist.
    /// </summary>
    internal static IReadOnlyList<MatchHistoryListItem> ListAll()
    {
        return [.. List().Select(entry => new MatchHistoryListItem(entry.FileName, entry.Record.StartedUtc, entry.Record))];
    }

    /// <summary>
    /// Loads a full match including positions. <c>null</c> while a match is running or when unreadable.
    /// </summary>
    internal static MatchRecord? Load(string fileName)
    {
        if (!MatchHistoryRules.CanView(MatchHistoryGameState.Current) || !MatchHistoryRetention.IsMatchFile(fileName))
            return null;

        string? folder = TryGetReadyFolder();
        return folder == null ? null : ReadRecord(folder, fileName, includeFrames: true);
    }

    /// <summary>
    /// Deletes every saved match replay and leftover temporary replay file.
    /// </summary>
    internal static void DeleteAll()
    {
        string? folder = TryGetReadyFolder();
        if (folder == null)
            return;

        string[] files;
        try
        {
            files = Directory.GetFiles(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return;
        }

        foreach (string path in files)
        {
            string fileName = Path.GetFileName(path);
            if (MatchHistoryRetention.IsMatchFile(fileName)
                || fileName.EndsWith(TempExtension, StringComparison.Ordinal))
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    BAUPlugin.Logger.Error(ex, LogTag);
                }
            }
        }
    }

    private static string ResolveFolderPath()
    {
        string legacyFolder = Path.Combine(BetterDataManager.Folders.fileFolderPath, LegacyFolderName);

        try
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrWhiteSpace(documents) && Directory.Exists(documents))
            {
                return Path.Combine(documents, ReplayFolderName);
            }
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Warning($"Could not resolve the Documents folder; using legacy match history folder. {ex.Message}", LogTag);
        }

        return legacyFolder;
    }

    private static string? TryGetReadyFolder()
    {
        try
        {
            string folder = FolderPath;
            Directory.CreateDirectory(folder);
            MigrateLegacyMatchesOnce(folder);
            return folder;
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return null;
        }
    }

    private static void MigrateLegacyMatchesOnce(string targetFolder)
    {
        if (_migrationChecked)
            return;

        lock (MigrationLock)
        {
            if (_migrationChecked)
                return;

            try
            {
                MigrateLegacyMatches(targetFolder);
            }
            catch (Exception ex)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }

            _migrationChecked = true;
        }
    }

    private static void MigrateLegacyMatches(string targetFolder)
    {
        string legacyFolder = Path.Combine(BetterDataManager.Folders.fileFolderPath, LegacyFolderName);
        if (SameFolder(legacyFolder, targetFolder))
            return;

        string sentinelPath = Path.Combine(targetFolder, MigrationSentinelFileName);
        if (File.Exists(sentinelPath))
            return;

        bool allFilesMoved = true;
        if (Directory.Exists(legacyFolder))
        {
            foreach (string sourcePath in Directory.GetFiles(legacyFolder, "*.htmatch"))
            {
                try
                {
                    string fileName = Path.GetFileName(sourcePath);
                    if (fileName.Length == 0)
                        continue;

                    MoveFileWithFallback(sourcePath, Path.Combine(targetFolder, fileName));
                }
                catch (Exception ex)
                {
                    // One locked or corrupted file must never stop the game or the remaining migration.
                    // Leaving the sentinel unwritten lets the next launch retry only what stayed behind.
                    allFilesMoved = false;
                    BAUPlugin.Logger.Error(ex, LogTag);
                }
            }
        }

        if (allFilesMoved)
        {
            PruneMatches(targetFolder);

            string tempSentinelPath = sentinelPath + TempExtension;
            File.WriteAllText(tempSentinelPath, "Legacy Better_Data match history migration completed.\n");
            File.Move(tempSentinelPath, sentinelPath, overwrite: true);
        }
    }

    private static void MoveFileWithFallback(string sourcePath, string targetPath)
    {
        try
        {
            File.Move(sourcePath, targetPath, overwrite: true);
            return;
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        File.Copy(sourcePath, targetPath, overwrite: true);
        File.Delete(sourcePath);
    }

    private static bool SameFolder(string left, string right)
    {
        string fullLeft = Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string fullRight = Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(fullLeft, fullRight, comparison);
    }

    private static void PruneMatches(string folder)
    {
        var files = new List<(string FileName, long SizeBytes)>();
        foreach (string path in Directory.GetFiles(folder))
        {
            string fileName = Path.GetFileName(path);
            if (!MatchHistoryRetention.IsMatchFile(fileName))
                continue;

            try
            {
                files.Add((fileName, new FileInfo(path).Length));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }
        }

        foreach (string fileName in MatchHistoryRetention.SelectForDeletion(files))
        {
            try
            {
                File.Delete(Path.Combine(folder, fileName));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }
        }
    }

    private static MatchRecord? ReadRecord(string folder, string fileName, bool includeFrames)
    {
        try
        {
            return MatchRecordCodec.Decode(File.ReadAllBytes(Path.Combine(folder, fileName)), includeFrames);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            return null;
        }
    }
}
