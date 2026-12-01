using System.Text;

namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// Bilingual display names for the task type names captured in <see cref="MatchTaskData.TaskType"/>.
/// Keys cover the current vanilla <c>TaskTypes</c> enum plus stage/display aliases that are useful
/// when reading older records or hand-written metadata.
/// </summary>
internal static class MatchTaskNames
{
    private static readonly Dictionary<string, (string PtBr, string En)> Names = BuildNames();

    /// <summary>
    /// Returns the Brazilian Portuguese display name for a task type. Unknown types are split at
    /// camel-case boundaries and returned unchanged otherwise, so modded tasks remain readable.
    /// </summary>
    internal static string DisplayName(string taskType) => Lookup(taskType, ptBr: true);

    /// <summary>
    /// Returns the English display name for a task type, using the same unknown-type fallback as
    /// <see cref="DisplayName"/>.
    /// </summary>
    internal static string DisplayNameEn(string taskType) => Lookup(taskType, ptBr: false);

    private static string Lookup(string taskType, bool ptBr)
    {
        if (string.IsNullOrWhiteSpace(taskType))
            return taskType;

        if (Names.TryGetValue(taskType, out var names))
            return ptBr ? names.PtBr : names.En;

        return SplitCamelCase(taskType);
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

        // Tasks introduced with The Skeld, MIRA HQ and Polus.
        Add("SubmitScan", "Escanear", "Submit Scan");
        Add("PrimeShields", "Preparar os escudos", "Prime Shields");
        Add("FuelEngines", "Abastecer os motores", "Fuel Engines");
        Add("ChartCourse", "Traçar a rota", "Chart Course");
        Add("StartReactor", "Ligar o reator", "Start Reactor");
        Add("SwipeCard", "Passar o cartão", "Swipe Card");
        Add("ClearAsteroids", "Destruir asteroides", "Clear Asteroids");
        Add("UploadData", "Enviar dados", "Upload Data");
        Add("DownloadData", "Baixar dados", "Download Data");
        Add("InspectSample", "Examinar a amostra", "Inspect Sample");
        Add("EmptyChute", "Esvaziar o lixo", "Empty Chute");
        Add("EmptyGarbage", "Esvaziar o lixo", "Empty Garbage");
        Add("AlignEngineOutput", "Alinhar o motor", "Align Engine Output");
        Add("FixWiring", "Ligar os fios", "Fix Wiring");
        Add("CalibrateDistributor", "Calibrar o distribuidor", "Calibrate Distributor");
        Add("DivertPower", "Desviar energia", "Divert Power");
        Add("UnlockManifolds", "Liberar os coletores", "Unlock Manifolds");
        Add("ResetReactor", "Reiniciar o reator", "Reset Reactor");
        Add("FixLights", "Consertar luzes", "Fix Lights");
        Add("CleanO2Filter", "Limpar o filtro de O2", "Clean O2 Filter");
        Add("FixComms", "Consertar as comunicações", "Fix Communications");
        Add("RestoreOxy", "Restaurar o oxigênio", "Restore Oxygen");
        Add("StabilizeSteering", "Estabilizar a direção", "Stabilize Steering");
        Add("AssembleArtifact", "Montar artefato", "Assemble Artifact");
        Add("SortSamples", "Separar amostras", "Sort Samples");
        Add("MeasureWeather", "Medir o clima", "Measure Weather");
        Add("EnterIdCode", "Inserir ID", "Enter Id Code");
        Add("BuyBeverage", "Comprar bebida", "Buy Beverage");
        Add("ProcessData", "Processar dados", "Process Data");
        Add("RunDiagnostics", "Rodar o diagnóstico", "Run Diagnostics");
        Add("WaterPlants", "Regar as plantas", "Water Plants", "PicklePlants");
        Add("MonitorOxygen", "Monitorar o oxigênio", "Monitor Tree", "MonitorTree");
        Add("StoreArtifacts", "Guardar artefatos", "Store Artifacts", "StoreArtifact");
        Add("FillCanisters", "Encher os cilindros", "Fill Canisters");
        Add("FixWeatherNode", "Ativar os sensores de clima", "Fix Weather Node", "ActivateWeatherNodes");
        Add("InsertKeys", "Colocar as chaves", "Insert Keys");
        Add("ResetSeismic", "Reiniciar estabilizadores sísmicos", "Reset Seismic Stabilizers");
        Add("ScanBoardingPass", "Ler cartão de embarque", "Scan Boarding Pass");
        Add("OpenWaterways", "Abrir as comportas", "Open Waterways");
        Add("ReplaceWaterJug", "Trocar o galão", "Replace Water Jug");
        Add("RepairDrill", "Consertar a broca", "Repair Drill");
        Add("AlignTelescope", "Alinhar o telescópio", "Align Telescope");
        Add("RecordTemperature", "Anotar a temperatura", "Record Temperature");
        Add("RebootWifi", "Reiniciar o wifi", "Reboot Wifi");

        // Tasks introduced with The Airship.
        Add("PolishRuby", "Polir rubi", "Polish Ruby");
        Add("ResetBreakers", "Ligar os disjuntores", "Reset Breakers");
        Add("Decontaminate", "Desinfetar", "Decontaminate");
        Add("MakeBurger", "Fazer hambúrguer", "Make Burger");
        Add("UnlockSafe", "Abrir cofre", "Unlock Safe");
        Add("SortRecords", "Arrumar registros", "Sort Records");
        Add("PutAwayPistols", "Guardar pistolas", "Put Away Pistols");
        Add("FixShower", "Arrumar ducha", "Fix Shower");
        Add("CleanToilet", "Limpar banheiro", "Clean Toilet");
        Add("DressMannequin", "Vestir manequim", "Dress Mannequin");
        Add("PickUpTowels", "Recolher toalhas", "Pick Up Towels");
        Add("RewindTapes", "Rebobinar fitas", "Rewind Tapes");
        Add("StartFans", "Ligar ventilador", "Start Fans");
        Add("DevelopPhotos", "Revelar fotos", "Develop Photos");
        Add("GetBiggolSword", "Pegar espada Biggol", "Get Biggol Sword");
        Add("PutAwayRifles", "Guardar rifles", "Put Away Rifles");
        Add("StopCharles", "Desviar da rota de colisão", "Avert Crash Course");
        Add("VentCleaning", "Limpar o duto", "Clean Vent", "CleanVent");

        // Tasks and stage/display aliases introduced with The Fungle.
        Add("None", "Nenhuma", "None");
        Add("BuildSandcastle", "Fazer um castelo de areia", "Build Sandcastle");
        Add("CatchFish", "Pescar peixe", "Catch Fish");
        Add("CookFish", "Cozinhar peixe", "Cook Fish");
        Add("CollectShells", "Coletar conchas", "Collect Shells");
        Add("LiftWeights", "Levantar peso", "Lift Weights");
        Add("RoastMarshmallow", "Assar marshmallows", "Roast Marshmallow");
        Add("TestFrisbee", "Jogar frisbee", "Throw Frisbee", "ThrowFrisbee");
        Add("CollectSamples", "Coletar amostras", "Collect Samples");
        Add("CollectVegetables", "Coletar legumes", "Collect Vegetables");
        Add("PrepVegetables", "Preparar legumes", "Prep Vegetables");
        Add("HoistSupplies", "Içar suprimentos", "Hoist Supplies");
        Add("MineOres", "Extrair minérios", "Mine Ores");
        Add("PolishGem", "Polir joia", "Polish Gem");
        Add("ReplaceParts", "Substituir peças", "Replace Parts");
        Add("HelpCritter", "Ajudar animal", "Help Critter");
        Add("CrankGenerator", "Acionar gerador", "Crank Generator");
        Add("FixAntenna", "Consertar antena", "Fix Antenna");
        Add("TuneRadio", "Encontrar sinal", "Find Signal", "FindSignal");
        Add("MushroomMixupSabotage", "Confusão de cogumelos", "Mushroom Mixup");
        Add("ExtractFuel", "Extrair combustível", "Extract Fuel");
        Add("MonitorMushroom", "Monitorar cogumelo", "Monitor Mushroom");
        Add("PlayVideogame", "Jogar videogame", "Play Video Game");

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
