using System.Diagnostics;

namespace HoryTweaks;

internal static class HistoryBenchmark
{
    internal static void Run()
    {
        const int count = 100_000;
        var now = DateTime.Now;
        var source = Enumerable.Range(0, count).Select(i => new ChatLine(now.AddSeconds(i),
            $"Player {i % 15}", i % 10 == 0 ? $"<b>test {i}</b>" : $"Chat message {i}")).ToArray();
        var before = new List<string>(count);
        var after = new List<ChatLine>(count);
        void Old()
        {
            before.Clear();
            foreach (var line in source)
                before.Add($"<color=#84B6E5>{line.Time:HH:mm}</color> {LocalPages.Plain(line.Name)}  {LocalPages.Plain(line.Text)}");
        }
        void Current()
        {
            after.Clear();
            foreach (var line in source) after.Add(new(line.Time, line.Name, line.Text));
        }
        void Measure(string name, Action action)
        {
            action();
            var samples = new double[9];
            for (int i = 0; i < samples.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                action();
                samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            long startBytes = GC.GetAllocatedBytesForCurrentThread();
            action();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            Console.WriteLine($"{name}: {samples.Order().ElementAt(4):F3} ms, {bytes} bytes");
        }
        Measure("Format on receipt", Old);
        Measure("Store raw fields", Current);
        string Read(int page) => LocalPages.Render("/history", after, page, 6, true, ChatLine.Append);
        foreach (int page in new[] { 1, 2, 8000, int.MaxValue })
            if (Read(page) != LocalPages.Render("/history", before, page, 6, true)) throw new Exception("History mismatch");
        Measure("Read 1000 stored pages", () => { for (int i = 1; i <= 1000; i++) LocalPages.Render("/history", before, i, 6, true); });
        Measure("Format 1000 pages on demand", () => { for (int i = 1; i <= 1000; i++) Read(i); });
    }
}
