using System.Text;

namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// Bilingual display names for the room ids captured in <see cref="MatchRoomData.Id"/>.
/// The canonical keys are the game's <c>SystemTypes</c> names; a few common long-form aliases
/// are included because older protocol documentation and modded capture paths spell them differently.
/// </summary>
internal static class MatchRoomNames
{
    private static readonly Dictionary<string, (string PtBr, string En)> Names = BuildNames();

    /// <summary>
    /// Returns the Brazilian Portuguese display name for a room id. Unknown ids are split at
    /// camel-case boundaries and returned unchanged otherwise, so modded maps remain readable.
    /// </summary>
    internal static string DisplayName(string roomId) => Lookup(roomId, ptBr: true);

    /// <summary>
    /// Returns the English display name for a room id, using the same unknown-id fallback as
    /// <see cref="DisplayName"/>.
    /// </summary>
    internal static string DisplayNameEn(string roomId) => Lookup(roomId, ptBr: false);

    private static string Lookup(string roomId, bool ptBr)
    {
        if (string.IsNullOrWhiteSpace(roomId))
            return roomId;

        if (Names.TryGetValue(roomId, out var names))
            return ptBr ? names.PtBr : names.En;

        return SplitCamelCase(roomId);
    }

    private static Dictionary<string, (string PtBr, string En)> BuildNames()
    {
        var names = new Dictionary<string, (string PtBr, string En)>(StringComparer.OrdinalIgnoreCase);

        void Add(string id, string ptBr, string en, params string[] aliases)
        {
            var value = (ptBr, en);
            names[id] = value;
            foreach (string alias in aliases)
                names[alias] = value;
        }

        // SystemTypes shared by several maps, including ehT dlekS, which reuses The Skeld's room ids.
        Add("Hallway", "Corredor", "Hallway");
        Add("Storage", "Depósito", "Storage", "Storeroom");
        Add("Cafeteria", "Refeitório", "Cafeteria");
        Add("Reactor", "Reator", "Reactor");
        Add("UpperEngine", "Motor Superior", "Upper Engine");
        Add("Nav", "Navegação", "Navigation", "Navigation", "Navigations");
        Add("Admin", "Administração", "Admin", "Administrator");
        Add("Electrical", "Elétrica", "Electrical");
        Add("LifeSupp", "O2", "O2", "O2", "Oxygen", "LifeSupport");
        Add("Shields", "Escudos", "Shields");
        Add("MedBay", "Enfermaria", "MedBay", "Medbay", "Med");
        Add("Security", "Segurança", "Security");
        Add("Weapons", "Armas", "Weapons");
        Add("LowerEngine", "Motor Inferior", "Lower Engine");
        Add("Comms", "Comunicações", "Communications", "Communications", "Comm");
        Add("ShipTasks", "Tarefas da Nave", "Ship Tasks");
        Add("Doors", "Portas", "Doors");
        Add("Sabotage", "Sabotagem", "Sabotage");
        Add("Decontamination", "Descontaminação", "Decontamination");
        Add("Decontamination2", "Descontaminação Superior", "Upper Decontamination");
        Add("Decontamination3", "Descontaminação Inferior", "Lower Decontamination");

        // MIRA HQ.
        Add("Launchpad", "Plataforma", "Launchpad");
        Add("LockerRoom", "Vestiário", "Locker Room");
        Add("Laboratory", "Laboratório", "Laboratory", "Lab");
        Add("Balcony", "Sacada", "Balcony");
        Add("Office", "Escritório", "Office");
        Add("Greenhouse", "Estufa", "Greenhouse");
        Add("Dropship", "Cápsula", "Dropship");

        // Polus.
        Add("Outside", "Exterior", "Outside");
        Add("Specimens", "Sala de Amostras", "Specimen Room", "Specimen");
        Add("BoilerRoom", "Caldeira", "Boiler Room");

        // The Airship.
        Add("VaultRoom", "Caixa-forte", "Vault", "Vault");
        Add("Cockpit", "Cabine", "Cockpit");
        Add("Armory", "Arsenal", "Armory");
        Add("Kitchen", "Cozinha", "Kitchen");
        Add("ViewingDeck", "Deck panorâmico", "Viewing Deck");
        Add("HallOfPortraits", "Salão de retratos", "Hall of Portraits");
        Add("CargoBay", "Cargas", "Cargo Bay");
        Add("Ventilation", "Ventilação", "Ventilation");
        Add("Showers", "Duchas", "Showers");
        Add("Engine", "Casa de máquinas", "Engine Room", "EngineRoom");
        Add("Brig", "Alojamentos", "Brig");
        Add("MeetingRoom", "Sala de reunião", "Meeting Room");
        Add("Records", "Sala de arquivos", "Records");
        Add("Lounge", "Saguão", "Lounge");
        Add("GapRoom", "Sala suspensa", "Gap Room");
        Add("MainHall", "Salão principal", "Main Hall");
        Add("Medical", "Ala médica", "Medical");

        // The Fungle.
        Add("Zipline", "Tirolesa", "Zipline");
        Add("MiningPit", "Poço de Mineração", "Mining Pit");
        Add("FishingDock", "Cais", "Dock", "Dock");
        Add("RecRoom", "Zona de Respingo", "Splash Zone");
        Add("Lookout", "Gávea", "Lookout");
        Add("Beach", "Praia", "Beach");
        Add("Highlands", "O Penhasco", "The Cliffs", "Cliffs", "TheCliffs");
        Add("Jungle", "Selva", "Jungle");
        Add("SleepingQuarters", "O Dormitório", "The Dorm", "TheDorm");
        Add("MushroomMixupSabotage", "Confusão de Cogumelos", "Mushroom Mixup");
        Add("HeliSabotage", "Sabotagem do Helicóptero", "Helicopter Sabotage");

        return names;
    }

    private static string SplitCamelCase(string value)
    {
        if (value.Length < 2)
            return value;

        var result = new StringBuilder(value.Length + 8);
        result.Append(value[0]);
        for (int i = 1; i < value.Length; i++)
        {
            char current = value[i];
            char previous = value[i - 1];
            bool startsWord =
                char.IsUpper(current) &&
                (char.IsLower(previous) ||
                 char.IsDigit(previous) ||
                 (char.IsUpper(previous) && i + 1 < value.Length && char.IsLower(value[i + 1])));

            if (startsWord)
                result.Append(' ');

            result.Append(current);
        }

        return result.ToString();
    }
}
