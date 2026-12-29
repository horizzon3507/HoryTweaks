// https://github.com/Yumenopai/TownOfHost_Y/blob/main/Modules/OptionItem/TextOptionItem.cs
namespace HoryTweaks;

public sealed class TextOptionItem(int id, string name, TabGroup tab) : OptionItem(id, name, 0, tab, true);
