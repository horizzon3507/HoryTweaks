using System.Diagnostics;
using UnityEngine;

namespace HoryTweaks.Infrastructure.Diagnostics;

/// <summary>
/// Low-overhead slow-section probe for Unity main-thread code. Timing is always cheap; strings and
/// logging only happen after a section crosses its millisecond threshold and cooldown.
/// </summary>
internal static class MainThreadDurationLogger
{
    private const double DefaultThresholdMs = 8.0;
    private const double LogCooldownSeconds = 5.0;

    private static readonly object Sync = new();
    private static readonly Dictionary<string, double> LastLogTimes = new(StringComparer.Ordinal);

    internal static long Start() => Stopwatch.GetTimestamp();

    internal static double ElapsedMs(long startTimestamp) =>
        (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;

    internal static void LogIfSlow(string section, long startTimestamp, double thresholdMs = DefaultThresholdMs)
    {
        double elapsedMs = ElapsedMs(startTimestamp);
        if (elapsedMs < thresholdMs)
            return;

        double now = Time.unscaledTimeAsDouble;
        lock (Sync)
        {
            if (LastLogTimes.TryGetValue(section, out double lastLog) && now - lastLog < LogCooldownSeconds)
                return;

            LastLogTimes[section] = now;
        }

        BAUPlugin.Logger.Warning($"Slow main-thread section '{section}': {elapsedMs:F1}ms.", "Performance");
    }
}
