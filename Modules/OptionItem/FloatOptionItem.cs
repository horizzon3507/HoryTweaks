// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/FloatOptionItem.cs
namespace HoryTweaks;

public sealed class FloatOptionItem(int id, string name, float initial, TabGroup tab, bool single, FloatValueRule rule)
    : IndexedOption<float>(id, name, initial, tab, single, rule)
{
    public override int GetInt() => (int)Selected;
    public override float GetFloat() => Selected;
}
