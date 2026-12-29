using System;

namespace HoryTweaks;

internal static class OptionSteps
{
    // Player selectors reserve -1 for the automatic choice.
    internal static int? Wrap(int value, int count, bool forward, int first = 0)
    {
        if (count <= 0) return value;
        int last = count - 1;
        if (value != (forward ? last : first)) return null;
        return forward ? first : last;
    }

    internal static float Next(float value, float min, float max, float step, int count, bool cooldown = false)
    {
        if (count > 0 && value >= max) return min;
        if (count < 0 && value <= min) return max;
        if (cooldown && value == 0.001f && count > 0) value = 0f;
        return Math.Clamp(value + step * count, min, max);
    }
}
