using BepInEx.Configuration;
using HoryTweaks;
using System.Runtime.CompilerServices;

if (args.Contains("--benchmark-history")) HistoryBenchmark.Run();
int checks = 0;
void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string expression = "")
{
    if (!pass) throw new Exception(expression);
    checks++;
}
{
    var target = GameData.Instance.Player;
    var meeting = new MeetingHud();
    MeetingVotes.Complete(meeting, true);
    Check(meeting.Sent.Length == 2 && meeting.Exiled == null && !meeting.Tie);
    Check(meeting.Sent[1].VoterId == 1 && meeting.Sent[1].VotedForId == 0);
    meeting.Totals[0] = 1;
    MeetingVotes.Complete(meeting, true);
    Check(meeting.Exiled == null);
    foreach (var state in Enum.GetValues<MeetingHud.MeetingStates>())
    {
        meeting.CurrentState = state;
        Check(MeetingVotes.Open(meeting) == (state is MeetingHud.MeetingStates.Discussion or
            MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted));
    }
    void Finish(bool count = true)
    {
        meeting.CurrentState = MeetingHud.MeetingStates.Voted;
        MeetingVotes.Complete(meeting, count);
    }
    Finish();
    Check(meeting.Exiled == target);
    Finish(false);
    Check(meeting.Sent.Length == 0 && meeting.Exiled == null);
    target.IsDead = true;
    Finish();
    Check(meeting.Exiled == null);
    target.IsDead = false;
    target.Disconnected = true;
    Finish();
    Check(meeting.Exiled == null);
    target.Disconnected = false;
    meeting.Totals[253] = 1;
    Finish();
    Check(meeting.Tie && meeting.Exiled == null);
    meeting.Totals[253] = 2;
    Finish();
    Check(!meeting.Tie && meeting.Exiled == null);
    meeting.playerStates[0] = null;
    Finish();
    Check(meeting.CurrentState == MeetingHud.MeetingStates.Voted);
}
AnticheatTests.Run(Check);
ExportTests.Run(Check);
Check(MenuTint.Light(0, 0, 0) == 0 && MenuTint.Light(255, 255, 255) >= 254);
Check(MenuTint.Shade(0, 200, 20, 20) == (0, 0, 0) && MenuTint.Shade(255, 200, 20, 20) == (255, 255, 255));
var mid = MenuTint.Shade(128, 200, 20, 20);
Check(Math.Abs(mid.R - 200) <= 1 && Math.Abs(mid.G - 21) <= 1 && mid.B == mid.G);
Check(IntroCooldown.Instant(false) == new IntroCooldown(5, 13) && IntroCooldown.Instant(true).Initial > 0);
Check(EvilSelection.TasksPerKind * 3 <= byte.MaxValue && !EvilSelection.Any);
EvilSelection.Paint = 18;
Check(EvilSelection.Any);
EvilSelection.Vent = EvilSelection.LightningKill = EvilSelection.HundredTasks = true;
EvilSelection.Clear();
Check(!EvilSelection.Any && EvilSelection.Paint == null);
EvilSelection.Class = 18;
Check(EvilSelection.Any);
EvilSelection.Class = null;
EvilSelection.Kill = KillKind.Cleaner;
Check(EvilSelection.Any);
EvilSelection.Clear();
EvilSelection.FakeVisual = true;
Check(EvilSelection.Any);
EvilSelection.Clear();
Check(!EvilSelection.Any && EvilSelection.Kill == KillKind.Off && !EvilSelection.FakeVisual);
{
    // Impostor roles are 1, 5 and 18, as in the game.
    static bool Impostor(ushort role) => role is 1 or 5 or 18;
    ushort[] Give(ushort[] drawn, int seat, ushort wanted)
    {
        RoleTrade.Give(drawn, seat, wanted, Impostor, new Random(1));
        return drawn;
    }
    Check(Give([2, 0, 1], 0, 2).SequenceEqual<ushort>([2, 0, 1]));
    Check(Give([0, 2, 1], 0, 2).SequenceEqual<ushort>([2, 0, 1]));
    Check(Give([0, 1, 0], 0, 18).SequenceEqual<ushort>([18, 0, 0]));
    Check(Give([5, 0, 1], 0, 3).SequenceEqual<ushort>([3, 5, 1]));
    Check(Give([1, 0, 0], 0, 18).SequenceEqual<ushort>([18, 0, 0]));
    Check(Give([0, 0, 0], 0, 2).SequenceEqual<ushort>([2, 0, 0]));
    Check(Give([0, 0], 0, 1).SequenceEqual<ushort>([1, 0]));
    for (int seed = 0; seed < 100; seed++)
    {
        ushort[] roles = [0, 1, 0, 5, 0, 0];
        RoleTrade.Give(roles, 0, 18, Impostor, new Random(seed));
        Check(roles[0] == 18 && roles.Count(Impostor) == 2);
    }
}
var lobbyMode = new LobbyMode();
Check(lobbyMode.Cooldown(1, null, 27.5f) == 2.5f);
var shiftRates = lobbyMode.Rates(1, (1, 50), (2, 70), (1, 20));
Check(shiftRates == ((3, 100), (0, 0), (0, 0)));
Check(lobbyMode.Cooldown(3, null, 2.5f) == 1f);
var phantomRates = lobbyMode.Rates(3, shiftRates.Shift, shiftRates.Phantom, shiftRates.Viper);
Check(phantomRates == ((0, 0), (3, 100), (0, 0)));
Check(lobbyMode.Cooldown(0, true, 1f) == 0.001f);
Check(lobbyMode.Rates(0, phantomRates.Shift, phantomRates.Phantom, (2, 30)) == ((1, 50), (2, 70), (2, 30)));
Check(lobbyMode.Cooldown(0, null, 0.001f) == 0.001f && lobbyMode.Active);
Check(lobbyMode.Cooldown(0, false, 0.001f) == 27.5f && !lobbyMode.Active);
Check(lobbyMode.Cooldown(0, true, 30f) == 0.001f);
Check(lobbyMode.Cooldown(0, null, 15f) == 15f && !lobbyMode.Active);
Check(lobbyMode.Cooldown(1, null, 15f) == 2.5f);
Check(lobbyMode.Cooldown(1, null, 17f) == 2.5f);
Check(lobbyMode.Cooldown(2, false, 2.5f) == 17f);
{
    int queries = 0;
    InnerNet.Platforms? Query(InnerNet.Platforms? platform) { queries++; return platform; }
    for (int tick = 0; tick < 300; tick++)
        for (int id = 0; id < 15; id++)
            LobbyLabel.Resolve<InnerNet.Platforms?>(id, InnerNet.Platforms.Steam, Query);
    Check(queries == 15);
    LobbyLabel.Forget(2);
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(2, null, Query) == null);
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(2, InnerNet.Platforms.Unknown, Query) == InnerNet.Platforms.Unknown);
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(2, InnerNet.Platforms.Android, Query) == InnerNet.Platforms.Android);
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(2, null, Query) == InnerNet.Platforms.Android && queries == 18);
    LobbyLabel.Clear();
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(2, null, Query) == null);
    LobbyLabel.Resolve<InnerNet.Platforms?>(-1, InnerNet.Platforms.Steam, Query);
    Check(LobbyLabel.Resolve<InnerNet.Platforms?>(-1, null, Query) == null);
}
var lobbyName = new LobbyLabel("A", 1, 2, InnerNet.Platforms.Steam);
string formatted = lobbyName.Render(255);
Check(formatted == "<size=60%><color=#00ffff>Lv.3</color> | <color=yellow>Steam</size>\n<color=yellow>A</color>\v\v");
Check(ReferenceEquals(formatted, lobbyName.Render(255)));
Check((lobbyName with { Access = 3 }).Render(255).Contains("<color=red>A"));
Check((lobbyName with { Platform = null }).Render(255) == "<color=yellow>A</color>");
Check((lobbyName with { Name = "B" }).Render(255).Contains(">B</color>"));
Check((lobbyName with { Level = uint.MaxValue }).Render(255).Contains("Lv.4294967296"));
Check((lobbyName with { Platform = InnerNet.Platforms.Android }).Render(255).Contains("Android"));
Check(LocalPages.Duration(3599) == "59:59");
Check(LocalPages.Duration(3600) == "60:00");
Check(AccessList.ValidCode("example#1234"));
Check(AccessList.ValidCode("áb_c#123"));
foreach (string invalid in new[] { null, "", "#", "a#", "#1234", "a1#1234", "a#b#c", "a# 1234", "a#1234\n" })
    Check(!AccessList.ValidCode(invalid));
string[] bans = { " # ignored", "aa#12345,123456789,bb#1234", " legacy ", ",abcdef123,Player" };
Check(!BanList.Contains(bans, "aa#1234", ""));
Check(!BanList.Contains(bans, "bb#1234", null));
Check(!BanList.Contains(bans, null, null));
Check(BanList.Contains(bans, "aa#12345", ""));
Check(BanList.Contains(bans, "legacy#1234", ""));
Check(BanList.Contains(bans, null, "abcdef123"));
Check(BanList.Contains(bans, "other", "123456789"));
Check(!BanList.Contains(new[] { ",e3b0cb855,name" }, null, "e3b0cb855"));
Check(IntroCooldown.Choose(3, true, 0.001f, false) == new IntroCooldown(5, 18));
Check(IntroCooldown.Choose(3, false, 1f, true) == new IntroCooldown(8, 13));
Check(IntroCooldown.Choose(0, false, 0.001f, false) == new IntroCooldown(5, 13));
Check(IntroCooldown.Choose(0, false, 0.001f, true) == null);
Check(IntroCooldown.Choose(1, true, 2.5f, false) == null);

var translations = Directory.CreateTempSubdirectory("ht-labels-");
try
{
    BanManager.DataPath = translations.FullName;
    Translator.Init();
    string folderPath = Path.Combine(translations.FullName, "Language");
    string english = Path.Combine(folderPath, "English.json");
    Check(Translator.Get("gameMaster") == "Game Master");
    var kick = ChatCommand.Match("/ki", out _);
    Check(LocalPages.Hint("/KI", kick, null) == "<color=#00000000>/KI</color>ck {name}");
    Check(LocalPages.Hint("/kick A", kick, "/kick Alex") == "<color=#00000000>/kick A</color>lex");
    Check(LocalPages.Hint("/KICK   A", kick, "/kick Alex") == "<color=#00000000>/KICK   A</color>lex");
    Check(LocalPages.Hint("/kick   ", kick, null).EndsWith("</color>{name}"));
    Check(LocalPages.Hint("/kick Alex", kick, "/kick Alex").EndsWith("</color>   Kick a player by name."));
    Check(LocalPages.Hint("/kick <", kick, "/kick <b>\n").EndsWith("‹</color>b› "));
    Check(LocalPages.Hint("/kick A\n", kick, null) == "");
    File.WriteAllText(english, """{"gameMaster":"GM","invalidFriendCodeKick":"{broken","showFPS":null}""");
    Translator.Init();
    Check(Translator.Get("gameMaster") == "GM");
    Check(Translator.Get("showFPS") == "Show FPS");
    Check(Translator.Get("invalidFriendCodeKick", "Alex").StartsWith("Alex "));
    Check(File.ReadAllText(english).Contains("showFPS"));
    foreach (string malformed in new[]
    {
        """{"gameMaster":"GM","showFPS":"\uD800"}""",
        """{"\uDC00":"Bad key","gameMaster":"GM"}""",
        """{"gameMaster":"Ambiguous","gameMaster":"GM"}"""
    })
    {
        File.WriteAllText(english, malformed);
        Translator.Init();
        Check(Translator.Get("gameMaster") == "GM" && Translator.Get("showFPS") == "Show FPS");
        Check(File.ReadAllText(english) == malformed);
    }
    const string mixed = """{"gameMaster":"GM","showFPS":42,"nested":{},"kick":"Custom kick"}""";
    File.WriteAllText(english, mixed);
    Translator.Init();
    Check(Translator.OptionLabel("gameMaster") == "GM" && Translator.OptionLabel("kick") == "Custom kick");
    Check(Translator.OptionLabel("showFPS") == "Show FPS" && Translator.OptionLabel("Standard") == "Standard");
    Check(File.ReadAllText(english) == mixed);
    HoryTweaks.Main.Instance.Config = new ConfigFile(Path.Combine(folderPath, "options.cfg"), false);
    var localized = new StringOptionItem(32, "gameMaster", 0, TabGroup.SystemSettings, false, Translator.Choices("kick", "ban"));
    Check(localized.Name == "GM" && localized.GetString() == "Custom kick");
    File.WriteAllText(english, "{broken");
    Translator.Init();
    Check(Translator.Get("gameMaster") == "Game Master" && File.ReadAllText(english) == "{broken");
    Check(Translator.Reload() && File.ReadAllText(english).Contains("gameMaster"));
    Check(localized.Name == "Game Master" && localized.GetString() == Translator.Get("kick"));
    string backup = Directory.GetFiles(folderPath, "English.json.*.bak").Single();
    Check(File.ReadAllText(backup) == "{broken");
    Check(Translator.Reload() && Directory.GetFiles(folderPath, "*.bak").Length == 1);
    File.WriteAllText(english, """{"helpDesc":"Custom description","allCommandsFull":"STALE_HELP","gameMaster":"GM","kick":"Custom kick"}""");
    Translator.Init();
    Check(localized.Name == "GM" && localized.GetString() == "Custom kick");
    Check(LocalPages.Help(1).Contains("Custom description") && !LocalPages.Help(1).Contains("STALE_HELP"));
    Check(Translator.Reload() && !LocalPages.Help(1).Contains("Custom description"));
    Check(localized.Name == "Game Master" && localized.GetString() == Translator.Get("kick"));
    Check(Directory.GetFiles(folderPath, "*.bak").Length == 2 && File.ReadAllText(backup) == "{broken");
    foreach (string invalidLanguage in new[] { "999", "Italian,SimplifiedChinese" })
    {
        File.WriteAllText(Path.Combine(folderPath, "YourLanguage.txt"), invalidLanguage);
        Translator.Init();
        Check(Translator._currentLang == Translator.SupportedLangs.English);
    }
    foreach (var language in Enum.GetValues<Translator.SupportedLangs>())
    {
        File.WriteAllText(Path.Combine(folderPath, "YourLanguage.txt"), $"  # comment\n{language}");
        Translator.Init();
        Check(Translator._currentLang == language);
        Check(localized.Name == Translator.Get("gameMaster") && localized.GetString() == Translator.Get("kick"));
        Check(localized.Selections[1] == Translator.Get("ban"));
        Check(!Translator.Get("disableChatModifier").StartsWith("<MISSING"));
        int pages = (ChatCommand.Help.Count + 4) / 5;
        var help = Enumerable.Range(1, pages).Select(page => LocalPages.Help(page)).ToArray();
        Check(help[0] == LocalPages.Help(0) && help[^1] == LocalPages.Help(int.MaxValue));
        Check(help.All(p => !p.Contains("<MISSING:") && p.Split('\n').Length <= 7));
        Check(help[^1].Contains($"/help</b>   {pages}/{pages}") && !help[^1].Contains("→"));
        var listed = ChatCommand.Help.SelectMany(c => c.Name.Split(", ")).ToArray();
        Check(listed.Distinct().Count() == 54 && listed.Length == 54);
        foreach (string command in listed) Check(ChatCommand.Match(command, out _)?.Name == command);
        foreach (var command in ChatCommand.Help)
            Check(help.Count(p => p.Contains("\n<b>" + command.Prompt + "</b>") ||
                p.Contains("\n<b>" + command.Prompt + " [n]</b>")) == 1);
        Check(help.Any(p => p.Contains("/sr, /speedrun")) && help.Any(p => p.Contains("/vote {letter}")));
    }
}
finally { translations.Delete(true); }

foreach (int first in new[] { -1, 0 })
{
    Check(OptionSteps.Wrap(first, 0, true, first) == first);
    Check(OptionSteps.Wrap(first, 0, false, first) == first);
    foreach (int count in new[] { 1, 2, 5, 15 })
    {
        Check(OptionSteps.Wrap(count - 1, count, true, first) == first);
        Check(OptionSteps.Wrap(first, count, false, first) == count - 1);
        for (int i = first; i < count - 1; i++)
        {
            Check(OptionSteps.Wrap(i, count, true, first) == null);
            Check(OptionSteps.Wrap(i + 1, count, false, first) == null);
        }
    }
}

var settings = Directory.CreateTempSubdirectory("ht-options-");
try
{
    string configPath = Path.Combine(settings.FullName, "ht.cfg");
    var optionsFile = HoryTweaks.Main.Instance.Config = new ConfigFile(configPath, false);
    optionsFile.Bind("Current Preset", "0", 0).Value = 999;
    for (int i = 0; i < 5; ++i)
        HoryTweaks.Main.PresetNames[i] = optionsFile.Bind("Preset Name Options", $"Preset{i+1}", $"Room {i+1}");
    var preset = new PresetOptionItem(0, TabGroup.SystemSettings);
    Check(OptionItem.CurrentPreset == 4 && preset.GetString() == "Room 5");
    var parent = new BooleanOptionItem(10, "Parent", false, TabGroup.ModSettings, false);
    var child = new BooleanOptionItem(11, "Child", true, TabGroup.ModSettings, false).SetParent(parent);
    var duration = new FloatOptionItem(12, "Delay", 3, TabGroup.ModSettings, false, new(0.5f, 10, 0.25f)).SetParent(child);
    Check(OptionItem.ForTab(TabGroup.ModSettings).SequenceEqual(new OptionItem[] { parent, child, duration }));
    Check(OptionItem.ForTab(TabGroup.ModerationSettings).Count == 0);
    var choice = new StringOptionItem(13, "Choice", 1, TabGroup.ModerationSettings, false, ["a", "b", "c"]);
    var players = new IntegerOptionItem(14, "Players", 2, TabGroup.GamemodeSettings, false, new(2, 14, 2));
    Check(parent.HasChildren && child.HasChildren && !duration.HasChildren);
    for (int i = 0; i < 5; i++)
    {
        preset.SetValue(i);
        Check(!child.IsVisible && !child.GetBool() && child.CurrentValue == 1 && !duration.IsVisible);
        parent.SetValue(1);
        Check(child.IsVisible && child.GetBool() && duration.IsVisible);
        choice.SetValue(i);
        players.SetValue(i);
        duration.SetValue(i);
        child.SetValue(i % 2);
    }
    for (int i = 4; i >= 0; --i)
    {
        preset.SetValue(i);
        Check(preset.GetString() == $"Room {i+1}" && duration.IsVisible == (i % 2 == 1));
        Check(players.GetFloat() == 2 + 2 * i && players.GetInt() == 2 + 2 * i);
        Check(choice.GetInt() == i % 3 && choice.GetString() == choice.Selections[i % 3]);
        Check(duration.GetFloat() == 0.5f + 0.25f * i);
    }
    optionsFile.Save();
    var savedOptions = new ConfigFile(configPath, false);
    for (int i = 0; i < 5; i++)
        Check(savedOptions.Bind($"Preset{i+1}", "12", -1).Value == i);
    var externalPreset = savedOptions.Bind("Current Preset", "0", 0);
    externalPreset.Value = 3;
    optionsFile.Reload();
    Check(preset.GetString() == "Room 4" && players.GetInt() == 8);
    externalPreset.Value = -1;
    optionsFile.Reload();
    Check(preset.GetString() == "Room 1" && players.GetInt() == 2);
    preset.CurrentEntry.Value = int.MaxValue;
    Check(preset.GetString() == "Room 5" && players.GetInt() == 10);
    foreach (int invalid in new[] { int.MinValue, -9, -1, 120, int.MaxValue })
    {
        choice.CurrentEntry.Value = parent.CurrentEntry.Value = child.CurrentEntry.Value = invalid;
        players.CurrentEntry.Value = duration.CurrentEntry.Value = invalid;
        Check(choice.GetString() == "b" && choice.GetInt() == 1);
        Check(!parent.GetBool() && child.GetValue() == 1 && !child.GetBool());
        Check(players.GetInt() == 2 && duration.GetFloat() == 3);
    }
    preset.SetValue(-1);
    Check(OptionItem.CurrentPreset == 4);
    preset.SetValue(5);
    Check(OptionItem.CurrentPreset == 0);
}
finally { settings.Delete(true); }

var auto = new AutoStartClock();
int scans = 0;
bool ScanLobby() { scans++; return true; }
for (int frame = 0; frame < 3600; frame++) auto.Refresh(frame / 60d, ScanLobby);
Check(scans is >= 275 and <= 300 && auto.Ready);
Console.WriteLine($"Stable lobby simulation, 60 seconds at 60 FPS: {scans} scans instead of 3600");
auto.Invalidate();
Check(!auto.Ready && auto.Refresh(60, () => false) && !auto.Ready);
Check(!auto.Refresh(60.04, ScanLobby) && !auto.Ready);
Check(auto.Refresh(60.06, ScanLobby) && auto.Ready);
auto.Invalidate();
Check(auto.Refresh(60.07, () => false) && !auto.Ready);
auto.Reset(60.08, null);
Check(auto.Refresh(60.08, ScanLobby));
Check(!auto.TryStart(1000, 5, 4));
auto.Reset(100, 10);
Check(auto.Refresh(109, ScanLobby) && !auto.TryStart(109, 5, 4));
Check(auto.Refresh(110, () => false) && !auto.TryStart(110, 5, 4));
Check(auto.Refresh(110.1, ScanLobby) && !auto.TryStart(110.1, 3, 4));
Check(auto.TryStart(110.1, 4, 4));
Check(auto.Automatic && !auto.TryStart(111, 5, 4));
auto.Reset(111, 10);
Check(!auto.Automatic && auto.Refresh(111.01, ScanLobby) && !auto.TryStart(111.01, 5, 4));
Check(auto.Refresh(121, ScanLobby) && auto.TryStart(121, 5, 4));
auto.Reset(122, null);
Check(!auto.Automatic && auto.Refresh(1000, ScanLobby) && !auto.TryStart(1000, 5, 4));

var schedule = new PollSchedule(5, 10, 20);
Check(schedule.Pending);
Check(!schedule.Due(14.999) && schedule.Due(15));
Check(schedule.TakeDue(14, false) == PollKind.None);
Check(schedule.TakeDue(15, false) == PollKind.Map);
Check(schedule.TakeDue(25, true) == PollKind.None);
Check(schedule.Due(25) && schedule.Due(40));
Check(schedule.TakeDue(40, false) == PollKind.Mode);
Check(!schedule.Pending);
Check(schedule.TakeDue(50, false) == PollKind.None);
Check(!schedule.Due(50));
Check(!new PollSchedule(0, null, null).Due(100));
Check(!new PollSchedule(0, 10, 20).Due(double.NaN));
schedule = new PollSchedule(0, 20, 10);
Check(schedule.TakeDue(30, false) == PollKind.Mode);
Check(schedule.TakeDue(30, false) == PollKind.Map);
schedule = new PollSchedule(0, 10, 10);
Check(schedule.TakeDue(10, false) == PollKind.Map);
Check(schedule.TakeDue(10, true) == PollKind.None);
Check(schedule.TakeDue(15, false) == PollKind.Mode);
Check(new PollSchedule(0, null, 10).TakeDue(10, false) == PollKind.Mode);
Check(new PollSchedule(0, null, null).TakeDue(500, false) == PollKind.None);

Check(RegionLabel.Matches("among.us", "among.us"));
Check(RegionLabel.Matches("EU.AMONG.US.:22023", "among.us"));
foreach (var host in new[] { null, "", "notamong.us", "among.us.example", "among.us:bad" })
    Check(!RegionLabel.Matches(host, "among.us"));
Check(RegionLabel.Official("Europe") == "Server: EU");
Check(RegionLabel.Custom("Custom", "AU-EU.aumods.us") == "Server: MEU");
Check(RegionLabel.Custom("Custom", "au-as.duikbo.at:22023") == "Server: MAS");
Check(RegionLabel.Custom("Custom", "aumods.us.example") == "Custom");
Check(RegionLabel.Custom("Niko233(EU)", null) == "Niko-EU");
{
    var crew = new PlayerControl("Crew", 1, 0);
    var dead = new PlayerControl("Dead", 2, 0);
    var left = new PlayerControl("Left", 3, 0);
    var seeker = new PlayerControl("Seeker", 4, 0);
    var loading = new PlayerControl("Loading", 5, 0) { cosmetics = null };
    dead.Data.IsDead = true;
    left.Data.Disconnected = true;
    seeker.Data.RoleType = AmongUs.GameOptions.RoleTypes.Shapeshifter;
    PlayerControl.AllPlayerControls = [null, crew, dead, left, seeker, loading];
    TeamShield.Refresh(true);
    Check(crew.Data.Updates == 1 && crew.protectedByGuardianId == 1);
    int shieldScans = 0;
    for (int frame = 1; frame <= 3000; frame++)
    {
        if (frame == 71)
        {
            crew.protectedByGuardianId = -1;
            TeamShield.Pending = true;
        }
        if (frame == 155) crew.protectedByGuardianId = -1;
        if (TeamShield.Due(frame % 50 == 0))
        {
            shieldScans++;
            TeamShield.Refresh();
        }
        if (frame == 71) Check(crew.Data.Updates == 2);
        if (frame == 200) Check(crew.Data.Updates == 3);
    }
    Check(shieldScans == 61 && crew.Data.Updates == 3);
    loading.cosmetics = new();
    TeamShield.Refresh(true);
    Check(loading.Data.Updates == 1 && crew.Data.Updates == 4);
    Check(dead.Data.Updates == 0 && left.Data.Updates == 0 && seeker.Data.Updates == 0);
}
var afk = new AfkTracker();
afk.Configure(15, true, 0);
for (int tick = 0; tick <= 30; tick++)
{
    Check(afk.Check(1, -0.8f, 1.2f, tick, 0) == (tick is 15 or 30));
    Check(!afk.Check(2, tick % 5 == 0 ? 6f : -0.8f, 1.2f, tick, 0));
    Check(!afk.Check(3, tick * 0.01f, 1.2f, tick, 0));
    Check(!afk.Check(4, float.NaN, 0, tick, 0));
    if (tick != 10 && tick != 20) Check(!afk.Check(5, 0, 0, tick, 0));
    if (tick % 10 == 0) afk.Forget(6);
    Check(!afk.Check(6, 0, 0, tick, 0));
}
afk.Clear();
Check(!afk.Check(1, -0.8f, 1.2f, 31, 0));
for (int tick = 32; tick <= 47; tick++)
{
    if (tick == 40) afk.Configure(15, true, 1);
    Check(!afk.Check(1, -0.8f, 1.2f, tick, 0));
}
var fps = new FrameRate();
int samplesTaken = 0;
for (int frame = 0; frame < 3600; frame++)
{
    double now = frame / 60d;
    if (!fps.Due(now)) continue;
    fps.Sample(frame, now);
    samplesTaken++;
}
Check(samplesTaken == 120 && fps.Value == 60 && fps.Due(0));
fps.Reset();
fps.Sample(0, 0);
fps.Sample(29, 0.49);
Check(fps.Value == 0);
fps.Sample(30, 0.5);
Check(fps.Value == 60);
fps.Sample(30, 0.5);
fps.Sample(31, double.NaN);
Check(fps.Value == 60);
fps.Sample(60, 2);
Check(fps.Value == 30);
for (int i = 1; i <= 10; i++) fps.Sample(60 + 60 * i, 2 + i * 0.5);
Check(fps.Value == 120);
fps.Sample(1, 0);
Check(fps.Value == 0);
fps.Sample(31, 1);
Check(fps.Value == 30);
fps.Reset();
Check(fps.Value == 0);

for (int id = 0; id <= byte.MaxValue; id++)
{
    Check(MapArea.ResolveMap(MapArea.BaseMap((byte)id), id == 3) == id);
    if (id < 6) Check(MapArea.IconSlot(id) == new[] { 0, 1, 2, 4, 5, 3 }[id]);
    Check(MapArea.ResolveMap((byte)id, false) == id);
    Check(MapArea.ResolveMap((byte)id, true) == (id == 0 ? 3 : id));
}
// Valid amounts for each system on Skeld, Mira, Polus, Dleks, Airship and Fungle.
byte[] pair = [32, 33, 64, 65], panel = [16, 17, .. pair], oxygen = [64, 65], lights = [0, 1, 2, 3, 4];
var validSystems = new Dictionary<SystemTypes, byte[][]>
{
    [SystemTypes.LifeSupp] = [oxygen, oxygen, [], oxygen, [], []],
    [SystemTypes.Comms] = [[0], panel, [0], [0], [0], panel],
    [SystemTypes.Electrical] = [lights, lights, lights, lights, lights, []],
    [SystemTypes.Laboratory] = [[], [], pair, [], [], []],
    [SystemTypes.Reactor] = [pair, pair, [], pair, [], pair],
    [SystemTypes.HeliSabotage] = [[], [], [], [], panel, []],
    [SystemTypes.MushroomMixupSabotage] = [[], [], [], [], [], []]
};
foreach (var (system, maps) in validSystems)
    for (byte map = 0; map < maps.Length; map++)
        for (int amount = 0; amount <= byte.MaxValue; amount++)
            Check(SystemUpdateRules.InvalidUpdate(system, map, (byte)amount) == !maps[map].Contains((byte)amount));
Check(validSystems.Keys.All(SystemUpdateRules.Checked) && !SystemUpdateRules.Checked(SystemTypes.Other));
Check(!SystemUpdateRules.InvalidUpdate(SystemTypes.Other, 0, 255));

var zone = new MapArea(2, 3, 1.5f);
Check(zone.Contains(2, 3));
Check(zone.Contains(3.5f, 3));
Check(!zone.Contains(MathF.BitIncrement(3.5f), 3));
Check(!zone.Contains(float.NaN, 3));
Check(MapArea.AtSpawn(0, -0.8f, 1.2f));
Check(MapArea.AtSpawn(1, 23.9f, 2.6f));
Check(MapArea.AtSpawn(2, 19.5f, -16.9f));
Check(MapArea.AtSpawn(3, 4.5f, 1.2f));
Check(!MapArea.AtSpawn(3, -4.5f, 1.2f));
Check(MapArea.AtSpawn(4, 11, 15.3f));
Check(MapArea.AtSpawn(5, -3.1f, -1.3f));
Check(!MapArea.AtSpawn(255, 0, 0));

Check(ChatCommand.TryPage("/Help   5", out var helpVerb, out int helpPage) && helpVerb == "/help" && helpPage == 5);
Check(!ChatCommand.TryPage("/helper", out _, out _));
Check(ChatCommand.TryPage("/help", out _, out helpPage) && helpPage == 1);
Check(ChatCommand.TryPage("/help -1", out _, out helpPage) && helpPage == 1);
Check(ChatCommand.TryPage("/HISTORY", out var verbPage, out var page) && verbPage == "/history" && page == 1);
Check(ChatCommand.TryPage("/Summary    29", out verbPage, out page) && verbPage == "/summary" && page == 29);
foreach (string suffix in new[] { " ", " 0", " -5", " xyz", " 999999999999999", " 1 2" })
    Check(ChatCommand.TryPage("/history" + suffix, out verbPage, out page) && verbPage == "/history" && page == 1);
foreach (string invalid in new[] { "", "/", "/his", "/historyx", "/summary1", "hello world", "/history2 4" })
    Check(!ChatCommand.TryPage(invalid, out _, out _));
foreach (string alias in new[] { "/col", "/color", "/colour" })
    Check(ChatCommand.ColorArgument(alias + "   dark blue ") == "dark blue");
foreach (string invalid in new[] { "/col", "/colors blue", "/colourful red", "hey blue", "/colx blue" })
    Check(ChatCommand.ColorArgument(invalid) == null);
foreach (var entry in ChatCommand.Help)
foreach (string name in entry.Name.Split(", "))
{
    var match = ChatCommand.Match(name.ToUpperInvariant() + "   João 🚀", out var value);
    Check(entry.Argument == null ? match == null : match?.Name == name && value.SequenceEqual("João 🚀"));
}
Check(ChatCommand.Match("/", out _)?.Name == "/help");
Check(ChatCommand.Match("/s", out _)?.Name == "/s");
Check(ChatCommand.Match("/S", out _)?.Name == "/s");
Check(ChatCommand.Match("/sn", out _)?.Completion == "/sns");
Check(ChatCommand.Match("/k", out _)?.Completion == "/kick ");
Check(ChatCommand.Match("/KICK   Dark Blue", out var typed)?.Argument == "name" && typed.SequenceEqual("Dark Blue"));
Check(ChatCommand.Match("/color ", out var empty)?.Prompt == "/color {color}" && empty.IsEmpty);
foreach (var invalid in new[] { "", "s", "/unknown", "/help other", "/ki alex", "/ x", "/kick \nAlex", "/t test\rsecond", "/kick A\r\n" })
    Check(ChatCommand.Match(invalid, out _) == null);
long allocatedBeforeLookup = GC.GetAllocatedBytesForCurrentThread();
int matchedChars = 0;
for (int i = 0; i < 1000; i++)
    if (ChatCommand.Match("/kick   Alex", out var namePart) != null) matchedChars += namePart.Length;
long lookupBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBeforeLookup;
Check(matchedChars == 4000 && lookupBytes == 0);
Check(ChatCommand.Best("al", "Alfred", "Alex") == "Alex");
Check(ChatCommand.Best("al", "Alfred", "Bob") == "Alfred");

string[] palette = ["red","blue","green","pink","orange","yellow","black","white","purple","brown",
    "cyan","lime","maroon","rose","banana","gray","tan","coral"];
for (int i = 0; i < palette.Length; ++i)
{
    Check(PlayerColor.TryParse(palette[i].ToUpperInvariant(), out byte id) && id == i);
    Check(PlayerColor.TryParse(i.ToString(), out id) && id == i);
}
foreach (string invalid in new[] { null, "", "Red,Blue", "Blue, Green", "-1", "18", "19", "255", "256", "999999999", "00.5", "Bl" })
    Check(!PlayerColor.TryParse(invalid, out _));
{
    var owner = new PlayerControl("host", 0, 0) { AmOwner = true };
    var blue = new PlayerControl("Red", 1, 1);
    var second = new PlayerControl("RED", 2, 1);
    PlayerControl.AllPlayerControls = [null, owner, blue, second];
    SeekerSelection.Manual.AddRange([99, 0, 2, 1]);
    Check(SeekerSelection.Choose(1, false).SetEquals([0]));
    Check(SeekerSelection.Choose(1, true).SetEquals([2]));
    Check(SeekerSelection.Choose(2, true).SetEquals([1, 2]));
    Check(SeekerSelection.Choose(0, true).Count == 0);
    SeekerSelection.Manual.Clear();
    Check(SeekerSelection.Choose(1, true).Count == 1);
    Check(SeekerSelection.Choose(15, false).SetEquals([0, 1, 2]));
    Check(PlayerTarget.Find("host") == null && PlayerTarget.Find("host", allowOwner: true) == owner.Data);
    Check(PlayerTarget.Find("Red") == null && PlayerTarget.Find("Blue", true) == null);
    second.Data.Disconnected = true;
    SeekerSelection.Manual.Add(2);
    Check(SeekerSelection.Choose(1, true).SetEquals([1]));
    SeekerSelection.Manual.Clear();
    Check(PlayerTarget.Find("red") == blue.Data && PlayerTarget.Find("red", true) == null);
    Check(PlayerTarget.Find("blue", true) == blue.Data && PlayerTarget.Find("256", true) == null);
    blue.Data.DefaultOutfit = null;
    Check(PlayerTarget.Find("blue", true) == null);
    blue.Data.PlayerId = 255;
    Check(PlayerTarget.Find("red") == null);
    blue.Data.PlayerId = 1;
    blue.Data.ClientId = -1;
    Check(PlayerTarget.Find("red") == null);
    Check(SeekerSelection.Choose(1, true).Count == 0);
    blue.Data = null;
    Check(SeekerSelection.Choose(1, true).Count == 0);
    Check(PlayerTarget.Find("red") == null);
}

{
    var host = new PlayerControl("Sam", 0, 0) { AmOwner = true };
    var twin = new PlayerControl("sam", 3, 3);
    var decoy = new PlayerControl("ID3", 5, 5);
    twin.Data.FriendCode = "tealfox#1234";
    PlayerControl.AllPlayerControls = [host, null, twin, decoy];
    Check(PlayerTarget.Search("").Count == 3);
    Check(PlayerTarget.Search("SAM").SequenceEqual([host.Data, twin.Data]));
    Check(PlayerTarget.Search("tealfox#1234").SequenceEqual([twin.Data]));
    Check(PlayerTarget.Search("id3").SequenceEqual([twin.Data, decoy.Data]) && PlayerTarget.Search("id30").Count == 0);
    // A player named after someone else's ID must not redirect a kick.
    Check(PlayerTarget.Find("ID3") == null && PlayerTarget.Find("ID5") == decoy.Data);
    decoy.Data.Disconnected = true;
    Check(PlayerTarget.Find("ID3") == twin.Data && PlayerTarget.Find("sam") == twin.Data && PlayerTarget.Find("ID0") == null);
    Check(PlayerTarget.Search("ID5").Count == 0);
}

foreach (string valid in new[] { "a", "Hory Hours", "0123456789", "Ñandú", "Игрок", "日本語", "한국어" })
    Check(PlayerName.Valid(valid));
foreach (string invalid in new[] { null, "", "   ", "x_X", "♥", "elevenchars", "<b>", "a\nb", "a\u202Eb", "a\u200Bb", "🚀", "\uD83D", "\uE000" })
    Check(!PlayerName.Valid(invalid));
Check(PlayerName.WithoutTags("<size=99>Bob</size>") == "size=99Bob/size" && PlayerName.WithoutTags(null) == null);
Check(ReferenceEquals(PlayerName.WithoutTags(palette[0]), palette[0]));

{
    var english = Changelog.Load("English");
    Check(english.Number == english.Version.Major * 1_000_000 + english.Version.Minor * 1000 + english.Version.Build);
    Check(english.Title == $"HoryTweaks {english.Version}" && DateTime.TryParse(english.Date, out _));
    int changes = english.Text.Count(c => c == '•');
    string[] languages = ["English", "Latam", "Brazilian", "Portuguese", "Korean", "Russian", "Dutch", "Filipino", "French", "German",
        "Italian", "Japanese", "Spanish", "SChinese", "TChinese", "Irish"];
    foreach (string language in languages)
    {
        var translated = Changelog.Load(language);
        Check(translated.Version == english.Version && translated.Date == english.Date && translated.Text.Count(c => c == '•') == changes);
        Check(language == "English" || translated.Subtitle != english.Subtitle && translated.Text != english.Text);
        Check(!translated.Text.Contains('<') && !translated.Text.Contains('\r'));
    }
    Check(Changelog.Load("Klingon") == english);
    Check(Changelog.PickLanguage(Translator.SupportedLangs.English, "Brazilian") == "Brazilian");
    Check(Changelog.PickLanguage(Translator.SupportedLangs.SimplifiedChinese, "English") == "SChinese");
    foreach (var mod in Enum.GetValues<Translator.SupportedLangs>()) Check(languages.Contains(Changelog.PickLanguage(mod, "English")));
}

Check(ChatCommand.ArgumentOf("/name", "/NAME   João Dois ") == "João Dois" && ChatCommand.ArgumentOf("/name", "/name") == "");
Check(ChatCommand.ArgumentOf("/name", "/names x") == null && ChatCommand.ArgumentOf("/name", "/nam") == null);
Check(ChatCommand.ColorArgument("/colorall red") == null && ChatCommand.ArgumentOf("/colorall", "/colorall red") == "red");
Check(ChatCommand.Match("/color", out _)?.Name == "/color" && ChatCommand.Match("/colora", out _)?.Completion == "/colorall ");
Check(ChatCommand.Match("/pl", out _)?.Completion == "/player " && ChatCommand.Match("/n", out _)?.Completion == "/name ");
Check(ChatCommand.Match("/player ho", out var card)?.Local == true && card.SequenceEqual("ho"));
Check(ChatCommand.Match("/colorall r", out _)?.Argument == "color" && ChatCommand.Match("/kick a", out _)?.Local == false);
foreach (string input in new[] { "/help", "/PLAYER me", "/summary", "/history", "/dump", "/reload" })
    Check(ChatCommand.Match(input, out _, guest: true)?.Local == true, input);
foreach (string input in new[] { "/kick a", "/colorall red", "/col red", "/colour blue", "/color 2", "/name Alex", "/start", "/admin", "/ban", "/eg", "/cmd name Alex" })
    Check(ChatCommand.Match(input, out _, guest: true) == null, input);
Check(ChatCommand.Match("/s", out _, guest: true)?.Name == "/summary");
Check(ChatCommand.Match("/r", out _, guest: true)?.Name == "/reload");
Check(ChatCommand.GuestHelp.All(c => c.Local) && !ChatCommand.GuestHelp.Any(c => c.DescriptionKey is "nameDesc" or "colDesc"));
Check(ChatCommand.RequestedName("/cmd name Ana Maria") == "Ana Maria");
Check(ChatCommand.RequestedName("/CMD NAME João") == "João" && ChatCommand.RequestedName("/name Alex") == "Alex");
Check(ChatCommand.RequestedName("/cmd names a") == null && ChatCommand.RequestedName("/cmd admin Alex") == null);

{
    var outfit = new Outfit("hat_a", "skin_b", "visor_c", "pet_d", "plate_e");
    Check(Outfit.Parse(outfit.ToString()) == outfit);
    foreach (string broken in new[] { null, "", "a|b|c|d", "a|b|c|d|e|f", "a||c|d|e", new string('x', 128) + "|b|c|d|e" })
        Check(Outfit.Parse(broken) == Outfit.Empty);
}

foreach (string verb in new[] { "/kick", "/ban", "/ckick", "/cban" })
{
    Check(RemovalCommand.TryParse(verb + "  dark blue ", out var removal));
    Check(removal.Target == "dark blue");
    Check(removal.ByColor == verb.StartsWith("/c"));
    Check(removal.Ban == verb.EndsWith("ban"));
    for (int access = 0; access < 5; access++)
        Check(removal.Allowed(access, 2, 3) == (access >= (removal.Ban ? 3 : 2)));
    Check(!removal.Allowed(2, 3, 1));
}
foreach (string other in new[] { "/ban", "/banned player", "/color red", "/kickoff red", "kick red", "" })
    Check(!RemovalCommand.TryParse(other, out _));

var presets = new IntegerValueRule(0, 4, 1);
foreach (int index in new[] { int.MinValue, -12, -6, -5, -2, -1, 0, 1, 4, 5, 6, int.MaxValue })
    Check(presets.RepeatIndex(index) == (index % 5 + 5) % 5);
var wideRange = new IntegerValueRule(int.MinValue, int.MaxValue, int.MaxValue);
Check(wideRange.GetNearestIndex(int.MaxValue) == 2);
Check(new IntegerValueRule(0, 3, 2).GetNearestIndex(3) == 1);
var delays = new FloatValueRule(0.5f, 10f, 0.25f);
for (int i = 0; i < 39; ++i)
    Check(delays.GetNearestIndex(delays.GetValueByIndex(i)) == i);
Check(delays.GetNearestIndex(float.NaN) == 0);
Check(delays.GetNearestIndex(float.NegativeInfinity) == 0);
Check(delays.GetNearestIndex(float.PositiveInfinity) == 38);
Check(delays.GetValueByIndex(-1) == 10f);
Check(delays.GetValueByIndex(39) == 0.5f);
Check(new FloatValueRule(0f, 0.7f, 0.1f).RepeatIndex(7) == 7);
Check(new FloatValueRule(0f, 0.72f, 0.1f).RepeatIndex(8) == 0);
Check(new IntegerValueRule(2, 2, 1).GetValueByIndex(int.MinValue) == 2);


Check(OptionSteps.Next(10, 0, 10, 1, 1) == 0);
Check(OptionSteps.Next(0, 0, 10, 1, -1) == 10);
Check(OptionSteps.Next(0, 0, 10, 1, 5) == 5);
Check(OptionSteps.Next(9, 0, 10, 1, 5) == 10);
Check(OptionSteps.Next(9, 0, 10, 1, -10) == 0);
Check(OptionSteps.Next(0.001f, 0.001f, 900, 0.5f, 1, true) == 0.5f);
Check(OptionSteps.Next(0.5f, 0.001f, 900, 0.5f, -1, true) == 0.001f);
var killerStats = new MatchStats(1, "A", "Impostor", "Red", true);
killerStats.RecordTasks(1, new(1, 4));
Check(killerStats.Tasks == null);
var victimStats = new MatchStats(2, "<B>", "Engineer", "Blue", false);
Check(victimStats.Name == "‹B›");
victimStats.RecordTasks(2, new(1, 4));
victimStats.RecordTasks(3, new(3, 4));
Check(victimStats.Tasks == new TaskProgress(1, 4));
Check(victimStats.Die(killerStats) && killerStats.Kills == 1);
Check(!victimStats.Die(killerStats) && !victimStats.Die() && killerStats.Kills == 1);
victimStats.RecordTasks(2, new(2, 4));
victimStats.RecordTasks(2, default);
Check(victimStats.Tasks == new TaskProgress(2, 4));
Check(victimStats.Leave() && !victimStats.Leave());
victimStats.RecordTasks(2, new(4, 4));
Check(victimStats.Tasks == new TaskProgress(2, 4));
var disconnected = new MatchStats(3, "C", "Engineer", "White", false);
Check(disconnected.Leave() && !disconnected.Die(killerStats) && killerStats.Kills == 1);
var exiled = new MatchStats(4, "D", "Crewmate", "Green", false);
Check(exiled.Die() && !exiled.Die(killerStats) && killerStats.Kills == 1);
Check(killerStats.Die(killerStats) && killerStats.Kills == 1);
Check(new TaskProgress(2, 4).ToString() == "  2/4");
Check(!new TaskProgress(0, 0).RepeatedAfterFinish(0));
Check(!new TaskProgress(2, 4).RepeatedAfterFinish(4));
Check(!new TaskProgress(4, 4).RepeatedAfterFinish(5));
Check(!new TaskProgress(4, 4).RepeatedAfterFinish(3));
Check(new TaskProgress(4, 4).RepeatedAfterFinish(4));
Check(!TaskProgress.HasWon(0, 0, 100));
Check(!TaskProgress.HasWon(1, -1, 50));
Check(!TaskProgress.HasWon(-1, 1, 50));
Check(TaskProgress.HasWon(int.MaxValue, int.MaxValue, 100));
for (int total = 1; total <= 150; total++)
for (int percent = 30; percent <= 100; percent += 5)
{
    int minimum = (int)Math.Ceiling(total * percent / 100m);
    Check(TaskProgress.HasWon(minimum, total, percent));
    Check(!TaskProgress.HasWon(minimum - 1, total, percent));
}

// Reference output from the original 1,090 mappings in scalar order.
{
    var scalars = new System.Text.StringBuilder();
    for (int code = 0; code <= 0x10ffff; code++)
        if (System.Text.Rune.IsValid(code)) scalars.Append(new System.Text.Rune(code));
    var bytes = System.Text.Encoding.UTF8.GetBytes(ChatText.Normalize(scalars.ToString()));
    Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) ==
        "A81EC5659EF691A47DB7A6E805BF0BFA8784348A755344BAC9E3A0035233D50B");
}
foreach (int length in new[] { 1, 119, 120, 121, 1000 })
    Check(ChatText.Normalize(new string('㎯', length)) == string.Concat(Enumerable.Repeat("rads2", length)));
Check(ChatText.Normalize("𝖬\uD800🚀\uDC00Ⅷ") == "M\uD800🚀\uDC00viii");
Check(ChatText.Normalize("Çãö ﬃ 𝖬!🚀") == "Cao ffi M 🚀");
Check(ChatText.Normalize("a\uD800b") == "a\uD800b");
Check(LocalPages.Paste("abc", "def", 5) == "abcde");
Check(LocalPages.Paste("abc", "def", 2) == "abc");
Check(LocalPages.Paste("abc", null, 4) == "abc");
Check(LocalPages.Paste("abc", "def", 0) == "abcdef");
Check(LocalPages.Paste("abc", "🚀!", 4) == "abc");
Check(LocalPages.Paste("abc", "🚀!", 5) == "abc🚀");
Check(LocalPages.Render("T", Array.Empty<string>(), 1, 1, true) == "<b>T</b>   1/1");
Check(LocalPages.Render("T", new[] { "A", "B" }, int.MaxValue, int.MaxValue, false) == "<b>T</b>   1/1\nA\nB");
foreach (int invalidSize in new[] { -1, 0 })
{
    try { LocalPages.Render("T", Array.Empty<string>(), 1, invalidSize, false); Check(false); }
    catch (ArgumentOutOfRangeException error) { Check(error.ParamName == "size"); }
}
var historyStamp = new DateTime(2026, 12, 14, 23, 59, 0);
var archive = Enumerable.Range(0, 13).Select(i => new ChatLine(historyStamp.AddMinutes(i), "<host>", $"test {i} 🚀")).ToList();
var expected = archive.Select(line => $"<color=#84B6E5>{line.Time:HH:mm}</color> ‹host›  {line.Text}").ToArray();
foreach (int historyPage in new[] { -1, 1, 2, 3, int.MaxValue })
    Check(LocalPages.Render("/history", archive, historyPage, 6, true, ChatLine.Append) ==
        LocalPages.Render("/history", expected, historyPage, 6, true));
var sent = new SentHistory();
Check(sent.Move(true, "draft") == "draft");
sent.Add("first");
sent.Add("second");
sent.Add("second");
sent.Add("   ");
Check(sent.Move(false, "draft") == "draft");
Check(sent.Move(true, "draft") == "second");
Check(sent.Move(true, "second") == "first");
Check(sent.Move(true, "edited") == "edited");
Check(sent.Move(false, "first") == "second");
Check(sent.Move(false, "second") == "draft");
Check(sent.Move(true, "next") == "second");
sent.Add("third");
Check(sent.Move(true, "new") == "third" && sent.Move(false, "third") == "new");
sent = new();
Check(sent.Move(true, "") == "" && sent.Move(false, "") == "");
Check(LocalPages.Plain("<b>") == "‹b›");
foreach (var n in new[] {0, 1, 5, 6, 7, 12, 13, 50000})
foreach (bool reverse in new[] {false, true})
{
    var lines = Enumerable.Range(0, n).Select(i => i.ToString()).ToArray();
    string Page(int i) => LocalPages.Render("T", lines, i, 6, reverse);
    var pages = Enumerable.Range(1, Math.Max(1, (n + 5) / 6)).Select(Page).ToArray();
    Check(Page(-1) == pages.First());
    Check(Page(int.MaxValue) == pages.Last());
    Check((reverse ? pages.Reverse() : pages).SelectMany(p => p.Split('\n').Skip(1)).SequenceEqual(lines));
}

var poll = new LobbyPoll(true, 5, 2.2, new("A", 0, true), new("B", 1, false), new("C", 2, true));
Check(poll.Ballot == "A: A\nC: C");
poll.Vote(99, "/vote c", 1);
Check(!poll.Open(2.19) && poll.Open(3) && !poll.Open(4));
Check(!poll.Closed(7.99) && poll.Closed(8));
foreach (var invalid in new[] {"/vote b", "/vote", "/vote z", "/vote /", "/vote aa", "hello"})
    poll.Vote(1, invalid, 3);
Check(poll.Result().Winner == null);
poll.Vote(1, "/vote a", 3);
poll.Vote(1, "/vote c", 4);
Check(poll.Result().Winner.Id == 0);
poll.Vote(2, "/vote c", 5);
Check(poll.Result().Winner == null);
poll.Vote(3, "/vote c", 6);
Check(poll.Result().Winner.Id == 2);
poll.Leave(3, 6.5);
poll.Leave(3, 6.6);
Check(poll.Result().Winner == null);
poll.Vote(3, "/vote a", 7.99);
poll.Vote(4, "/vote c", 8);
poll.Leave(1, 8);
Check(poll.Result().Winner.Id == 0 && poll.Result().Winner.Votes == 2);
Check(!new LobbyPoll(true, 5, 0).Open(0));
var modes = new LobbyPoll(false, 60, 0, new("Standard", 0, true), new("0 Kill Cooldown", 0, true, true),
    new("Speedrun", 2, true), new("Shift and Seek", 1, true), new("Poof and Seek", 3, true));
Check(modes.Open(0) && modes.Announcement.Length <= 120);
for (int i = 0; i < 15; i++) modes.Vote(i, "/vote b", 1);
Check(modes.Result().Winner.ZeroCooldown && modes.Result().Message.Length <= 120);
for (int votes = 0; votes < 216; votes++)
{
    var election = new LobbyPoll(true, 5, 0, new("A", 0, true), new("B", 1, true), new("C", 2, true));
    election.Open(0);
    int[] counts = [votes % 6, votes / 6 % 6, votes / 36];
    int voter = 0;
    for (int i = 0; i < counts.Length; i++)
        for (int j = 0; j < counts[i]; j++) election.Vote(voter++, $"/vote {(char)('a' + i)}", 2);
    int maximum = counts.Max();
    var result = election.Result();
    Check(counts.Count(n => n == maximum) == 1
        ? result.Winner?.Id == Array.IndexOf(counts, maximum) && result.Winner.Votes == maximum
        : result.Winner == null);
}

var folder = Directory.CreateTempSubdirectory();
try
{
    var sourceLog = Path.Combine(folder.FullName, "LogOutput.log");
    var stamp = new DateTime(2026, 12, 14, 11, 15, 23);
    File.WriteAllText(sourceLog, "one");
    string firstLog = LogExport.Copy(sourceLog, folder.FullName, "v2", stamp);
    File.WriteAllText(sourceLog, "two");
    string secondLog = LogExport.Copy(sourceLog, folder.FullName, "v2", stamp);
    Check(firstLog == Path.Combine(folder.FullName, "HT-logs", "HT-v2-2026-12-14_11.15.23.log"));
    Check(firstLog != secondLog && File.ReadAllText(firstLog) == "one" && File.ReadAllText(secondLog) == "two");
    File.Delete(sourceLog);
    try { LogExport.Copy(sourceLog, folder.FullName, "v2", stamp); Check(false); }
    catch (FileNotFoundException) { Check(Directory.GetFiles(Path.GetDirectoryName(firstLog)).Length == 2); }
    File.WriteAllText(sourceLog, "parallel");
    var exports = new string[16];
    Parallel.For(0, exports.Length, i => exports[i] = LogExport.Copy(sourceLog, folder.FullName, "v2", stamp));
    Check(exports.Distinct().Count() == exports.Length && exports.All(file => File.ReadAllText(file) == "parallel"));
    Check(File.ReadAllText(firstLog) == "one" && File.ReadAllText(secondLog) == "two");
    try
    {
        AtomicFile.Write(firstLog, temp =>
        {
            File.WriteAllText(temp, "incomplete");
            throw new IOException("interrupted write");
        });
        Check(false);
    }
    catch (IOException) { Check(File.ReadAllText(firstLog) == "one"); }
    Check(!Directory.EnumerateFiles(Path.GetDirectoryName(firstLog), "*.tmp").Any());
    var path = Path.Combine(folder.FullName, "presets.cfg");
    var config = new ConfigFile(path, false);
    config.Bind("Preset1", "23001", 0).Value = 1;
    config.Bind("Preset5", "23001", 0).Value = 2;
    var loaded = new ConfigFile(path, false);
    ConfigBatch.Bind(loaded, () =>
    {
        Check(!loaded.SaveOnConfigSet);
        Check(loaded.Bind("Preset1", "23001", 0).Value == 1);
        Check(loaded.Bind("Preset5", "23001", 0).Value == 2);
        loaded.Bind("Preset2", "23001", 3);
    });
    Check(loaded.SaveOnConfigSet);
    Check(new ConfigFile(path, false).Bind("Preset2", "23001", 0).Value == 3);
    string saved = File.ReadAllText(path);
    try
    {
        ConfigBatch.Bind(loaded, () =>
        {
            loaded.Bind("Preset3", "23001", 4);
            throw new InvalidOperationException();
        });
    }
    catch (InvalidOperationException) { }
    Check(loaded.SaveOnConfigSet && File.ReadAllText(path) == saved);
    loaded.SaveOnConfigSet = false;
    ConfigBatch.Bind(loaded, () => loaded.Bind("Preset4", "23001", 0));
    Check(!loaded.SaveOnConfigSet && File.ReadAllText(path) == saved);

    foreach (var (original, alternate) in new[] { ("Deniednames.txt", "DeniedNames.txt"), ("Deniedwords.txt", "DeniedWords.txt"), ("Startwords.txt", "StartWords.txt") })
    {
        string Resolve() => AccessList.ResolvePath(folder.FullName, original, alternate);
        string primary = Path.Combine(folder.FullName, original);
        string alias = Path.Combine(folder.FullName, alternate);
        Check(Resolve() == primary);
        File.WriteAllText(alias, "existing");
        Check(File.ReadAllText(Resolve()) == "existing");
        File.WriteAllText(primary, "primary");
        Check(Resolve() == primary && File.ReadAllText(Resolve()) == "primary");
    }
    var paths = new[] {"vip","mod","admin"}.Select(name => Path.Combine(folder.FullName, name)).ToArray();
    var access = new AccessList(paths[0], paths[1], paths[2]);
    Check(access.Lookup("test#1234") == 0);
    File.WriteAllLines(paths[0], [" test#1234 ", "#hidden#1234", "friendcode#0000"]);
    File.WriteAllLines(paths[1], ["mod#9999"]);
    File.WriteAllLines(paths[2], ["test#1234"]);
    Check(access.Lookup("test#1234") == 3);
    Check(access.Lookup("test#1234", true) == 3);
    File.WriteAllText(paths[2], "peer#1234");
    Check(access.Lookup("test#1234") == 1 && access.Lookup("peer#1234") == 3);
    File.WriteAllText(paths[2], "test#1234");
    Check(access.Lookup("test#1234") == 3 && access.Lookup("peer#1234") == 0);
    Check(access.Lookup("#hidden#1234") == 0);
    Check(access.Lookup("mod#9999") == 2);
    Check(access.Lookup("test#123") == 0);
    Check(access.Lookup("hidden#1234") == 0);
    Check(access.Lookup("friendcode#0000") == 0);
    Check(access.Lookup(null) == 0);
    foreach (string invalid in new[] { null, "", "  ", "#comment", "friendcode#0000", "abc#1234\nfoo#2222", " x#1" })
        Check(!access.Edit(paths[0], invalid, false));
    Check(access.Edit(paths[2], "new#0001", false) && access.Lookup("new#0001", true) == 3);
    string beforeDuplicate = File.ReadAllText(paths[2]);
    Check(access.Edit(paths[2], "new#0001", false) && beforeDuplicate == File.ReadAllText(paths[2]));
    File.AppendAllText(paths[2], "\n new#0001 \n#comment\nnew#00012");
    Check(access.Edit(paths[2], "new#0001", true) && access.Lookup("new#0001", true) == 0);
    Check(access.Lookup("new#00012") == 3 && access.Lookup("test#1234") == 3);
    Check(File.ReadAllLines(paths[2]).Contains("#comment") && !Directory.EnumerateFiles(folder.FullName, "*.tmp").Any());
    string words = Path.Combine(folder.FullName, "words");
    File.WriteAllLines(words, [" # ignored", "", " Start ", "start"]);
    var warnings = new Dictionary<int, int>();
    int? permission = null;
    bool Penalize(string message, bool partial = false) =>
        access.ShouldPenalize(words, message, partial, 42, "test#1234", ref permission, warnings, 2);
    Check(!Penalize("restart") && !Penalize("# ignored") && permission == null);
    Check(!Penalize("START") && permission == 3 && warnings.Count == 0);
    File.Delete(paths[2]);
    Check(access.Lookup("test#1234") == 1);
    File.WriteAllText(paths[0], "");
    permission = null;
    Check(!Penalize("start") && permission == 0 && warnings[42] == 1);
    permission = null;
    Check(Penalize("restart", true) && warnings[42] == 2);
    warnings.Remove(42);
    permission = null;
    Check(!Penalize("start") && warnings[42] == 1);
    File.WriteAllText(paths[1], "test#1234");
    permission = null;
    Check(!Penalize("start") && permission == 2 && warnings[42] == 1);
    File.Delete(words);
    permission = null;
    Check(!Penalize("start") && permission == null);
    File.WriteAllText(paths[1], "mod#9999");
    File.WriteAllText(words, "alpha");
    DateTime originalTime = File.GetLastWriteTimeUtc(words);
    Check(!Penalize("other") && permission == null);
    File.WriteAllText(words, "bravo");
    File.SetLastWriteTimeUtc(words, originalTime);
    Check(!Penalize("alpha") && permission == null && warnings[42] == 1);
    File.WriteAllText(words, "bravo\nnext");
    Check(Penalize("NEXT") && warnings[42] == 2);
    permission = null;
    File.WriteAllText(words, "#bravo\n#next");
    Check(!Penalize("bravo", true) && permission == null);
    File.WriteAllText(words, "match");
    Check(Penalize("matched", true) && warnings[42] == 3);
    permission = null;
    Check(!Penalize("matched") && permission == null);
    var terms = Enumerable.Range(0, 80).Select(i => $"token{i:D2}").ToList();
    foreach (var extra in new[] { "ab", "Écho", "x" })
    {
        terms.Add(extra);
        File.WriteAllLines(words, terms);
        foreach (var message in new[] { "", "a", "b", "zAb", "abc", "x", "écho", "unknown", "🚀token79", "Ťoken01", "TOKEN00!", "atoken77", "token" })
        {
            permission = null;
            bool expectedMatch = terms.Any(term => message.Contains(term, StringComparison.OrdinalIgnoreCase));
            Check(Penalize(message, true) == expectedMatch);
            permission = null;
            Check(Penalize(message) == terms.Contains(message, StringComparer.OrdinalIgnoreCase));
        }
    }
    access.Invalidate();
    Check(access.Lookup("test#1234", true) == 0);
}
finally { folder.Delete(true); }
int calls = 0;
_ = new LateTask(() =>
{
    calls++;
    _ = new LateTask(() => calls++, 0);
}, 1);
LateTask.Update(0.5f);
Check(calls == 0);
LateTask.Update(0.5f);
Check(calls == 1 && LateTask.Count == 1);
LateTask.Update(0.1f);
Check(calls == 2 && LateTask.Count == 0);
_ = new LateTask(() => LateTask.Cancel(TaskScope.Room), 0);
_ = new LateTask(() => calls++, 0);
LateTask.Update(0.1f);
Check(calls == 2 && LateTask.Count == 0);
_ = new LateTask(() => throw new InvalidOperationException(), 0);
_ = new LateTask(() => calls++, 0);
LateTask.Update(0.1f);
Check(calls == 3 && Logger.Errors == 1 && LateTask.Count == 0);
var order = new List<int>();
new LateTask(() => order.Add(1), 1);
new LateTask(() => order.Add(2), 0.5f);
new LateTask(() => order.Add(3), 0.5f);
LateTask.Update(float.NaN);
LateTask.Update(-1);
Check(order.Count == 0);
LateTask.Update(1);
Check(order.SequenceEqual(new[] { 2, 3, 1 }));
new LateTask(() => LateTask.Cancel(TaskScope.Room), 0);
new LateTask(() => order.Add(4), 0);
new LateTask(() => order.Add(5), 0, scope: TaskScope.Rehost);
new LateTask(() => order.Add(6), 0, scope: TaskScope.Menu);
LateTask.Update(0);
Check(order.SequenceEqual(new[] { 2, 3, 1, 5, 6 }));
new LateTask(() =>
{
    new LateTask(() => order.Add(7), -1);
    LateTask.Update(0);
}, 0);
LateTask.Update(0);
Check(order.Count == 5);
LateTask.Update(0);
Check(order[^1] == 7 && LateTask.Count == 0);
{
    var delivered = new List<string>();
    bool Send(string text) { delivered.Add(text); return true; }
    Check(!ChatDelivery.Start(_ => throw new IOException(), 0, "fail") && !ChatDelivery.Busy);
    Check(!ChatDelivery.Start(_ => false, 0, "fail") && !ChatDelivery.Busy);
    Check(ChatDelivery.Start(Send, 2.2f, "first", "second", "third"));
    Check(!ChatDelivery.Start(Send, 0, "overlap") && LateTask.Count == 1);
    LateTask.Update(12);
    Check(delivered.SequenceEqual(["first"]) && ChatDelivery.Busy);
    LateTask.Update(2);
    Check(delivered.Count == 1);
    LateTask.Update(0.3f);
    Check(delivered.SequenceEqual(["first", "second"]));
    LateTask.Update(3);
    Check(delivered.SequenceEqual(["first", "second", "third"]) && ChatDelivery.Busy);
    LateTask.Update(3);
    Check(!ChatDelivery.Busy && LateTask.Count == 0);
    Check(ChatDelivery.Start(Send, 1, "old room"));
    new LateTask(() => order.Add(8), 1, scope: TaskScope.Rehost);
    new LateTask(() => order.Add(9), 1, scope: TaskScope.Menu);
    ChatDelivery.LeaveRoom(TaskScope.Menu);
    Check(!ChatDelivery.Busy && LateTask.Count == 1);
    Check(ChatDelivery.Start(Send, 2, "new room"));
    LateTask.Update(1);
    Check(ChatDelivery.Busy && delivered.Count == 3 && order[^1] == 8);
    LateTask.Update(1);
    Check(delivered[^1] == "new room" && delivered.Count == 4);
    LateTask.Update(3);
    Check(ChatDelivery.Start(Send, 1, "cancelled"));
    new LateTask(() => order.Add(9), 1, scope: TaskScope.Rehost);
    ChatDelivery.LeaveRoom(TaskScope.Rehost);
    Check(!ChatDelivery.Busy && LateTask.Count == 0);
    Check(!ChatDelivery.Start(_ =>
    {
        ChatDelivery.LeaveRoom();
        return ChatDelivery.Start(Send, 1, "replacement");
    }, 0, "previous", "stale"));
    Check(ChatDelivery.Busy && LateTask.Count == 1);
    LateTask.Update(1);
    Check(delivered[^1] == "replacement" && delivered.Count == 5);
    ChatDelivery.LeaveRoom();
    Check(ChatDelivery.Start(_ => false, 1, "failed", "cancelled"));
    LateTask.Update(1);
    Check(!ChatDelivery.Busy && LateTask.Count == 0);
}
Console.WriteLine($"{checks} checks passed");

internal static class Logger
{
    internal static int Errors;
    internal static void Warn(string message, string category) { }
    internal static void Exception(Exception error, string category) { }
    internal static void Info(string message, string category) { }
    internal static void Error(string message, string category, bool notify) => Errors++;
}
