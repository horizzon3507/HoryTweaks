using AmongUs.AnimationTestScene;
using AmongUs.Data;
using AmongUs.GameOptions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Reflection;

// Only loaded by tools/test-steam.sh in a private, offline Steam test session.
[BepInPlugin("horytweaks.tests.steam", "HT Steam Check", "1.0.0")]
public sealed class SteamCheck : BasePlugin
{
    private static string side = "";
    private static string report = "";
    private static string profile = "";
    private static string alias = "";
    private static int step;
    private static float due;
    private static float nextReport;
    private static string lastScene = "";
    private static bool Host => side == "host";
    private static bool draft;
    private static bool guestTools;
    private static bool studio;
    private static readonly HashSet<string> shots = new();
    private static Type ModType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Single(a => a.GetName().Name == "HT").GetType("HoryTweaks." + name, true)!;

    public override void Load()
    {
        side = Environment.GetEnvironmentVariable("HT_STEAM_CHECK") ?? "";
        if (side is not ("host" or "guest")) return;
        report = Path.Combine(BepInEx.Paths.BepInExRootPath, "result.txt");
        File.WriteAllText(report, $"Running {side}\n");
        var harmony = new Harmony("horytweaks.tests.steam");
        harmony.PatchAll(typeof(Splash));
        draft = Host && Environment.GetEnvironmentVariable("HT_STEAM_ROLES") == "1";
        studio = Host && Environment.GetEnvironmentVariable("HT_STEAM_STUDIO") == "1";
        guestTools = Environment.GetEnvironmentVariable("HT_STEAM_GUEST") == "1";
        AddComponent<SteamCheckDriver>();
        Record("Test hooks ready");
    }

    private static void Record(string line) => File.AppendAllText(report, line + "\n");

    [HarmonyPatch(typeof(SplashManager), nameof(SplashManager.Start))]
    private static class Splash
    {
        private static void Prefix()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            Record("Splash started");
        }
    }

    internal static void Tick()
    {
        if (step < 0) return;
        try
        {
            if (Time.realtimeSinceStartup < due) return;
            due = Time.realtimeSinceStartup + 0.25f;
            Advance();
        }
        catch (Exception ex)
        {
            Record($"FAIL {side} step {step}: {ex.GetBaseException()}");
            step = -1;
        }
    }

    private static void Next(string message, float delay)
    {
        Record(message);
        step++;
        due = Time.realtimeSinceStartup + delay;
    }

    private static void Advance()
    {
        var scene = SceneManager.GetActiveScene().name ?? "";
        if (scene != lastScene || Time.realtimeSinceStartup >= nextReport)
        {
            lastScene = scene;
            nextReport = Time.realtimeSinceStartup + 5;
            Record($"{side} step={step} scene={scene} frame={Time.frameCount} focus={Application.isFocused}");
            if (step >= 2 && AmongUsClient.Instance)
                Record($"Network state={AmongUsClient.Instance.GameState} connected={AmongUsClient.Instance.AmConnected}");
        }
        if (step == 0 && scene != "MainMenu") return;
        var client = AmongUsClient.Instance;
        if (!client) return;
        if (step == 0)
        {
            Next($"MainMenu, Among Us {Application.version}", 10);
            return;
        }
        if (studio)
        {
            Studio(scene);
            return;
        }
        if (step == 1)
        {
            if (!Host && !File.Exists(Path.Combine(BepInEx.Paths.BepInExRootPath, "join.ready"))) return;
            if (client.AmConnected || scene != "MainMenu")
                throw new InvalidOperationException("Unexpected session");
            if (Host)
            {
                var ht = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "HT");
                Record("Host HT " + ht.GetName().Version);
            }
            // Finish the game's offline flow before CoConnect reads ProductUserId.
            EOSManager.Instance.PlayOffline();
            Record("Selected Play Offline");
            GameOptionsManager.Instance.SwitchGameMode(GameModes.Normal);
            client.NetworkMode = NetworkModes.LocalGame;
            if (Host || guestTools)
            {
                // Inspect protocol selection before connecting. No online connection is opened.
                int localVersion = Constants.GetBroadcastVersion();
                try
                {
                    client.NetworkMode = NetworkModes.OnlineGame;
                    RoomKind("Hosting");
                    if (Constants.GetBroadcastVersion() != localVersion)
                        throw new InvalidOperationException("An Evil Tweaks room must use the normal room version");
                    if (!RoomKindAllows(client))
                        throw new InvalidOperationException("An Evil Tweaks room must allow the host tools");
                    RoomKind("Clear");
                    if (RoomKindAllows(client))
                        throw new InvalidOperationException("Room kind survived leaving");
                    Setting("EvilRoom").Value = false;
                    RoomKind("Hosting");
                    if (Constants.GetBroadcastVersion() != localVersion)
                        throw new InvalidOperationException("A normal public room must use the normal room version");
                    if (RoomKindAllows(client))
                        throw new InvalidOperationException("A normal public room must not allow the host tools");
                    RoomKind("Clear");
                    Setting("EvilRoom").Value = true;
                }
                finally { client.NetworkMode = NetworkModes.LocalGame; }
                Record("PASS normal room version, with host tools limited to Evil Tweaks rooms");
            }
            client.MainMenuScene = "MainMenu";
            client.OnlineScene = "OnlineGame";
            if (Host) InnerNetServer.Instance.StartAsServer();
            else client.GameId = InnerNetServer.LocalGameId;
            client.SetEndpoint("127.0.0.1", 22023, false);
            Next("Local endpoint ready", 0.5f);
            return;
        }
        if (client.NetworkMode != NetworkModes.LocalGame)
            throw new InvalidOperationException("Not a local game");
        if (step == 2)
        {
            client.Connect(Host ? MatchMakerModes.HostAndClient : MatchMakerModes.Client, null);
            Next("Connecting", 2);
            return;
        }
        var local = PlayerControl.LocalPlayer;
        if (draft && step == 20)
        {
            EndScreen(scene);
            return;
        }
        if (draft && step >= 4)
        {
            Draft(client);
            return;
        }
        if (step >= 7)
        {
            CheckMatch(client, local);
            return;
        }
        if (client.GameState != InnerNetClient.GameStates.Joined || !local || !local.Data || !LobbyBehaviour.Instance) return;
        if (client.AmHost != Host) throw new InvalidOperationException("Wrong lobby owner");
        if (step == 3)
        {
            Next("Joined local lobby", 3);
            return;
        }
        var peer = client.GetClient(client.HostId)?.Character;
        if (!peer || !peer.Data || PlayerControl.AllPlayerControls.Count < 2) return;
        if (!Host)
        {
            if (step == 4)
            {
                if (peer.Data.PlayerName is not ("HtSmokeA" or "HtSmokeB")) return;
                alias = peer.Data.PlayerName;
                Next("Guest received host alias", 8);
            }
            else if (peer.Data.PlayerName != alias)
                throw new InvalidOperationException("Host alias reverted on guest");
            else if (guestTools && step == 5)
            {
                profile = local.Data.PlayerName;
                SendLocal("/help");
                SendLocal("/player " + alias);
                SendLocal("/history");
                SendLocal("/summary");
                SendLocal("/reload");
                Next("Guest used help, player, history, summary and reload", 3);
            }
            else
            {
                if (guestTools)
                {
                    if (local.Data.PlayerName != profile)
                        throw new InvalidOperationException("Guest profile changed");
                        Record("PASS guest utilities");
                }
                else if (local.Data.PlayerName != "Permitted")
                    throw new InvalidOperationException("Approved public name did not reach the guest");
                Record("PASS guest alias persisted");
                step = 9;
            }
            return;
        }
        if (step == 4)
        {
            profile = DataManager.Player.Customization.Name;
            alias = profile == "HtSmokeA" ? "HtSmokeB" : "HtSmokeA";
            var chat = HudManager.Instance.Chat;
            if (!chat || !chat.freeChatField || !chat.freeChatField.textArea || chat.timeSinceLastMessage < 3f) return;
            chat.freeChatField.textArea.SetText("/name " + alias);
            chat.SendChat();
            Next("Sent /name through ChatController", 2);
            return;
        }
        if (local.Data.PlayerName != alias || client.GetClient(local.OwnerId)?.PlayerName != alias ||
            DataManager.Player.Customization.Name != profile)
            throw new InvalidOperationException("Alias mismatch or profile changed");
        if (step == 5)
        {
            local.SetAppearanceFromSaveData();
            local.SetName(profile);
            local.CheckName(profile);
            Record("Replayed saved appearance and name validation");
            local.Data.UpdateName(profile, client.GetClient(local.OwnerId));
            local.Data.PlayerName = profile;
            Next("Replayed delayed player data writes", 5);
            return;
        }
        if (!local.cosmetics || !local.cosmetics.nameText || !local.cosmetics.nameText.text.Contains(alias))
            throw new InvalidOperationException("Alias missing from the lobby label");
        foreach (var guest in PlayerControl.AllPlayerControls)
        {
            if (!guest || guest.AmOwner || !guest.Data || guest.Data.Disconnected) continue;
            CheckReader(guest, RpcCalls.SendChat, [2, 104, 105], true);
            CheckReader(guest, RpcCalls.SendChat, [4, 97], false);
            CheckReader(guest, RpcCalls.SetScanner, [2, 1], false);
            CheckReader(guest, RpcCalls.CompleteTask, [128], false);
            if (!guestTools)
            {
                string original = guest.Data.PlayerName;
                byte[] request = System.Text.Encoding.UTF8.GetBytes("/cmd name Permitted");
                CheckReader(guest, RpcCalls.SendChat, [(byte)request.Length, ..request], true);
                if (guest.Data.PlayerName != original)
                    throw new InvalidOperationException("Unauthorized guest rename");
                SetOption("SlashNameCmd", 0);
                try { CheckReader(guest, RpcCalls.SendChat, [(byte)request.Length, ..request], true); }
                finally { SetOption("SlashNameCmd", 4); }
                if (guest.Data.PlayerName != "Permitted")
                    throw new InvalidOperationException("Authorized guest rename failed");
                Record("PASS /cmd name denied and allowed by host permissions");
            }
            Next("PASS host alias, profile, lobby label and RPC checks", 1);
            return;
        }
    }

    private static void SendLocal(string message)
    {
        var chat = HudManager.Instance.Chat;
        chat.freeChatField.textArea.SetText(message);
        chat.SendChat();
        if (!string.IsNullOrEmpty(chat.freeChatField.textArea.text))
            throw new InvalidOperationException("Guest input left uncleared");
    }

    private static bool Shot(string name)
    {
        string root = BepInEx.Paths.BepInExRootPath;
        if (!shots.Contains(name))
        {
            shots.Add(name);
            Record("SHOT " + name);
        }
        return File.Exists(Path.Combine(root, name + ".done"));
    }

    private static void Studio(string scene)
    {
        if (step == 1)
        {
            EOSManager.Instance.PlayOffline();
            SceneChanger.ChangeScene("AnimationTestScene");
            Next("Opening animation scene", 3);
            return;
        }
        if (step == 23 && scene == "MainMenu")
        {
            Record("PASS studio");
            step = -1;
            return;
        }
        if (scene != "AnimationTestScene") return;
        var test = UnityEngine.Object.FindObjectOfType<AnimationTestScene>();
        if (!test || !test.currentTab) return;
        string[] names = ["Player", "Kill", "Eject", "Meeting", "Pets"];
        if (step == 22)
        {
            test.ChangePage(test.tabs.First(t => t.name == "Exit"));
            Next("Returning without confirmation", 2);
            return;
        }
        if (step > 22) return;
        string name = names[(step - 2) / 4];
        var tab = test.tabs.First(t => t.name == name);
        var page = tab.Page.transform;
        var native = page.Find(name == "Player" ? "Animations" : name == "Pets" ? "Page" : "Buttons").gameObject;
        void Press(string id)
        {
            var button = page.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == id);
            button.onClick.Invoke();
        }
        switch ((step - 2) % 4)
        {
            case 0:
                Setting("EssentialBadge").Value = true;
                test.ChangePage(tab);
                Next($"Opening {name}", 1);
                break;
            case 1:
                if (!native.activeSelf) throw new InvalidOperationException("Missing native content");
                Press("HT.ToggleStudio");
                if (native.activeSelf) throw new InvalidOperationException("Studio did not replace content");
                if (name == "Pets") Press("HT.Cell1");
                if (name == "Meeting" && page.GetComponentsInChildren<UnityEngine.UI.Button>().Count(b => b.name.StartsWith("HT.Tab")) != 1)
                    throw new InvalidOperationException("Meeting must only offer colors");
                if (name is "Kill" or "Meeting") Press("HT.Style");
                Next($"{name} Studio active", 1);
                break;
            case 2:
                if (!Shot(name.ToLowerInvariant())) return;
                if (name == "Kill")
                {
                    for (int i = 0; i < 10; i++) Press(">");
                }
                if (name == "Eject") Press("HT.Sound");
                Press("HT.Export");
                Next($"Exporting {name}", 1);
                break;
            default:
                var status = page.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Select(t => t.text)
                    .FirstOrDefault(t => t != null && (t.StartsWith("Saved:") || t.StartsWith("Could not save:") || t == "REC"));
                if (!test.canvas.enabled || status == "REC") return;
                if (status == null && AccessTools.Field(ModType("AnimationStudio"), "saving").GetValue(null) != null) return;
                Record($"{name}: {status ?? "no export"}");
                if (status == null || !status.StartsWith("Saved:")) throw new InvalidOperationException("Export failed");
                if (Time.captureFramerate != 0) throw new InvalidOperationException("Capture clock leaked");
                Press("HT.ToggleStudio");
                if (!native.activeSelf) throw new InvalidOperationException("Native content not restored");
                Next($"Restored {name}", 0.5f);
                break;
        }
    }

    private static System.Reflection.FieldInfo VentField => AccessTools.Field(ModType("EvilSelection"), "Vent");
    private static void VentMode(bool on) => VentField.SetValue(null, on);
    private static PlayerControl victim;
    private static Vector2 origin;
    private static float endBy;

    private static void Click(string name)
    {
        var button = UnityEngine.Object.FindObjectsOfType<PassiveButton>().FirstOrDefault(b => b.name == name)
            ?? throw new InvalidOperationException("Missing button " + name);
        button.OnClick.Invoke();
    }

    private static void Draft(AmongUsClient client)
    {
        if (!client.AmHost || client.allClients.Count != 1)
            throw new InvalidOperationException("Draft requires a solo local host");
        var hud = HudManager.Instance;
        var local = PlayerControl.LocalPlayer;
        if (step == 4)
        {
            hud.GameMenu.Open();
            Next("Opened options", 1);
            return;
        }
        if (step == 5)
        {
            Click("HT.OpenTweaks");
            Next("Opened Tweaks", 1);
            return;
        }
        if (step == 6)
        {
            if (!Shot("tweaks")) return;
            if (!shots.Contains("evil"))
            {
                var hat = HatManager.Instance.allHats.First(h => !h.Free);
                Click("Unlock Everything");
                if (!hat.Free) throw new InvalidOperationException("Unlock Everything did nothing");
                Click("Unlock Everything");
                if (hat.Free) throw new InvalidOperationException("Unlock Everything left items free");
            }
            if (!shots.Contains("evil")) Click("Evil Tweaks");
            if (!Shot("evil")) return;
            Click("Vent Mode");
            if ((bool)VentField.GetValue(null))
                throw new InvalidOperationException("A plain click turned Vent Mode on in the lobby");
            VentMode(true);
            Click("HT.EvilPower");
            if (Setting("EvilRoom").Value || (bool)VentField.GetValue(null))
                throw new InvalidOperationException("Master off did not clear the selection");
            Click("HT.EvilPower");
            // Ctrl cannot be held from here, so choose it directly.
            VentMode(true);
            Next("A plain lobby click left Vent Mode off; chose it for the match", 0.5f);
            return;
        }
        if (step == 7)
        {
            hud.GameMenu.Close();
            if (!Shot("notice")) return;
            for (int i = 0; i < 8; ++i)
            {
                var bot = UnityEngine.Object.Instantiate(client.PlayerPrefab);
                bot.PlayerId = (byte)GameData.Instance.GetAvailableId();
                var data = GameData.Instance.AddDummy(bot);
                client.Spawn(data);
                client.Spawn(bot);
                bot.isDummy = true;
                var outfit = data.DefaultOutfit;
                outfit.PlayerName = "Test" + i;
                outfit.ColorId = bot.PlayerId % 18;
                (outfit.HatId, outfit.SkinId, outfit.VisorId) = (HatData.EmptyId, SkinData.EmptyId, VisorData.EmptyId);
                (outfit.PetId, outfit.NamePlateId) = (PetData.EmptyId, NamePlateData.EmptyId);
                bot.SetName(outfit.PlayerName);
                bot.SetColor(outfit.ColorId);
                bot.SetLevel(10);
            }
            Next("Created eight local dummies", 3);
            return;
        }
        if (step == 8)
        {
            SetToggle("NoGameEnd", true);
            // An impostor draw leaves the most state behind before the later role changes.
            AccessTools.Method(ModType("EvilTweaks"), "SetClass").Invoke(null, [(ushort)RoleTypes.Phantom]);
            var before = PlayerControl.AllPlayerControls.ToArray().Select(p => p.Data.DefaultOutfit.ColorId).ToArray();
            AccessTools.Method(ModType("EvilTweaks"), "SetPaint").Invoke(null, [(byte)2]);
            if (!before.SequenceEqual(PlayerControl.AllPlayerControls.ToArray().Select(p => p.Data.DefaultOutfit.ColorId)))
                throw new InvalidOperationException("Paint changed a lobby color");
            GameStartManager.Instance.ReallyBegin(false);
            Next("Started a nine-player match", 5);
            return;
        }
        if (client.GameState != InnerNetClient.GameStates.Started ||
            AccessTools.Field(ModType("OnGameStartPatch"), "PastStartScreen").GetValue(null) is not true) return;
        if (step == 9)
        {
            if (PlayerControl.AllPlayerControls.ToArray().Any(p => p.Data.DefaultOutfit.ColorId != 2))
                throw new InvalidOperationException("Paint missing at match start");
            Record("PASS paint only after intro");
            var drawn = local.Data.Role;
            if (drawn.Role != RoleTypes.Phantom) throw new InvalidOperationException($"Choose Class dealt {drawn.Role}");
            bool natural = !drawn.IsImpostor && !drawn.CanVent;
            Record($"Host drew {local.Data.RoleType}, vent button visible={hud.ImpostorVentButton.isActiveAndEnabled}");
            if (natural && !hud.ImpostorVentButton.isActiveAndEnabled)
                throw new InvalidOperationException("Drawn crew role has no vent button");
            // The offline test session leaves an invisible info box holding controller focus.
            foreach (var box in UnityEngine.Object.FindObjectsOfType<InfoTextBox>())
                box.Close();
            ControllerManager.Instance.CloseOverlayMenu("InfoTextBox");
            RoleManager.Instance.SetRole(local, RoleTypes.Crewmate);
            hud.SetHudActive(local, local.Data.Role, true);
            Next("PASS match started after intro", 3);
            return;
        }
        var vent = ShipStatus.Instance.AllVents[0];
        var button = hud.ImpostorVentButton;
        if (step == 10)
        {
            if (local.Data.Role.IsImpostor || local.Data.Role.CanVent)
                throw new InvalidOperationException($"Host is not a plain crewmate: {local.Data.RoleType}, {local.Data.Role.Role}, CanVent={local.Data.Role.CanVent}");
            local.NetTransform.SnapTo((Vector2)vent.transform.position + new Vector2(0.2f, 0.2f));
            Next("Moved the crewmate host to a vent", 2);
            return;
        }
        if (step == 11)
        {
            if (!button.isActiveAndEnabled || !button.currentTarget)
                throw new InvalidOperationException($"No vent button: active={button.isActiveAndEnabled} target={button.currentTarget}");
            if (!Shot("vent")) return;
            button.DoClick();
            Next("Clicked the vent button", 2);
            return;
        }
        if (step == 12)
        {
            if (!local.inVent) throw new InvalidOperationException("Crewmate host did not enter the vent");
            if (!Shot("invent")) return;
            // Turning Vent Mode off inside a vent must not trap the host.
            VentMode(false);
            button.DoClick();
            Next("Left the vent with Vent Mode turned off", 3);
            return;
        }
        if (step == 13)
        {
            if (local.inVent || local.Data.Role.CanVent)
                throw new InvalidOperationException("Host is still in the vent or kept the role flag");
            local.NetTransform.SnapTo((Vector2)vent.transform.position + new Vector2(0.2f, 0.2f));
            Next("Back beside the vent", 2);
            return;
        }
        if (step == 14)
        {
            vent.CanUse(local.Data, out bool canUse, out bool couldUse);
            if (canUse || couldUse) throw new InvalidOperationException("Crewmate can still vent with Vent Mode off");
            RoleManager.Instance.SetRole(local, RoleTypes.Scientist);
            hud.SetHudActive(local, local.Data.Role, true);
            var field = AccessTools.Field(ModType("EvilSelection"), "Kill");
            field.SetValue(null, Enum.Parse(field.FieldType, "Cleaner"));
            origin = local.GetTruePosition();
            victim = PlayerControl.AllPlayerControls.ToArray().First(p => p.isDummy && !p.Data.IsDead);
            // A shield has to stop the first try and be spent by it.
            victim.ProtectPlayer(victim, 2);
            if (victim.protectedByGuardianId < 0) throw new InvalidOperationException("No shield to test");
            AccessTools.Method(ModType("EvilKill"), "Kill").Invoke(null, [local, victim]);
            if (victim.Data.IsDead || victim.protectedByGuardianId >= 0)
                throw new InvalidOperationException($"Shield: dead={victim.Data.IsDead} guardian={victim.protectedByGuardianId}");
            victim.NetTransform.SnapTo((Vector2)local.transform.position + Vector2.right * 0.25f);
            Next("Crewmate entered and exited; testing Scientist with Cleaner", 2);
            return;
        }
        if (step == 15)
        {
            var role = local.Data.Role;
            var closest = (PlayerControl)AccessTools.Method(ModType("EvilKill"), "Closest").Invoke(null, [local]);
            Record($"Crew can move={local.CanMove} from={local.GetTruePosition()} to={victim.GetTruePosition()} closest={closest?.PlayerId} victim={victim.PlayerId}");
            if (role.Role != RoleTypes.Scientist || role.IsImpostor || role.CanVent || role.CanUseKillButton ||
                !hud.AbilityButton.isActiveAndEnabled || !hud.KillButton.isActiveAndEnabled || hud.KillButton.currentTarget != victim)
                throw new InvalidOperationException($"Scientist: {role.Role}, vent={role.CanVent}, kill={role.CanUseKillButton}, ability={hud.AbilityButton.isActiveAndEnabled}, button={hud.KillButton.isActiveAndEnabled}, target={hud.KillButton.currentTarget?.PlayerId}");
            hud.KillButton.DoClick();
            Next("Scientist used Cleaner", 3);
            return;
        }
        if (step is 16 or 18)
        {
            bool body = UnityEngine.Object.FindObjectsOfType<DeadBody>().Any(b => b.ParentId == victim.PlayerId);
            if (!client.AmConnected || !victim.Data.IsDead || Vector2.Distance(origin, local.GetTruePosition()) > 2f || body ||
                !local.CanMove || local.isKilling || local.killTimer > 0f || hud.KillButton.isCoolingDown || local.Data.Role.CanVent)
                throw new InvalidOperationException($"Crew kill: dead={victim.Data.IsDead}, body={body}, position={local.GetTruePosition()}, move={local.CanMove}, killing={local.isKilling}, cd={local.killTimer}, cooling={hud.KillButton.isCoolingDown}, role={local.Data.Role.Role}, vent={local.Data.Role.CanVent}, button={hud.KillButton.isActiveAndEnabled}");
            if (step == 16)
            {
                victim = PlayerControl.AllPlayerControls.ToArray().First(p => p.isDummy && !p.Data.IsDead);
                victim.NetTransform.SnapTo((Vector2)local.transform.position + Vector2.right * 0.25f);
                Next("First kill left the host free; aiming again", 1);
                return;
            }
            VentMode(true);
            RoleManager.Instance.SetRole(local, RoleTypes.Impostor);
            hud.SetHudActive(local, local.Data.Role, true);
            local.SetKillTimer(12f);
            Next("PASS two crew kills in bounds without cooldown; testing impostor", 2);
            return;
        }
        if (step == 17)
        {
            if (hud.KillButton.currentTarget != victim) throw new InvalidOperationException($"No second target: {hud.KillButton.currentTarget?.PlayerId} wanted {victim.PlayerId} at {victim.GetTruePosition()} vent={victim.inVent}/{victim.walkingToVent} ladder={victim.onLadder} plat={victim.inMovingPlat} dead={victim.Data.IsDead} from {local.GetTruePosition()} move={local.CanMove} killing={local.isKilling} near={string.Join(",", PlayerControl.AllPlayerControls.ToArray().Where(p => Vector2.Distance(p.GetTruePosition(), local.GetTruePosition()) < 2).Select(p => p.PlayerId))}");
            hud.KillButton.DoClick();
            Next("Second kill", 3);
            return;
        }
        if (!local.Data.Role.IsImpostor || !local.Data.Role.CanVent || local.killTimer <= 0f)
            throw new InvalidOperationException("Impostor lost native vent or cooldown");
        AccessTools.Field(ModType("NormalGameEndChecker"), "LastWinReason").SetValue(null, "");
        GameManager.Instance.RpcEndGame(GameOverReason.ImpostorsByKill, false);
        endBy = Time.realtimeSinceStartup + 25;
        Next("PASS native impostor cooldown and vent retained; ending the match", 4);
    }

    private static void EndScreen(string scene)
    {
        if (scene != "EndGame")
        {
            if (Time.realtimeSinceStartup > endBy) throw new InvalidOperationException("Expected the end screen, got " + scene);
            return;
        }
        var list = GameObject.Find("HT.MatchResults") ?? throw new InvalidOperationException("Missing the results list");
        if (!Shot("summary")) return;
        foreach (var role in RoleManager.Instance.AllRoles)
            Record($"ICON {role.Role} color={(role.RoleIconColor ? role.RoleIconColor.name : "-")} white={(role.RoleIconWhite ? role.RoleIconWhite.name : "-")}");
        int icons = list.GetComponentsInChildren<SpriteRenderer>().Count(r => r.name == "Role");
        if (icons != 9) throw new InvalidOperationException($"Expected nine players, got {icons}");
        Record("PASS Vent, Kill and results");
        step = -1;
    }

    private static void CheckMatch(AmongUsClient client, PlayerControl local)
    {
        if (!client.AmConnected || client.AmHost != Host) throw new InvalidOperationException("Lost lobby connection");
        if (step >= 30)
        {
            Peer(client, local);
            return;
        }
        if (step == 7)
        {
            if (!File.Exists(Path.Combine(BepInEx.Paths.BepInExRootPath, "start.ready"))) return;
            // The normal win condition fires immediately with only two players.
            SetToggle("NoGameEnd", true);
            Next("Enabled No Game End in disposable host configuration", 1);
            return;
        }
        if (step == 8)
        {
            GameStartManager.Instance.ReallyBegin(false);
            Next("Started local countdown", 5);
            return;
        }
        if (client.GameState != InnerNetClient.GameStates.Started || !local || !local.Data ||
            !local.Data.Role || !ShipStatus.Instance) return;
        if (Host)
        {
            if (AccessTools.Field(ModType("OnGameStartPatch"), "PastStartScreen").GetValue(null) is not true) return;
            CheckLabels(local);
            Record("PASS match host label visibility");
        }
        else
        {
            if (!File.Exists(Path.Combine(BepInEx.Paths.BepInExRootPath, "host.checked"))) return;
            var host = client.GetClient(client.HostId)?.Character;
            if (!host || !host.Data || host.Data.IsDead || host.cosmetics.nameText.text.Contains("<size=90%>"))
                throw new InvalidOperationException("Unexpected host label or state at guest");
            Record("PASS match guest joined without spectator label");
        }
        step = 30;
    }

    // Evil Tweaks against a second client that has no mod.
    private static void Peer(AmongUsClient client, PlayerControl local)
    {
        var all = PlayerControl.AllPlayerControls.ToArray();
        if (!Host)
        {
            if (!local.Data.IsDead) return;
            if (all.Any(p => p.Data.DefaultOutfit.ColorId != 2)) throw new InvalidOperationException("Guest missed the group color");
            Record("PASS peer guest saw the colors and its death");
            step = -1;
            return;
        }
        var guest = all.First(p => !p.AmOwner);
        if (step == 30)
        {
            if (!File.Exists(Path.Combine(BepInEx.Paths.BepInExRootPath, "evil.ready"))) return;
            foreach (var box in UnityEngine.Object.FindObjectsOfType<InfoTextBox>())
                box.Close();
            ControllerManager.Instance.CloseOverlayMenu("InfoTextBox");
            RoleManager.Instance.SetRole(local, RoleTypes.Crewmate);
            AccessTools.Method(ModType("EvilTweaks"), "SetPaint").Invoke(null, [(byte)2]);
            AccessTools.Method(ModType("EvilTweaks"), "Paint").Invoke(null, [false]);
            var field = AccessTools.Field(ModType("EvilSelection"), "Kill");
            field.SetValue(null, Enum.Parse(field.FieldType, "Cleaner"));
            local.NetTransform.RpcSnapTo((Vector2)guest.transform.position + Vector2.right * 0.25f);
            Next("Painted both players", 2);
            return;
        }
        if (step == 31)
        {
            if (HudManager.Instance.KillButton.currentTarget != guest) throw new InvalidOperationException($"Guest is not a target: move={local.CanMove} from={local.GetTruePosition()} to={guest.GetTruePosition()} role={local.Data.RoleType} dead={guest.Data.IsDead}");
            HudManager.Instance.KillButton.DoClick();
            Next("Crew host used Cleaner on the guest", 4);
            return;
        }
        bool body = UnityEngine.Object.FindObjectsOfType<DeadBody>().Any(b => b.ParentId == guest.PlayerId);
        if (!guest.Data.IsDead || !body || !local.CanMove || client.allClients.Count != 2)
            throw new InvalidOperationException($"Peer kill: dead={guest.Data.IsDead} body={body} move={local.CanMove} clients={client.allClients.Count}");
        Record("PASS peer host killed as crew and stayed in the room");
        step = -1;
    }

    private static ConfigEntry<bool> Setting(string name) =>
        (ConfigEntry<bool>)ModType("Main").GetProperty(name)!.GetValue(null)!;

    private static void RoomKind(string method) =>
        AccessTools.Method(ModType("HostRoomKind"), method).Invoke(null, null);

    private static bool RoomKindAllows(InnerNetClient client) =>
        (bool)AccessTools.Method(ModType("HostRoomKind"), "Allows").Invoke(null, [client])!;

    private static void SetToggle(string name, bool enabled) => SetOption(name, enabled ? 1 : 0);

    private static void SetOption(string name, int value)
    {
        var option = ModType("Options").GetField(name)!.GetValue(null)!;
        AccessTools.Method(option.GetType(), "SetValue", [typeof(int)]).Invoke(option, [value]);
    }

    private static void CheckLabels(PlayerControl local)
    {
        if (local.Data.IsDead) throw new InvalidOperationException("Expected a living host");
        var patch = ModType("MeetingHudStartPatch");
        var refresh = AccessTools.Method(patch, "RefreshNames");
        foreach (var peer in PlayerControl.AllPlayerControls)
        {
            if (!peer || peer.AmOwner || peer.isDummy || !peer.Data || !peer.Data.Role) continue;
            var label = peer.cosmetics.nameText;
            string before = label.text;
            refresh.Invoke(null, null);
            if (label.text != before || before.Contains("<size=90%>"))
                throw new InvalidOperationException("Spectator label visible while alive");
            // Exercise the spectator transition within one frame, without a death RPC.
            try
            {
                local.Data.IsDead = true;
                refresh.Invoke(null, null);
                if (!label.text.Contains("<size=90%>"))
                    throw new InvalidOperationException("Spectator positive control failed");
            }
            finally
            {
                local.Data.IsDead = false;
                AccessTools.Method(patch, "CheckVisibility").Invoke(null, null);
            }
            if (label.text != peer.Data.PlayerName)
                throw new InvalidOperationException("Stale spectator label");
            return;
        }
        throw new InvalidOperationException("No guest in match");
    }

    // Exercise the actual HT prefix with a real Hazel reader. No malformed traffic leaves this process.
    private static void CheckReader(PlayerControl guest, RpcCalls call, byte[] bytes, bool expected)
    {
        var prefix = AccessTools.Method(ModType("RPCHandlerPatch"), "Prefix");
        var reader = MessageReader.Get(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>(bytes));
        try
        {
            int position = reader.Position;
            var result = prefix.Invoke(null, new object[] { guest, (byte)call, reader });
            if (result is not bool allow || allow != expected || reader.Position != position)
                throw new InvalidOperationException($"RPC check failed for {call}");
        }
        finally { reader.Recycle(); }
    }
}

// Keep reporting scene changes even when the game's mod stamp is inactive.
public sealed class SteamCheckDriver : MonoBehaviour
{
    private void Update() => SteamCheck.Tick();
}
