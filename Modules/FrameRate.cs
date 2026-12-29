using System;

namespace HoryTweaks;

// Sample frame counters every half second. Weight slow and fast samples by elapsed time.
internal sealed class FrameRate
{
    private readonly (int Frame, double Time)[] samples = new (int, double)[11];
    private int next, count;
    internal int Value { get; private set; }

    internal void Reset() => next = count = Value = 0;

    private (int Frame, double Time) Last => samples[(next + samples.Length - 1) % samples.Length];
    internal bool Due(double now) => count == 0 || now < Last.Time || now - Last.Time >= 0.5;

    internal void Sample(int frame, double now)
    {
        if (!double.IsFinite(now)) return;
        if (count > 0)
        {
            if (now < Last.Time || frame < Last.Frame) Reset();
            else if (!Due(now)) return;
        }
        samples[next] = (frame, now);
        next = (next + 1) % samples.Length;
        count = Math.Min(count + 1, samples.Length);
        if (count < 2) return;
        var first = samples[count == samples.Length ? next : 0];
        Value = (int)Math.Round((frame - first.Frame) / (now - first.Time));
    }
}
