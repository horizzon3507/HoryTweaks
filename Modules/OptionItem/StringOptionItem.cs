// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/StringOptionItem.cs
namespace HoryTweaks;

public sealed class StringOptionItem(int id, string name, int initial, TabGroup tab, bool single, string[] choices)
    : IndexedOption<int>(id, name, initial, tab, single, new IntegerValueRule(0, choices.Length - 1, 1))
{
    public string[] Selections { get; } = choices;
    public override string GetString() => Selections[CurrentValue];
}
