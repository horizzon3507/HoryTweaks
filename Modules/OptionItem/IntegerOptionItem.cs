// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/IntegerOptionItem.cs
namespace HoryTweaks;

public sealed class IntegerOptionItem(int id, string name, int initial, TabGroup tab, bool single, IntegerValueRule rule)
    : IndexedOption<int>(id, name, initial, tab, single, rule)
{
    public override int GetInt() => Selected;
    public override float GetFloat() => Selected;
}
