namespace HoryTweaks;

internal readonly record struct IntroCooldown(float Initial, float Delay)
{
    internal static IntroCooldown? Choose(int mode, bool chat, float cooldown, bool disablePeace) =>
        mode == 3 ? chat ? new(5, 18) : new(8, 13) :
        cooldown == 0.001f && !disablePeace ? new(5, 13) : null;
}
