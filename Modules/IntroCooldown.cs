namespace HoryTweaks;

internal readonly record struct IntroCooldown(float Initial, float Delay)
{
    // Lightning Kill: no cooldown, after the same short peace the no cooldown setting gives. Exactly 0 is never used.
    internal static IntroCooldown Instant(bool disablePeace) => new(disablePeace ? 0.001f : 5, 13);

    internal static IntroCooldown? Choose(int mode, bool chat, float cooldown, bool disablePeace) =>
        mode == 3 ? chat ? new(5, 18) : new(8, 13) :
        cooldown == 0.001f && !disablePeace ? new(5, 13) : null;
}
