#!/usr/bin/env bash
# Pending timers only. Excludes registration, callback execution and rendering.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp Modules/LateTask.cs "$work/"
git show e8320628:Modules/LateTask.cs | sed 's/namespace HoryTweaks;/namespace Legacy;/' > "$work/Legacy.cs"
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
using System.Diagnostics;
using HoryTweaks;

static (double ns, long bytes) Measure(Action<float> update, int frames)
{
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < frames; i++) update(1f / 60f);
    var ns = Stopwatch.GetElapsedTime(start).TotalNanoseconds;
    return (ns / frames, (GC.GetAllocatedBytesForCurrentThread() - allocated) / frames);
}

foreach (var size in new[] { 0, 1, 5, 15, 100, 1000 })
{
    int count = 0;
    void Run() => count++;
    for (int i = 0; i < size; i++)
    {
        new Legacy.LateTask(Run, 10000f, "");
        new LateTask(Run, 10000f, "");
    }
    int frames = Math.Min(30000, 2000000 / Math.Max(size, 1));
    Measure(Legacy.LateTask.Update, frames);
    Measure(LateTask.Update, frames);
    var old = new double[7];
    var current = new double[7];
    long before = 0, after = 0;
    for (int k = 0; k < old.Length; ++k)
    {
        (old[k], before) = Measure(Legacy.LateTask.Update, frames);
        (current[k], after) = Measure(LateTask.Update, frames);
    }
    if (count != 0) throw new Exception("Unexpected early execution");
    Legacy.LateTask.Update(10001);
    LateTask.Update(10001);
    if (count != 2 * size || LateTask.Count != 0 || Legacy.LateTask.Tasks.Count != 0)
        throw new Exception("Missing or repeated callbacks");
    Array.Sort(old);
    Array.Sort(current);
    Console.WriteLine($"{size} pending: {old[3]:F1} vs {current[3]:F1} ns, {before} vs {after} B/update, {old[3]/current[3]:F1}x");
}

static class Logger
{
    internal static void Info(string text, string tag) { }
    internal static void Error(string text, string tag, bool escape) => throw new Exception(text);
}
CS
DOTNET_TieredCompilation=0 dotnet run --project "$work" -c Release -p:NuGetAudit=false
