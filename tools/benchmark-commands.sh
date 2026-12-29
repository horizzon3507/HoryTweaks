#!/usr/bin/env bash
# Compare command matching only. No Unity, translation or player enumeration.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp Modules/ChatCommand.cs "$work/"
git show e8320628:Modules/CommandHelper.cs > "$work/legacy.txt"
{
  echo 'static class Legacy {'
  sed -n '/public class Cmd/,/^    };/p' "$work/legacy.txt" | sed -E 's/Translator.Get\("([^"]+)"\)/"\1"/g'
  echo 'public static string Match(string t) {'
  sed -n '/string textCmd = t.Split/,/if (v != null && !v.HasVariable/p' "$work/legacy.txt"
  echo 'return null; return u?.Name[0]; } }'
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

string[] inputs = ["/help", "/s", "/see", "/kick alp", "/cban red", "/mapvote", "/public", "/unknown"];
string Current(string input) => ChatCommand.Match(input, out _)?.Name;
foreach (var input in inputs)
    if (Legacy.Match(input) != Current(input)) throw new Exception(input);
(double Time, double Bytes) Measure(Func<string, string> match, int iterations)
{
    int sum = 0;
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    var start = Stopwatch.GetTimestamp();
    for (int i = 0; i < iterations; i++)
        foreach (string input in inputs)
            sum += match(input)?.Length ?? 0;
    var elapsed = Stopwatch.GetElapsedTime(start);
    if (sum == 0) throw new Exception("No matches");
    double count = iterations * inputs.Length;
    return (elapsed.TotalNanoseconds / count, (GC.GetAllocatedBytesForCurrentThread() - allocated) / count);
}
Measure(Legacy.Match, 3000);
Measure(Current, 3000);
double[] ratios = new double[7];
for (int i = 0; i < ratios.Length; i++)
{
    var (before, oldBytes) = Measure(Legacy.Match, 10000);
    var (after, newBytes) = Measure(Current, 10000);
    ratios[i] = before / after;
    Console.WriteLine($"{before:F1} vs {after:F1} ns, {oldBytes:F1} vs {newBytes:F1} B per lookup");
}
Array.Sort(ratios);
Console.WriteLine($"Median lookup speedup: {ratios[3]:F1}x");
CS
DOTNET_TieredCompilation=0 dotnet run --project "$work" -c Release -p:NuGetAudit=false
