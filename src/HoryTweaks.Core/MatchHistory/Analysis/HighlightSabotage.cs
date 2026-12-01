namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// Editorial vocabulary for the sabotage systems recorded in the <c>Value</c> of
/// <see cref="MatchEventKind.SabotageStart"/>/<see cref="MatchEventKind.SabotageEnd"/> events.
/// The recorder stores <c>(int)SystemTypes</c> of the game; the numeric constants below are the
/// enum values of the pinned game version (AmongUs.GameLibs.Steam 2026.9.29), duplicated here
/// because Core must stay Unity-free and the game's own enum cannot be referenced.
/// Shared by the highlight score, the chapter builder and the mark list.
/// </summary>
internal static class HighlightSabotage
{
    // SystemTypes values verified against the game assembly of the pinned 2026.9.29 game libs:
    //   Reactor = 3, Electrical = 7, LifeSupp = 8, Comms = 14, Doors = 16, Laboratory = 21,
    //   MushroomMixupSabotage = 57, HeliSabotage = 58.
    // Laboratory is MIRA HQ's reactor: the reactor sabotage there targets it instead of Reactor.
    // HeliSabotage is the Airship helicopter crash countdown, a reactor-class critical.
    private const int Reactor = 3;
    private const int Electrical = 7;
    private const int LifeSupp = 8;
    private const int Comms = 14;
    private const int Doors = 16;
    private const int Laboratory = 21;
    private const int MushroomMixupSabotage = 57;
    private const int HeliSabotage = 58;

    /// <summary>
    /// Whether the system is a countdown-critical sabotage: leaving it unfixed ends the match.
    /// Critical means rector-class — <c>Reactor</c>, <c>LifeSupp</c> (O2), <c>Laboratory</c> and
    /// <c>HeliSabotage</c> — while lights (<c>Electrical</c>), <c>Comms</c> and <c>Doors</c> are
    /// mere disruption. <c>MushroomMixupSabotage</c> also counts as disruption: it scrambles
    /// appearances for a fixed short time and carries no fail countdown, closer in spirit to
    /// comms than to reactor. Unknown values default to critical on purpose: room systems are
    /// never sabotage targets, so an unrecognized value is either a modded sabotage or a newer
    /// game version's countdown, both of which belong in a highlight reel rather than out of it.
    /// </summary>
    internal static bool IsCritical(int systemTypeValue) => systemTypeValue is not (Electrical or Comms or Doors or MushroomMixupSabotage);

    /// <summary>
    /// The game's own <c>SystemTypes</c> enum name for the value, or null when the value belongs
    /// to no known system (modded or newer game). Names are the canonical keys of
    /// <see cref="MatchRoomNames"/>, so display lookup downstream needs no further mapping.
    /// </summary>
    internal static string? SystemTypeName(int systemTypeValue) => systemTypeValue switch
    {
        Reactor => "Reactor",
        Electrical => "Electrical",
        LifeSupp => "LifeSupp",
        Comms => "Comms",
        Doors => "Doors",
        Laboratory => "Laboratory",
        MushroomMixupSabotage => "MushroomMixupSabotage",
        HeliSabotage => "HeliSabotage",
        _ => KnownRoomName(systemTypeValue)
    };

    /// <summary>
    /// Brazilian Portuguese display name of the sabotaged system, reusing <see cref="MatchRoomNames"/>
    /// so the editorial layer speaks the same room vocabulary as the alibi tab. Unknown values
    /// return null rather than a fabricated name.
    /// </summary>
    internal static string? DisplayNamePtBr(int systemTypeValue)
    {
        string? name = SystemTypeName(systemTypeValue);
        return name != null ? MatchRoomNames.DisplayName(name) : null;
    }

    /// <summary>
    /// Values outside the eight sabotage-capable systems still map onto ordinary room systems.
    /// A sabotage event should never carry one, but naming it beats dropping it when a corrupt
    /// or modded record does — the mark list is a forensic artifact, not a filter.
    /// </summary>
    private static string? KnownRoomName(int systemTypeValue) => systemTypeValue switch
    {
        0 => "Hallway",
        1 => "Storage",
        2 => "Cafeteria",
        4 => "UpperEngine",
        5 => "Nav",
        6 => "Admin",
        9 => "Shields",
        10 => "MedBay",
        11 => "Security",
        12 => "Weapons",
        13 => "LowerEngine",
        15 => "ShipTasks",
        17 => "Sabotage",
        18 => "Decontamination",
        19 => "Launchpad",
        20 => "LockerRoom",
        22 => "Balcony",
        23 => "Office",
        24 => "Greenhouse",
        25 => "Dropship",
        26 => "Decontamination2",
        27 => "Outside",
        28 => "Specimens",
        29 => "BoilerRoom",
        30 => "VaultRoom",
        31 => "Cockpit",
        32 => "Armory",
        33 => "Kitchen",
        34 => "ViewingDeck",
        35 => "HallOfPortraits",
        36 => "CargoBay",
        37 => "Ventilation",
        38 => "Showers",
        39 => "Engine",
        40 => "Brig",
        41 => "MeetingRoom",
        42 => "Records",
        43 => "Lounge",
        44 => "GapRoom",
        45 => "MainHall",
        46 => "Medical",
        47 => "Decontamination3",
        48 => "Zipline",
        49 => "MiningPit",
        50 => "FishingDock",
        51 => "RecRoom",
        52 => "Lookout",
        53 => "Beach",
        54 => "Highlands",
        55 => "Jungle",
        56 => "SleepingQuarters",
        _ => null
    };
}
