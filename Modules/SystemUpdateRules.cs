namespace HoryTweaks;

internal static class SystemUpdateRules
{
    internal static bool Checked(SystemTypes system) => system is SystemTypes.LifeSupp or SystemTypes.Comms
        or SystemTypes.Electrical or SystemTypes.Laboratory or SystemTypes.Reactor or SystemTypes.HeliSabotage
        or SystemTypes.MushroomMixupSabotage;

    internal static bool InvalidUpdate(SystemTypes system, byte map, byte amount)
    {
        bool pair = amount is 32 or 33 or 64 or 65;
        bool panel = pair || amount is 16 or 17;
        return system switch
        {
            SystemTypes.LifeSupp => map is not (0 or 1 or 3) || amount is not (64 or 65),
            SystemTypes.Comms => map is 1 or 5 ? !panel : amount != 0,
            SystemTypes.Electrical => map == 5 || amount >= 5,
            SystemTypes.Laboratory => map != 2 || !pair,
            SystemTypes.Reactor => map is 2 or 4 || !pair,
            SystemTypes.HeliSabotage => map != 4 || !panel,
            SystemTypes.MushroomMixupSabotage => true,
            _ => false
        };
    }
}
