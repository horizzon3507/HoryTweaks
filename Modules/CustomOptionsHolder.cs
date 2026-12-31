using UnityEngine;
using static TaskTypes;

// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionHolder.cs
namespace HoryTweaks
{
    public static class Options
    {
        static Options() { } // Initialize translated labels only after Translator.Init.

        public static readonly string[] gameModes =
        {
            "Standard", "Shift And Seek", "Speedrun", "Poof And Seek"
        };

        public static readonly string[] accessLevels = Translator.Choices("everyone", "vipAndAbove", "moderatorAndAbove", "admin", "onlyYou");
        public static readonly string[] afkPenalties = Translator.Choices("kick", "ban", "notifyMe");
        public static readonly string[] cheatingPenalties = Translator.Choices("ban", "kick", "notifyMe");

        private sealed class Section(TabGroup tab, Color heading)
        {
            internal OptionItem Heading(int id, string key) =>
                new TextOptionItem(id, key, tab).SetColor(heading);

            internal OptionItem Toggle(int id, string key, bool initial = false, OptionItem parent = null) =>
                new BooleanOptionItem(id, key, initial, tab, false).SetParent(parent);

            internal OptionItem Choice(int id, string key, string[] choices, int initial, OptionItem parent = null) =>
                new StringOptionItem(id, key, initial, tab, false, choices).SetParent(parent);

            internal OptionItem Number(int id, string key, IntegerValueRule range, int initial,
                OptionFormat format = OptionFormat.None, OptionItem parent = null) =>
                new IntegerOptionItem(id, key, initial, tab, false, range)
                    .SetValueFormat(format).SetParent(parent);

            internal OptionItem Duration(int id, string key, FloatValueRule range, float initial, OptionItem parent) =>
                new FloatOptionItem(id, key, initial, tab, false, range)
                    .SetValueFormat(OptionFormat.Seconds).SetParent(parent);
        }

        private static readonly Section Moderation = new(TabGroup.ModerationSettings, Color.red);
        private static readonly Section General = new(TabGroup.SystemSettings, Color.yellow);
        private static readonly Section Gameplay = new(TabGroup.ModSettings, Color.blue);
        private static readonly Section Modes = new(TabGroup.GamemodeSettings, Color.green);
        private static readonly Color Subgroup = new Color32(255, 153, 153, 255);

        //System
        private static readonly OptionItem Preset = new PresetOptionItem(0, TabGroup.SystemSettings).SetColor(Color.yellow).SetHeader(true);
        public static readonly OptionItem Gamemode = General.Choice(1, "gamemode", gameModes, 0).SetColor(Color.yellow).SetHeader(true);

        public static readonly OptionItem TabGroupLevelKick = Moderation.Heading(60048, "tabGroupLevelKick");
        public static readonly OptionItem EnableKickLowLevelPlayer = Moderation.Toggle(60049, "enableKickLowLevelPlayer");
        public static readonly OptionItem KickLowLevelPlayer = Moderation.Number(60050, "kickLowLevelPlayer", new(0, 100, 1), 0, OptionFormat.Level, parent: EnableKickLowLevelPlayer);
        public static readonly OptionItem TempBanLowLevelPlayer = Moderation.Toggle(60051, "tempBanLowLevelPlayer", parent: EnableKickLowLevelPlayer);
        public static readonly OptionItem DontKickLevelOnes = Moderation.Toggle(60052, "dontKickLevelOnes", parent: EnableKickLowLevelPlayer);
        public static readonly OptionItem EnableKickHighLevelPlayer = Moderation.Toggle(60053, "enableKickHighLevelPlayer");
        public static readonly OptionItem KickHighLevelPlayer = Moderation.Number(60054, "kickHighLevelPlayer", new(100, 5000, 50), 1000, OptionFormat.Level, parent: EnableKickHighLevelPlayer);
        public static readonly OptionItem TempBanHighLevelPlayer = Moderation.Toggle(60055, "tempBanLowLevelPlayer", parent: EnableKickHighLevelPlayer);

        public static readonly OptionItem TabGroupKickInvalidFriendCodes = Moderation.Heading(60079, "tabGroupKickInvalidFriendCodes");
        public static readonly OptionItem KickInvalidFriendCodes = Moderation.Toggle(60080, "kickInvalidFriendCodes", true);
        public static readonly OptionItem TempBanInvalidFriendCodes = Moderation.Toggle(60081, "tempBanInvalidFriendCodes", parent: KickInvalidFriendCodes);

        public static readonly OptionItem TabGroupDeniedWords = Moderation.Heading(60082, "tabGroupDeniedWords");
        public static readonly OptionItem EnableDeniedWords = Moderation.Toggle(60083, "enableDeniedWords");
        public static readonly OptionItem DeniedWordsAsBan = Moderation.Toggle(60084, "autoKickStartAsBan", parent: EnableDeniedWords);
        public static readonly OptionItem DeniedWordsToKick = Moderation.Number(60085, "deniedWordsToKick", new(1, 5, 1), 1, OptionFormat.Level, parent: EnableDeniedWords);
        public static readonly OptionItem DeniedWordsStrength = Moderation.Toggle(60086, "autoKickStartStrength", parent: EnableDeniedWords);

        public static readonly OptionItem TabGroupAutoKickStart = Moderation.Heading(600122, "tabGroupAutoKickStart");
        public static readonly OptionItem AutoKickStart = Moderation.Toggle(60123, "autoKickStart");
        public static readonly OptionItem AutoKickStartAsBan = Moderation.Toggle(60124, "autoKickStartAsBan", parent: AutoKickStart);
        public static readonly OptionItem AutoKickStartTimes = Moderation.Number(60125, "autoKickStartTimes", new(1, 10, 1), 1, OptionFormat.Times, parent: AutoKickStart);
        public static readonly OptionItem AutoKickStartStrength = Moderation.Toggle(60126, "autoKickStartStrength", parent: AutoKickStart);

        public static readonly OptionItem TabGroupAccess = Moderation.Heading(60127, "tabGroupAccess");
        public static readonly OptionItem SlashColorCmd = Moderation.Choice(60128, "slashColorCmd", accessLevels, 1);
        public static readonly OptionItem SlashNameCmd = Moderation.Choice(60136, "slashNameCmd", accessLevels, 4);
        public static readonly OptionItem SlashRolesAndGamemodeCmd = Moderation.Choice(60129, "slashRolesAndGamemodeCmd", accessLevels, 1);
        public static readonly OptionItem SlashLastGameCmd = Moderation.Choice(60130, "slashLastGameCmd", accessLevels, 1);
        public static readonly OptionItem SlashMapAndSeekerCmd = Moderation.Choice(60131, "slashMapAndSeekerCmd", accessLevels, 1);
        public static readonly OptionItem SlashKickCmd = Moderation.Choice(60132, "slashKickCmd", accessLevels, 2);
        public static readonly OptionItem SlashBanCmd = Moderation.Choice(60133, "slashBanCmd", accessLevels, 2);
        public static readonly OptionItem SlashEndMeetingCmd = Moderation.Choice(60134, "slashEndMeetingCmd", accessLevels, 3);
        public static readonly OptionItem SlashStartAndEndGameCmd = Moderation.Choice(60135, "slashStartAndEndGameCmd", accessLevels, 3);

        public static readonly OptionItem TabGroupAutomation = General.Heading(60149, "tabGroupAutomation");
        public static readonly OptionItem AutoSendGameInfo = General.Toggle(60150, "autoSendGameInfo", true);
        public static readonly OptionItem AutoRejoinLobby = General.Toggle(60151, "autoRejoinLobby");
        public static readonly OptionItem EnableJoinMessages = General.Toggle(60152, "enableJoinMessages", true);
        public static readonly OptionItem MessagePerPlayerNum = General.Number(60153, "messagePerPlayerNum", new(1, 15, 1), 5, parent: EnableJoinMessages);
        public static readonly OptionItem AutomaticMapPoll = General.Toggle(60154, "automaticMapPoll");
        public static readonly OptionItem TimeBeforeMapPoll = General.Number(60155, "timeBeforeMapPoll", new(10, 300, 5), 10, OptionFormat.Seconds, parent: AutomaticMapPoll);
        public static readonly OptionItem AutomaticModePoll = General.Toggle(60156, "automaticModePoll");
        public static readonly OptionItem TimeBeforeModePoll = General.Number(60157, "timeBeforeMapPoll", new(10, 300, 5), 20, OptionFormat.Seconds, parent: AutomaticModePoll);

        public static readonly OptionItem TabGroupAutostart = General.Heading(64425, "tabGroupAutostart");
        public static readonly OptionItem AutoStartTimer = General.Number(64426, "autoStartTimer", new(2, 5, 1), 5, OptionFormat.Seconds);
        public static readonly OptionItem WaitAutoStart = General.Number(64427, "waitAutoStart", new(10, 600, 10), 300, OptionFormat.Seconds);
        public static readonly OptionItem PlayerAutoStart = General.Number(64428, "playerAutoStart", new(1, 15, 1), 1);
        public static readonly OptionItem Rehost = General.Toggle(64429, "rehost");
        public static readonly OptionItem Public = General.Toggle(64430, "public", parent: Rehost);

        public static readonly OptionItem TabGroupAfk = General.Heading(60370, "tabGroupAfk");
        public static readonly OptionItem EnableAfkDetection = General.Toggle(60371, "enableAfkDetection");
        public static readonly OptionItem AfkTimer = General.Number(60372, "afkTimer", new(15, 120, 5), 30, OptionFormat.Seconds, parent: EnableAfkDetection);
        public static readonly OptionItem AfkPenalty = General.Choice(60373, "afkPenalty", afkPenalties, 0, parent: EnableAfkDetection);
        public static readonly OptionItem OnlyDetectSpawn = General.Toggle(60374, "onlyDetectSpawn", true, parent: EnableAfkDetection);

        public static readonly OptionItem TabGroupMisc = General.Heading(60378, "tabGroupMisc");
        public static readonly OptionItem MapVoteDuration = General.Number(60379, "mapVoteDuration", new(5, 60, 5), 20, OptionFormat.Seconds);
        public static readonly OptionItem CustomizeMapVote = General.Toggle(60380, "customizeMapVote");
        public static readonly OptionItem IncludeSkeld = General.Toggle(60381, "includeSkeld", true, parent: CustomizeMapVote);
        public static readonly OptionItem IncludeMira = General.Toggle(60382, "includeMira", true, parent: CustomizeMapVote);
        public static readonly OptionItem IncludePolus = General.Toggle(60383, "includePolus", true, parent: CustomizeMapVote);
        public static readonly OptionItem IncludeAirship = General.Toggle(60384, "includeAirship", true, parent: CustomizeMapVote);
        public static readonly OptionItem IncludeFungle = General.Toggle(60385, "includeFungle", true, parent: CustomizeMapVote);
        public static readonly OptionItem IncludeDleks = General.Toggle(60386, "includeDleks", true, parent: CustomizeMapVote);
        public static readonly OptionItem ModeVoteDuration = General.Number(60389, "modeVoteDuration", new(5, 60, 5), 20, OptionFormat.Seconds);
        public static readonly OptionItem CustomizeModeVote = General.Toggle(60390, "customizeModeVote");
        public static readonly OptionItem IncludeStandard = General.Toggle(60391, "includeStandard", true, parent: CustomizeModeVote);
        public static readonly OptionItem IncludeNoKillCooldown = General.Toggle(60392, "includeNoKillCooldown", true, parent: CustomizeModeVote);
        public static readonly OptionItem IncludeShiftAndSeek = General.Toggle(60393, "includeShiftAndSeek", true, parent: CustomizeModeVote);
        public static readonly OptionItem IncludePoofAndSeek = General.Toggle(60394, "includePoofAndSeek", true, parent: CustomizeModeVote);
        public static readonly OptionItem IncludeSpeedrun = General.Toggle(60395, "includeSpeedrun", true, parent: CustomizeModeVote);
        public static readonly OptionItem StartCountdown = General.Number(60396, "startCountdown", new(2, 5, 1), 5, OptionFormat.Seconds).SetColor(Color.red);
        public static readonly OptionItem AllowFortegreen = General.Toggle(60397, "allowFortegreen").SetColor(Color.red);
        public static readonly OptionItem NoGameEnd = General.Toggle(60398, "noGameEnd").SetColor(Color.red);

        public static readonly OptionItem TabGroupAnticheat = General.Heading(60400, "tabGroupAnticheat");
        public static readonly OptionItem HackingPunishment = General.Choice(60401, "hackingPunishment", cheatingPenalties, 0).SetColor(Color.red);
        public static readonly OptionItem DetectBadRPC = General.Toggle(60402, "detectBadRPC", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadSabotage = General.Toggle(60403, "detectBadSabotage", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadVent = General.Toggle(60404, "detectBadVent", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadTask = General.Toggle(60405, "detectBadTask", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadKill = General.Toggle(60406, "detectBadKill", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadAnimation = General.Toggle(60407, "detectBadAnimation", true).SetColor(Color.red);
        public static readonly OptionItem DetectBadMeeting = General.Toggle(60408, "detectBadMeeting", true).SetColor(Color.red);
        public static readonly OptionItem ReviewRoleClaims = General.Toggle(60409, "reviewRoleClaims", true).SetColor(Color.red);

        // Gamemode Settings

        public static readonly OptionItem TabGroupHNS = Modes.Heading(70000, "tabGroupHNS");
        public static readonly OptionItem NumSeekers = Modes.Number(70001, "numSeekers", new(1, 15, 1), 1, OptionFormat.Level);

        public static readonly OptionItem TabGroupNoKcd = Modes.Heading(70010, "tabGroupNoKcd");
        public static readonly OptionItem DisablePeacePeriod = Modes.Toggle(70011, "disablePeacePeriod");

        public static readonly OptionItem TabGroupSNS = Modes.Heading(70050, "tabGroupSNS");
        public static readonly OptionItem SNSChatInGame = Modes.Toggle(70051, "snsChatInGame");
        public static readonly OptionItem SNSChatInGameExtend = Modes.Toggle(70052, "snsChatInGameExtend", true, parent: SNSChatInGame);
        public static readonly OptionItem SNSChatInGameExtend2 = Modes.Toggle(70053, "snsChatInGameExtendTwo", true, parent: SNSChatInGame);
        public static readonly OptionItem SNSChatInGameFast = Modes.Toggle(70054, "snsChatInGameFast", parent: SNSChatInGame);
        public static readonly OptionItem CrewAutoWinsGameAfter = Modes.Number(70056, "crewAutoWinsGameAfter", new(60, 600, 10), 300, OptionFormat.Seconds);
        private static readonly Dictionary<SystemTypes, OptionItem> ShiftSabotages = RegisterSabotages(1, 70057, "sns");
        public static readonly OptionItem SNSImpostorsCanVent = Modes.Toggle(70065, "snsImpostorCanVent", true);
        public static readonly OptionItem SNSSuicideMode = Modes.Toggle(70066, "snsSuicideMode");

        public static readonly OptionItem TabGroupSpeedrun = Modes.Heading(70076, "tabGroupSpeedrun");
        public static readonly OptionItem GameAutoEndsAfter = Modes.Number(70077, "gameAutoEndsAfter", new(0, 600, 10), 300, OptionFormat.Seconds);
        public static readonly OptionItem EngineerMode = Modes.Toggle(70078, "engineerMode");

        public static readonly OptionItem TabGroupPNS = Modes.Heading(70100, "tabGroupPNS");
        public static readonly OptionItem PNSChatInGame = Modes.Toggle(70101, "snsChatInGame");
        public static readonly OptionItem PNSChatInGameExtend = Modes.Toggle(70102, "snsChatInGameExtend", parent: PNSChatInGame);
        public static readonly OptionItem PNSChatInGameFast = Modes.Toggle(70103, "snsChatInGameFast", parent: PNSChatInGame);
        public static readonly OptionItem BadMoveTimeToSuicide = Modes.Number(70104, "badMoveTimeToSuicide", new(1, 30, 1), 3, OptionFormat.Seconds);
        public static readonly OptionItem PNSCrewAutoWinsGameAfter = Modes.Number(70105, "crewAutoWinsGameAfter", new(60, 600, 10), 300, OptionFormat.Seconds);
        private static readonly Dictionary<SystemTypes, OptionItem> PoofSabotages = RegisterSabotages(3, 70106, "pns");
        public static readonly OptionItem PNSImpostorsCanVent = Modes.Toggle(70114, "snsImpostorCanVent", true);

        // Gameplay Settings

        public static readonly OptionItem TabGroupSabotages = Gameplay.Heading(60450, "tabGroupSabotages");
        public static readonly OptionItem DeadImpostorsCanSabotage = Gameplay.Toggle(60455, "deadImpostorsCanSabotage", true).SetColor(Color.red);
        private static readonly Dictionary<SystemTypes, OptionItem> StandardSabotages = RegisterSabotages(0, 60456, "");

        public static readonly OptionItem TabGroupCustomizeSabotages = Gameplay.Heading(60500, "tabGroupCustomizeSabotages");
        public static readonly OptionItem CustomizeSabotages = Gameplay.Toggle(60501, "customizeSabotages");
        public static readonly OptionItem SabotageCooldown = Gameplay.Number(60502, "sabotageCooldown", new(5, 60, 5), 30, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem SkeldReactorDuration = Gameplay.Number(60503, "skeldReactorDuration", new(15, 60, 5), 30, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem SkeldO2Duration = Gameplay.Number(60504, "skeldO2Duration", new(15, 60, 5), 30, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem MiraReactorDuration = Gameplay.Number(60505, "miraReactorDuration", new(15, 90, 5), 45, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem MiraO2Duration = Gameplay.Number(60506, "miraO2Duration", new(15, 90, 5), 45, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem PolusReactorDuration = Gameplay.Number(60507, "polusReactorDuration", new(20, 90, 5), 60, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem AirshipReactorDuration = Gameplay.Number(60508, "airshipReactorDuration", new(30, 90, 5), 90, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem FungleReactorDuration = Gameplay.Number(60509, "fungleReactorDuration", new(15, 90, 5), 60, OptionFormat.Seconds, parent: CustomizeSabotages);
        public static readonly OptionItem FungleMushroomMixupDuration = Gameplay.Number(60510, "fungleMushroomMixupDuration", new(5, 30, 5), 10, OptionFormat.Seconds, parent: CustomizeSabotages);

        public static readonly OptionItem TabGroupGameplayGeneral = Gameplay.Heading(60564, "tabGroupGameplayGeneral");
        public static readonly OptionItem ShieldFirstDeath = Gameplay.Toggle(60565, "shieldFirstDeath");
        public static readonly OptionItem ShieldFirstDeathDuration = Gameplay.Number(60566, "shieldFirstDeathDuration", new(10, 120, 5), 30, OptionFormat.Seconds, parent: ShieldFirstDeath);
        public static readonly OptionItem DisableAnnoyingMeetingCalls = Gameplay.Toggle(60567, "disableAnnoyingMeetingCalls");

        public static readonly OptionItem TabGroupGameplayMapModifications = Gameplay.Heading(60549, "tabGroupGameplayMapModifications");
        public static readonly OptionItem ChangeDecontaminationTime = Gameplay.Toggle(60550, "changeDecontaminationTime");
        public static readonly OptionItem DecontaminationTimeOnMiraHQ = Gameplay.Duration(60551, "decontaminationTimeOnMiraHQ", new(0.5f, 10f, 0.25f), 3f, parent: ChangeDecontaminationTime);
        public static readonly OptionItem DecontaminationDoorOpenTimeOnMiraHQ = Gameplay.Duration(60552, "decontaminationDoorOpenTimeOnMiraHQ", new(0.5f, 10f, 0.25f), 3f, parent: ChangeDecontaminationTime);
        public static readonly OptionItem DecontaminationTimeOnPolus = Gameplay.Duration(60553, "decontaminationTimeOnPolus", new(0.5f, 10f, 0.25f), 3f, parent: ChangeDecontaminationTime);
        public static readonly OptionItem DecontaminationDoorOpenTimeOnPolus = Gameplay.Duration(60554, "decontaminationDoorOpenTimeOnPolus", new(0.5f, 10f, 0.25f), 3f, parent: ChangeDecontaminationTime);
        public static readonly OptionItem DisableSporeTrigger = Gameplay.Toggle(60558, "disableSporeTrigger");
        public static readonly OptionItem DisableDevices = Gameplay.Toggle(22900, "disableDevices");
        private static readonly OptionItem DisableSkeldDevices = Gameplay.Toggle(22905, "disableSkeldDevices", parent: DisableDevices).SetColor(Subgroup);
        public static readonly OptionItem DisableSkeldAdmin = Gameplay.Toggle(22906, "disableSkeldAdmin", parent: DisableSkeldDevices);
        public static readonly OptionItem DisableSkeldCamera = Gameplay.Toggle(22907, "disableSkeldCamera", parent: DisableSkeldDevices);
        private static readonly OptionItem DisableMiraHQDevices = Gameplay.Toggle(22908, "disableMiraHQDevices", parent: DisableDevices).SetColor(Subgroup);
        public static readonly OptionItem DisableMiraHQAdmin = Gameplay.Toggle(22909, "disableMiraHQAdmin", parent: DisableMiraHQDevices);
        public static readonly OptionItem DisableMiraHQDoorLog = Gameplay.Toggle(22910, "disableMiraHQDoorLog", parent: DisableMiraHQDevices);
        private static readonly OptionItem DisablePolusDevices = Gameplay.Toggle(22911, "disablePolusDevices", parent: DisableDevices).SetColor(Subgroup);
        public static readonly OptionItem DisablePolusAdmin = Gameplay.Toggle(22912, "disablePolusAdmin", parent: DisablePolusDevices);
        public static readonly OptionItem DisablePolusCamera = Gameplay.Toggle(22913, "disablePolusCamera", parent: DisablePolusDevices);
        public static readonly OptionItem DisablePolusVital = Gameplay.Toggle(22914, "disablePolusVital", parent: DisablePolusDevices);
        private static readonly OptionItem DisableAirshipDevices = Gameplay.Toggle(22915, "disableAirshipDevices", parent: DisableDevices).SetColor(Subgroup);
        public static readonly OptionItem DisableAirshipCockpitAdmin = Gameplay.Toggle(22916, "disableAirshipCockpitAdmin", parent: DisableAirshipDevices);
        public static readonly OptionItem DisableAirshipRecordsAdmin = Gameplay.Toggle(22917, "disableAirshipRecordsAdmin", parent: DisableAirshipDevices);
        public static readonly OptionItem DisableAirshipCamera = Gameplay.Toggle(22918, "disableAirshipCamera", parent: DisableAirshipDevices);
        public static readonly OptionItem DisableAirshipVital = Gameplay.Toggle(22919, "disableAirshipVital", parent: DisableAirshipDevices);
        private static readonly OptionItem DisableFungleDevices = Gameplay.Toggle(22925, "disableFungleDevices", parent: DisableDevices).SetColor(Subgroup);
        public static readonly OptionItem DisableFungleVital = Gameplay.Toggle(22927, "disableFungleVital", parent: DisableFungleDevices);

        public static readonly OptionItem TabGroupTasks = Gameplay.Heading(22995, "tabGroupTasks");
        public static readonly OptionItem TaskPercentNeededToWin = Gameplay.Number(22996, "taskPercentNeededToWin", new(30, 100, 5), 100, OptionFormat.Percent);
        public static readonly OptionItem AllPlayersSameTasks = Gameplay.Toggle(22998, "allPlayersSameTasks");
        public static readonly OptionItem OverrideTaskSettings = Gameplay.Toggle(22999, "overrideTaskSettings");

        internal static readonly Dictionary<int, Dictionary<SystemTypes, OptionItem>> Sabotages = new()
        {
            [1] = ShiftSabotages, [3] = PoofSabotages, [0] = StandardSabotages
        };
        internal static readonly Dictionary<TaskTypes, OptionItem> TaskFilters = new();
        public static bool IsLoaded { get; private set; }

        public static void Load()
        {
            if (IsLoaded) return;
            RegisterTaskFilters();
            IsLoaded = true;
        }

        private static Dictionary<SystemTypes, OptionItem> RegisterSabotages(int mode, int firstId, string prefix)
        {
            bool disabled = mode != 0;
            var section = disabled ? Modes : Gameplay;
            string Key(string suffix) => disabled ? prefix + "Disable" + suffix : "disable" + suffix;
            OptionItem Toggle(int offset, string key) =>
                section.Toggle(firstId + offset, key, disabled);

            var group = Toggle(0, Key("Sabotage")).SetColor(Color.red);
            var rules = new Dictionary<SystemTypes, OptionItem>();
            void Add(int offset, SystemTypes type, string suffix)
            {
                string key = (disabled ? "snsDisable" : "disable") + suffix;
                rules.Add(type, Toggle(offset, key).SetParent(group).SetColor(Subgroup));
            }

            Add(1, SystemTypes.Reactor, "Reactor");
            rules.Add(SystemTypes.Laboratory, rules[SystemTypes.Reactor]);
            Add(2, SystemTypes.LifeSupp, "Oxygen");
            Add(3, SystemTypes.Electrical, "Lights");
            Add(4, SystemTypes.Comms, "Comms");
            Add(5, SystemTypes.HeliSabotage, "Heli");
            Add(6, SystemTypes.MushroomMixupSabotage, "MushroomMixup");
            rules.Add(SystemTypes.Doors, Toggle(7, Key("CloseDoor")).SetColor(Color.red));
            return rules;
        }

        private static void RegisterTaskFilters()
        {
            // Preserve registration order for network sync and explicit IDs for saved presets.
            static void Group(int id, string key, params (int Id, TaskTypes Type)[] tasks)
            {
                var group = Gameplay.Toggle(id, key, parent: OverrideTaskSettings)
                    .SetColor(new Color32(173, 216, 230, byte.MaxValue));
                foreach (var (taskId, type) in tasks)
                {
                    string label = type switch
                    {
                        FixWeatherNode => "disableActivateWeatherNodes",
                        ResetBreakers => "disableResetBreaker",
                        PlayVideogame => "disablePlayVideoGame",
                        TestFrisbee => "disableThrowFisbee",
                        TuneRadio => "disableFindSignal",
                        VentCleaning => "disableCleanVent",
                        MonitorOxygen => "disableMonitorTree",
                        _ => "disable" + type
                    };
                    TaskFilters.Add(type, Gameplay.Toggle(taskId, label, parent: group));
                }
            }

            Group(23000, "disableMiraTasks",
                (23001, BuyBeverage), (23002, MeasureWeather), (23003, ProcessData), (23004, RunDiagnostics),
                (23005, SortSamples));
            Group(23100, "disablePolusTasks",
                (23101, FixWeatherNode), (23102, AlignTelescope), (23103, FillCanisters), (23104, InsertKeys),
                (23105, OpenWaterways), (23106, RebootWifi), (23107, RepairDrill), (23108, ScanBoardingPass));
            Group(23200, "disableAirshipTasks",
                (23201, CleanToilet), (23202, Decontaminate), (23203, DevelopPhotos), (23204, DressMannequin),
                (23205, FixShower), (23206, MakeBurger), (23207, PickUpTowels), (23208, PolishRuby),
                (23209, PutAwayPistols), (23210, PutAwayRifles), (23211, RewindTapes), (23212, ResetBreakers),
                (23213, SortRecords), (23214, StartFans), (23215, UnlockSafe));
            Group(23300, "disableFungleTasks",
                (23301, BuildSandcastle), (23302, CatchFish), (23303, CollectSamples), (23304, CollectShells),
                (23305, CollectVegetables), (23306, CrankGenerator), (23307, ExtractFuel), (23308, FixAntenna),
                (23309, HelpCritter), (23310, HoistSupplies), (23311, LiftWeights), (23312, MineOres),
                (23313, PlayVideogame), (23314, PolishGem), (23315, ReplaceParts), (23316, RoastMarshmallow),
                (23317, TestFrisbee), (23318, TuneRadio));
            Group(23400, "disableMiscCommonTasks",
                (23401, EnterIdCode), (23402, FixWiring), (23403, SwipeCard));
            Group(23500, "disableMiscShortTasks",
                (23501, AssembleArtifact), (23502, ChartCourse), (23503, CleanO2Filter), (23504, VentCleaning),
                (23506, MonitorMushroom), (23507, MonitorOxygen), (23508, PrimeShields), (23509, RecordTemperature),
                (23510, StabilizeSteering), (23511, StoreArtifacts), (23512, UnlockManifolds));
            Group(23600, "disableMiscLongTasks",
                (23601, AlignEngineOutput), (23602, ClearAsteroids), (23603, EmptyChute), (23604, InspectSample),
                (23605, ReplaceWaterJug), (23606, StartReactor), (23607, WaterPlants));
            Group(23700, "disableMiscMixedTasks",
                (23701, CalibrateDistributor), (23702, DivertPower), (23703, EmptyGarbage), (23704, FuelEngines),
                (23705, SubmitScan), (23706, UploadData));
        }
    }
}
