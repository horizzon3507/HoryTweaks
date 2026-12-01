using HoryTweaks.Core.MatchHistory;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchRoomNamesTests
{
    [Theory]
    [InlineData("Hallway", "Corredor")]
    [InlineData("Storage", "Depósito")]
    [InlineData("Cafeteria", "Refeitório")]
    [InlineData("Reactor", "Reator")]
    [InlineData("UpperEngine", "Motor Superior")]
    [InlineData("Nav", "Navegação")]
    [InlineData("Admin", "Administração")]
    [InlineData("Electrical", "Elétrica")]
    [InlineData("LifeSupp", "O2")]
    [InlineData("Shields", "Escudos")]
    [InlineData("MedBay", "Enfermaria")]
    [InlineData("Security", "Segurança")]
    [InlineData("Weapons", "Armas")]
    [InlineData("LowerEngine", "Motor Inferior")]
    [InlineData("Comms", "Comunicações")]
    [InlineData("ShipTasks", "Tarefas da Nave")]
    [InlineData("Doors", "Portas")]
    [InlineData("Sabotage", "Sabotagem")]
    [InlineData("Decontamination", "Descontaminação")]
    [InlineData("Launchpad", "Plataforma")]
    [InlineData("LockerRoom", "Vestiário")]
    [InlineData("Laboratory", "Laboratório")]
    [InlineData("Balcony", "Sacada")]
    [InlineData("Office", "Escritório")]
    [InlineData("Greenhouse", "Estufa")]
    [InlineData("Dropship", "Cápsula")]
    [InlineData("Outside", "Exterior")]
    [InlineData("Specimens", "Sala de Amostras")]
    [InlineData("BoilerRoom", "Caldeira")]
    [InlineData("VaultRoom", "Caixa-forte")]
    [InlineData("Cockpit", "Cabine")]
    [InlineData("Armory", "Arsenal")]
    [InlineData("Kitchen", "Cozinha")]
    [InlineData("ViewingDeck", "Deck panorâmico")]
    [InlineData("HallOfPortraits", "Salão de retratos")]
    [InlineData("CargoBay", "Cargas")]
    [InlineData("Ventilation", "Ventilação")]
    [InlineData("Showers", "Duchas")]
    [InlineData("Engine", "Casa de máquinas")]
    [InlineData("Brig", "Alojamentos")]
    [InlineData("MeetingRoom", "Sala de reunião")]
    [InlineData("Records", "Sala de arquivos")]
    [InlineData("Lounge", "Saguão")]
    [InlineData("GapRoom", "Sala suspensa")]
    [InlineData("MainHall", "Salão principal")]
    [InlineData("Medical", "Ala médica")]
    [InlineData("Zipline", "Tirolesa")]
    [InlineData("MiningPit", "Poço de Mineração")]
    [InlineData("FishingDock", "Cais")]
    [InlineData("RecRoom", "Zona de Respingo")]
    [InlineData("Lookout", "Gávea")]
    [InlineData("Beach", "Praia")]
    [InlineData("Highlands", "O Penhasco")]
    [InlineData("Jungle", "Selva")]
    [InlineData("SleepingQuarters", "O Dormitório")]
    [InlineData("MushroomMixupSabotage", "Confusão de Cogumelos")]
    [InlineData("HeliSabotage", "Sabotagem do Helicóptero")]
    public void DisplayName_covers_the_vanilla_system_type_room_ids(string roomId, string expected)
    {
        Assert.Equal(expected, MatchRoomNames.DisplayName(roomId));
    }

    [Theory]
    [InlineData("Cafeteria", "Cafeteria")]
    [InlineData("Nav", "Navigation")]
    [InlineData("LifeSupp", "O2")]
    [InlineData("LowerEngine", "Lower Engine")]
    [InlineData("HallOfPortraits", "Hall of Portraits")]
    [InlineData("Engine", "Engine Room")]
    [InlineData("FishingDock", "Dock")]
    [InlineData("SleepingQuarters", "The Dorm")]
    [InlineData("Specimens", "Specimen Room")]
    [InlineData("Highlands", "The Cliffs")]
    public void DisplayNameEn_returns_english_room_names(string roomId, string expected)
    {
        Assert.Equal(expected, MatchRoomNames.DisplayNameEn(roomId));
    }

    [Theory]
    [InlineData("Navigation", "Navegação")]
    [InlineData("Navigations", "Navegação")]
    [InlineData("Communications", "Comunicações")]
    [InlineData("Lab", "Laboratório")]
    [InlineData("O2", "O2")]
    [InlineData("LifeSupport", "O2")]
    [InlineData("Medbay", "Enfermaria")]
    [InlineData("Vault", "Caixa-forte")]
    [InlineData("Dock", "Cais")]
    [InlineData("Decontamination2", "Descontaminação Superior")]
    [InlineData("Decontamination3", "Descontaminação Inferior")]
    public void DisplayName_accepts_common_room_id_aliases(string roomId, string expected)
    {
        Assert.Equal(expected, MatchRoomNames.DisplayName(roomId));
    }

    [Fact]
    public void DisplayName_is_case_insensitive_for_known_ids()
    {
        Assert.Equal("Refeitório", MatchRoomNames.DisplayName("cafeteria"));
        Assert.Equal("Hall of Portraits", MatchRoomNames.DisplayNameEn("hallofportraits"));
    }

    [Fact]
    public void DisplayName_splits_camel_case_for_unknown_ids()
    {
        Assert.Equal("Mycelium Caverns", MatchRoomNames.DisplayName("MyceliumCaverns"));
        Assert.Equal("O2 Prototype", MatchRoomNames.DisplayNameEn("O2Prototype"));
    }

    [Fact]
    public void DisplayName_preserves_empty_and_non_camel_case_unknown_ids()
    {
        Assert.Equal("", MatchRoomNames.DisplayName(""));
        Assert.Equal("custom room", MatchRoomNames.DisplayName("custom room"));
    }
}
