using System;
using System.IO;

namespace HoryTweaks;

internal static class AtomicFile
{
    internal static void Write(string path, Action<string> write)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            write(temp);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}

internal static class LogExport
{
    internal static string Copy(string source, string root, string version, DateTime now)
    {
        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        string folder = Directory.CreateDirectory(Path.Combine(root, "HT-logs")).FullName;
        string name = Path.Combine(folder, $"HT-{version}-{now:yyyy-MM-dd_HH.mm.ss}");
        for (int i = 0; ; i++)
        {
            string target = i == 0 ? name + ".log" : $"{name}-{i}.log";
            FileStream output;
            try { output = File.Open(target, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
            catch (IOException) when (File.Exists(target)) { continue; }
            try
            {
                using (output) input.CopyTo(output);
                return target;
            }
            catch
            {
                File.Delete(target);
                throw;
            }
        }
    }
}
