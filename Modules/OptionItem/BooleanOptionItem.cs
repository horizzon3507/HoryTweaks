// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/BooleanOptionItem.cs
namespace HoryTweaks;

public sealed class BooleanOptionItem(int id, string name, bool initial, TabGroup tab, bool single)
    : OptionItem(id, name, initial ? 1 : 0, tab, single)
{
    public override int GetValue()
    {
        int value = CurrentEntry.Value;
        return value is 0 or 1 ? value : DefaultValue;
    }
    public override string GetString() => GetBool() ? "✓" : "X";
    public override void SetValue(int value) => base.SetValue(value & 1);
}
