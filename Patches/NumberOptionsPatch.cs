using AmongUs.GameOptions;
using UnityEngine;

namespace HoryTweaks;

// https://github.com/astra1dev/AUnlocker/blob/main/src/OptionsPatches.cs
[HarmonyPatch(typeof(NumberOption))]
public static class NumberOptionSteps
{
    [HarmonyPatch(nameof(NumberOption.Increase)), HarmonyPrefix]
    public static bool Increase(NumberOption __instance) => Move(__instance, 1);

    [HarmonyPatch(nameof(NumberOption.Decrease)), HarmonyPrefix]
    public static bool Decrease(NumberOption __instance) => Move(__instance, -1);

    private static bool Move(NumberOption option, int direction)
    {
        var range = option.ValidRange;
        float value = option.Value;
        if (!Utils.IsLobby && (direction > 0 ? value < range.max : value > range.min)) return true;
#if !ANDROID
        direction *= Hotkeys.IncrementMultiplier;
#endif
        option.Value = OptionSteps.Next(value, range.min, range.max, option.Increment, direction,
            option.Title == StringNames.GameKillCooldown);
        option.UpdateValue();
        option.OnValueChanged.Invoke(option);
        return false;
    }
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Initialize))]
public static class NumberOption_Initialize
{
    public static void Postfix(NumberOption __instance)
    {
        if (ModGameOptionsMenu.OptionList.ContainsKey(__instance.Pointer)) return;
        var title = __instance.Title;
        __instance.Increment = title switch
        {
            StringNames.GameVotingTime or StringNames.GameDiscussTime or
                StringNames.EscapeTime or StringNames.FinalEscapeTime => 5f,
            StringNames.GameKillCooldown => 0.5f,
            StringNames.GamePlayerSpeed or StringNames.SeekerFinalSpeed or
                StringNames.GameCrewLight or StringNames.GameImpostorLight or
                StringNames.CrewmateFlashlightSize or StringNames.ImpostorFlashlightSize => 0.05f,
            _ => 1f
        };

        if (title == StringNames.GameKillCooldown) __instance.ValidRange = new FloatRange(0.001f, 900f);
        else if (title == StringNames.JudgeTaskRequirement) __instance.ValidRange = new FloatRange(0f, 100f);
        else if (Utils.isHideNSeek || Utils.IsLobby && title is not (StringNames.GameNumImpostors or StringNames.GamePlayerSpeed))
            __instance.ValidRange = new FloatRange(0f, 900f);
    }
}
