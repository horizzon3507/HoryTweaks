// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/PresetOptionItem.cs
namespace HoryTweaks;

public sealed class PresetOptionItem(int initial, TabGroup tab)
    : IndexedOption<int>(0, "Preset", initial, tab, true, new IntegerValueRule(0, 4, 1))
{
    public override int GetValue() => CurrentPreset;
    public override string GetString() => Main.PresetNames[CurrentValue].Value;
}
