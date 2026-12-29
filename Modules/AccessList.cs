using System;
using System.IO;

namespace HoryTweaks;

internal sealed class AccessList
{
    private readonly Dictionary<string, int> levels = new(StringComparer.Ordinal);
    private readonly string[] files;
    private long expires;
    private readonly Dictionary<string, WordList> filters = new(StringComparer.Ordinal);

    private sealed class WordList(string path)
    {
        private readonly FileInfo file = new(path);
        private readonly HashSet<string> words = new(StringComparer.OrdinalIgnoreCase);
        private (long Size, DateTime Modified) version;
        private long refreshAt;

        private int shortest;
        private readonly HashSet<int> prefixes = new();

        // Only discard impossible ASCII matches. Unicode comparisons stay with OrdinalIgnoreCase.
        private static int Prefix(char a, char b) => (a | 32) << 8 | (b | 32);

        private bool Possible(string text)
        {
            if (text.Length < shortest) return false;
            if (shortest < 2 || words.Count < 32 || prefixes.Contains(-1)) return true;
            for (int i = 1; i < text.Length; i++)
                if ((text[i - 1] | text[i]) >= 128 || prefixes.Contains(Prefix(text[i - 1], text[i]))) return true;
            return false;
        }

        private bool Matches(string text, bool partial)
        {
            if (!partial) return words.Contains(text);
            if (!Possible(text)) return false;
            foreach (string word in words)
                if (text.Contains(word, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal bool Contains(string text, bool partial)
        {
            file.Refresh();
            long now = Environment.TickCount64;
            var current = (file.Length, file.LastWriteTimeUtc);
            // A cached hit must be verified even when an edit preserved size and timestamp.
            bool cached = current == version && now < refreshAt;
            if (cached && !Matches(text, partial)) return false;
            if (!cached)
            {
                words.Clear();
                prefixes.Clear();
                shortest = int.MaxValue;
            }
            foreach (string line in File.ReadLines(file.FullName))
            {
                string term = line.Trim();
                if (term.Length == 0 || term[0] == '#') continue;
                if (!cached)
                {
                    words.Add(term);
                    shortest = Math.Min(shortest, term.Length);
                    if (term.Length >= 2)
                        prefixes.Add((term[0] | term[1]) >= 128 ? -1 : Prefix(term[0], term[1]));
                }
                else if (partial ? text.Contains(term, StringComparison.OrdinalIgnoreCase)
                    : text.Equals(term, StringComparison.OrdinalIgnoreCase)) return true;
            }
            if (cached)
            {
                refreshAt = 0;
                return false;
            }
            version = current;
            refreshAt = now + 2000;
            return Matches(text, partial);
        }
    }

    internal AccessList(string vip, string moderator, string admin) => files = new[] { vip, moderator, admin };

    internal static string ResolvePath(string folder, string name, string alias = null)
    {
        string path = Path.Combine(folder, name);
        if (alias == null || File.Exists(path)) return path;
        string alternate = Path.Combine(folder, alias);
        return File.Exists(alternate) ? alternate : path;
    }

    internal static bool ValidCode(string code) => code != null &&
        System.Text.RegularExpressions.Regex.IsMatch(code, @"\A[^\W\d]+#[^#\s]+\z");

    internal bool ShouldPenalize(string path, string text, bool partial, int id, string code,
        ref int? level, Dictionary<int, int> counts, int limit)
    {
        if (level > 0) return false;
        try
        {
            if (!filters.TryGetValue(path, out var words)) filters[path] = words = new(path);
            if (!words.Contains(text, partial)) return false;
            level ??= Lookup(code);
            if (level != 0) return false;
            counts[id] = counts.GetValueOrDefault(id) + 1;
            return counts[id] >= limit;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            filters.Remove(path);
            Logger.Exception(e, "Chat moderation");
        }
        return false;
    }

    internal bool Edit(string path, string code, bool remove)
    {
        if (string.IsNullOrWhiteSpace(code) || code != code.Trim() || code[0] == '#' ||
            code == "friendcode#0000" || code.Contains('\n') || code.Contains('\r')) return false;
        var lines = File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
        bool exists = lines.Any(line => line.Trim() == code);
        if (remove && exists)
            AtomicFile.Write(path, temp => File.WriteAllLines(temp, lines.Where(line => line.Trim() != code)));
        else if (!remove && !exists) File.AppendAllText(path, "\n" + code);
        Invalidate();
        return true;
    }

    internal void Invalidate() => expires = 0;

    // Only cosmetic labels may reuse an older snapshot. Commands reload before authorization.
    internal int Lookup(string code, bool label = false)
    {
        if (string.IsNullOrWhiteSpace(code) || code[0] == '#' || code == "friendcode#0000") return 0;
        long now = Environment.TickCount64;
        if (label && now < expires) return levels.GetValueOrDefault(code);
        if (label) levels.Clear();
        for (int i = files.Length - 1; i >= 0; i--)
        {
            try
            {
                foreach (var line in File.ReadLines(files[i]))
                {
                    var entry = line.AsSpan().Trim();
                    if (entry.IsEmpty || entry[0] == '#' || entry.SequenceEqual("friendcode#0000")) continue;
                    if (label) levels.TryAdd(line.Trim(), i + 1);
                    else if (entry.SequenceEqual(code)) return i + 1;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // An unavailable file grants no permissions.
            }
        }
        if (!label) return 0;
        expires = now + 2000;
        return levels.GetValueOrDefault(code);
    }
}

internal static class BanList
{
    internal static bool Contains(IEnumerable<string> lines, string code, string hash)
    {
        code = code?.Trim() ?? "";
        hash = hash?.Trim() ?? "";
        bool hasHash = hash.Length > 0 && hash != "e3b0cb855";
        if (!hasHash && code.Length == 0) return false;
        int suffix = code.IndexOf('#');
        foreach (var line in lines)
        {
            var entry = line.AsSpan().Trim();
            if (entry.IsEmpty || entry[0] == '#') continue;
            int comma = entry.IndexOf(',');
            var friend = comma < 0 ? entry : entry[..comma].Trim();
            if (code.Length > 0 && (friend.SequenceEqual(code) ||
                suffix > 0 && friend.SequenceEqual(code.AsSpan(0, suffix)))) return true;
            if (!hasHash) continue;
            var id = comma < 0 ? entry : entry[(comma + 1)..];
            int end = id.IndexOf(',');
            if ((end < 0 ? id : id[..end]).Trim().SequenceEqual(hash)) return true;
        }
        return false;
    }
}
