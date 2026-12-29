#!/usr/bin/env bash
# Compare identical inputs with the original moderation routine from this repository.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp Modules/ChatText.cs Modules/AccessList.cs Modules/LogExport.cs "$work/"
{
    echo 'static class Legacy {'
    git show e8320628:Modules/Utils.cs | sed -n '/public static string RemoveDiacritics/,/^    }/p'
    git show e8320628:Modules/Utils.cs | sed -n '/public static int CheckAccessLevel/,/^    }/p'
    echo '}'
} > "$work/Legacy.cs"
cat > "$work/Benchmark.csproj" <<'PROJECT'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
PROJECT
cat > "$work/Program.cs" <<'CS'
using HoryTweaks;
using System.Diagnostics;

string[] data = ["start", "oi bora jogar", "OlÁ! 𝖬 ﬃ. Ææ ã 123 😅", new string('é', 120), new string('a', 120)];
var bmp = new string(Enumerable.Range(0, 65536).Select(i => (char)i).ToArray());
foreach (string value in data.Append(bmp).Append("𝖬𝖭𝖯𝖰𝖱𝖲𝖳𝖶𝖷𝖸𝖹"))
    if (Legacy.RemoveDiacritics(value) != ChatText.Normalize(value)) throw new Exception("Output mismatch");
Console.WriteLine("Parity verified");

double Measure(Func<string,string> normalize, int count)
{
    int sum = 0;
    var timer = new Stopwatch();
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    timer.Start();
    for (int i = 0; i < count; i++) sum += normalize(data[i % data.Length]).Length;
    timer.Stop();
    long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
    double ns = timer.Elapsed.TotalNanoseconds / count;
    Console.WriteLine($"{normalize.Method.Name}: {ns:F1} ns, {allocated / count} B, checksum {sum / count}");
    return ns;
}
var ratios = new double[5];
for (int i = 0; i < ratios.Length; i++)
    ratios[i] = Measure(Legacy.RemoveDiacritics, 3000) / Measure(ChatText.Normalize, 300000);
Array.Sort(ratios);
Console.WriteLine($"Median speedup: {ratios[2]:F1}x");
// Compare moderation including file reads, normalization and permissions for an ordinary player.
var directory = Directory.CreateDirectory(Path.Combine(BanManager.DataPath, "HT-DATA")).FullName;
var files = new[] { "VIP.txt", "Moderator.txt", "Admin.txt" }.Select(f => Path.Combine(directory, f)).ToArray();
foreach (var path in files) File.WriteAllText(path, "example#9999");
string words = Path.Combine(directory, "Deniedwords.txt");
const string code = "player#1234";
var counters = new Dictionary<int, int>();
bool Before(string input) => Legacy.CheckAccessLevel(code) == 0 &&
    File.ReadAllLines(words).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#"))
        .Any(term => Legacy.RemoveDiacritics(input).Trim().Contains(term, StringComparison.OrdinalIgnoreCase));
AccessList Fresh() => new(files[0], files[1], files[2]);
var access = Fresh();
bool After(string input)
{
    int? permission = null;
    return access.ShouldPenalize(words, ChatText.Normalize(input).Trim(), true, 42, code, ref permission, counters, 1);
}
double TimeFilter(Func<string, bool> filter, int count)
{
    var watch = Stopwatch.StartNew();
    for (int i = 0; i < count; i++)
    {
        bool match = i % 20 == 19;
        if (filter(match ? "oi TÉRM000!" : data[i % data.Length]) != match) throw new Exception("Decision mismatch");
    }
    return watch.Elapsed.TotalMicroseconds / count;
}
foreach (int size in new[] { 5, 50 })
{
    File.WriteAllLines(words, Enumerable.Range(0, size).Select(i => $"term{i:000}"));
    TimeFilter(Before, 20);
    TimeFilter(After, 20);
    foreach (bool cold in new[] { true, false })
    {
        for (int i = 0; i < ratios.Length; i++)
        {
            double before = TimeFilter(Before, 40);
            double after = TimeFilter(input => { if (cold) access = Fresh(); return After(input); }, 400);
            ratios[i] = before / after;
        }
        Array.Sort(ratios);
        Console.WriteLine($"Moderation, {size} terms, {(cold ? "fresh" : "cached")} filter, 5% hits: {ratios[2]:F1}x");
    }
}
static class BanManager { internal static string DataPath => AppContext.BaseDirectory; }
static class Logger { internal static void Exception(Exception e, string tag) => throw e; }
CS
DOTNET_TieredCompilation=0 dotnet run --project "$work" -c Release -p:NuGetAudit=false
