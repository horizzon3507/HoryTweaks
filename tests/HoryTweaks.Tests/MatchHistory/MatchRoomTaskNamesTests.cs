using HoryTweaks.Core.MatchHistory;
using Xunit;

namespace HoryTweaks.Tests.MatchHistory;

public class MatchRoomTaskNamesTests
{
    [Theory]
    [InlineData("FixWiring", "Ligar os fios")]
    [InlineData("SwipeCard", "Passar o cartão")]
    [InlineData("UploadData", "Enviar dados")]
    [InlineData("DownloadData", "Baixar dados")]
    [InlineData("CleanVent", "Limpar o duto")]
    [InlineData("VentCleaning", "Limpar o duto")]
    [InlineData("EmptyGarbage", "Esvaziar o lixo")]
    [InlineData("EmptyChute", "Esvaziar o lixo")]
    [InlineData("FuelEngines", "Abastecer os motores")]
    [InlineData("AlignEngineOutput", "Alinhar o motor")]
    [InlineData("ClearAsteroids", "Destruir asteroides")]
    [InlineData("CalibrateDistributor", "Calibrar o distribuidor")]
    [InlineData("DivertPower", "Desviar energia")]
    [InlineData("ChartCourse", "Traçar a rota")]
    [InlineData("PrimeShields", "Preparar os escudos")]
    [InlineData("StabilizeSteering", "Estabilizar a direção")]
    [InlineData("StartReactor", "Ligar o reator")]
    [InlineData("UnlockManifolds", "Liberar os coletores")]
    [InlineData("SubmitScan", "Escanear")]
    [InlineData("InspectSample", "Examinar a amostra")]
    [InlineData("CleanO2Filter", "Limpar o filtro de O2")]
    [InlineData("OpenWaterways", "Abrir as comportas")]
    [InlineData("ReplaceWaterJug", "Trocar o galão")]
    [InlineData("RebootWifi", "Reiniciar o wifi")]
    [InlineData("MonitorOxygen", "Monitorar o oxigênio")]
    [InlineData("StoreArtifacts", "Guardar artefatos")]
    [InlineData("FillCanisters", "Encher os cilindros")]
    [InlineData("ActivateWeatherNodes", "Ativar os sensores de clima")]
    [InlineData("FixWeatherNode", "Ativar os sensores de clima")]
    [InlineData("InsertKeys", "Colocar as chaves")]
    [InlineData("ResetBreakers", "Ligar os disjuntores")]
    [InlineData("RecordTemperature", "Anotar a temperatura")]
    [InlineData("RepairDrill", "Consertar a broca")]
    [InlineData("AlignTelescope", "Alinhar o telescópio")]
    [InlineData("BuildSandcastle", "Fazer um castelo de areia")]
    [InlineData("ProcessData", "Processar dados")]
    [InlineData("RunDiagnostics", "Rodar o diagnóstico")]
    [InlineData("MeasureWeather", "Medir o clima")]
    [InlineData("PicklePlants", "Regar as plantas")]
    [InlineData("WaterPlants", "Regar as plantas")]
    public void DisplayName_uses_the_briefed_portuguese_task_names(string taskType, string expected)
    {
        Assert.Equal(expected, MatchTaskNames.DisplayName(taskType));
    }

    [Theory]
    [InlineData("ResetReactor", "Reiniciar o reator")]
    [InlineData("FixLights", "Consertar luzes")]
    [InlineData("FixComms", "Consertar as comunicações")]
    [InlineData("RestoreOxy", "Restaurar o oxigênio")]
    [InlineData("AssembleArtifact", "Montar artefato")]
    [InlineData("SortSamples", "Separar amostras")]
    [InlineData("EnterIdCode", "Inserir ID")]
    [InlineData("BuyBeverage", "Comprar bebida")]
    [InlineData("ResetSeismic", "Reiniciar estabilizadores sísmicos")]
    [InlineData("ScanBoardingPass", "Ler cartão de embarque")]
    [InlineData("PolishRuby", "Polir rubi")]
    [InlineData("Decontaminate", "Desinfetar")]
    [InlineData("MakeBurger", "Fazer hambúrguer")]
    [InlineData("UnlockSafe", "Abrir cofre")]
    [InlineData("SortRecords", "Arrumar registros")]
    [InlineData("PutAwayPistols", "Guardar pistolas")]
    [InlineData("FixShower", "Arrumar ducha")]
    [InlineData("CleanToilet", "Limpar banheiro")]
    [InlineData("DressMannequin", "Vestir manequim")]
    [InlineData("PickUpTowels", "Recolher toalhas")]
    [InlineData("RewindTapes", "Rebobinar fitas")]
    [InlineData("StartFans", "Ligar ventilador")]
    [InlineData("DevelopPhotos", "Revelar fotos")]
    [InlineData("GetBiggolSword", "Pegar espada Biggol")]
    [InlineData("PutAwayRifles", "Guardar rifles")]
    [InlineData("StopCharles", "Desviar da rota de colisão")]
    [InlineData("None", "Nenhuma")]
    [InlineData("CatchFish", "Pescar peixe")]
    [InlineData("CollectShells", "Coletar conchas")]
    [InlineData("LiftWeights", "Levantar peso")]
    [InlineData("RoastMarshmallow", "Assar marshmallows")]
    [InlineData("TestFrisbee", "Jogar frisbee")]
    [InlineData("CollectSamples", "Coletar amostras")]
    [InlineData("CollectVegetables", "Coletar legumes")]
    [InlineData("HoistSupplies", "Içar suprimentos")]
    [InlineData("MineOres", "Extrair minérios")]
    [InlineData("PolishGem", "Polir joia")]
    [InlineData("ReplaceParts", "Substituir peças")]
    [InlineData("HelpCritter", "Ajudar animal")]
    [InlineData("CrankGenerator", "Acionar gerador")]
    [InlineData("FixAntenna", "Consertar antena")]
    [InlineData("TuneRadio", "Encontrar sinal")]
    [InlineData("MushroomMixupSabotage", "Confusão de cogumelos")]
    [InlineData("ExtractFuel", "Extrair combustível")]
    [InlineData("MonitorMushroom", "Monitorar cogumelo")]
    [InlineData("PlayVideogame", "Jogar videogame")]
    public void DisplayName_covers_the_remaining_vanilla_task_types(string taskType, string expected)
    {
        Assert.Equal(expected, MatchTaskNames.DisplayName(taskType));
    }

    [Theory]
    [InlineData("FixWiring", "Fix Wiring")]
    [InlineData("SwipeCard", "Swipe Card")]
    [InlineData("UploadData", "Upload Data")]
    [InlineData("DownloadData", "Download Data")]
    [InlineData("VentCleaning", "Clean Vent")]
    [InlineData("EnterIdCode", "Enter Id Code")]
    [InlineData("TestFrisbee", "Throw Frisbee")]
    [InlineData("TuneRadio", "Find Signal")]
    [InlineData("PlayVideogame", "Play Video Game")]
    [InlineData("MonitorMushroom", "Monitor Mushroom")]
    [InlineData("MonitorOxygen", "Monitor Tree")]
    [InlineData("StopCharles", "Avert Crash Course")]
    public void DisplayNameEn_returns_english_task_names(string taskType, string expected)
    {
        Assert.Equal(expected, MatchTaskNames.DisplayNameEn(taskType));
    }

    [Fact]
    public void DisplayName_is_case_insensitive_for_known_task_types()
    {
        Assert.Equal("Ligar os fios", MatchTaskNames.DisplayName("fixwiring"));
        Assert.Equal("Build Sandcastle", MatchTaskNames.DisplayNameEn("buildsandcastle"));
    }

    [Fact]
    public void DisplayName_splits_camel_case_for_unknown_task_types()
    {
        Assert.Equal("Calibrate Oxygen Sensors", MatchTaskNames.DisplayName("CalibrateOxygenSensors"));
        Assert.Equal("O2 Filter Plus", MatchTaskNames.DisplayNameEn("O2FilterPlus"));
    }

    [Fact]
    public void DisplayName_preserves_empty_and_non_camel_case_unknown_task_types()
    {
        Assert.Equal("", MatchTaskNames.DisplayName(""));
        Assert.Equal("custom task", MatchTaskNames.DisplayName("custom task"));
    }
}
