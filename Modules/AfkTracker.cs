using System.Collections.Generic;

namespace HoryTweaks;

internal sealed class AfkTracker
{
    private readonly Dictionary<int, (float X, float Y, float Since, float Last)> samples = new();
    private (int Threshold, bool SpawnOnly, int Penalty) settings;

    internal void Configure(int threshold, bool spawnOnly, int penalty)
    {
        if (settings == (threshold, spawnOnly, penalty)) return;
        Clear();
        settings = (threshold, spawnOnly, penalty);
    }

    internal void Clear() => samples.Clear();
    internal void Forget(int id) => samples.Remove(id);

    internal bool Check(int id, float x, float y, float now, byte map)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(now) ||
            settings.SpawnOnly && !MapArea.AtSpawn(map, x, y))
        {
            Forget(id);
            return false;
        }

        bool seen = samples.TryGetValue(id, out var sample);
        float dx = x - sample.X, dy = y - sample.Y;
        if (!seen || now < sample.Last || now - sample.Last >= 1.5f || dx * dx + dy * dy >= 0.05f * 0.05f)
            sample = (x, y, now, now);

        bool due = now - sample.Since >= settings.Threshold;
        if (due) sample.Since = now;
        sample.Last = now;
        samples[id] = sample;
        return due;
    }
}
