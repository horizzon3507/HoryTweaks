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
        guestTools = Environment.GetEnvironmentVariable("HT_STEAM_GUEST") == "1";
        if (draft) harmony.PatchAll(typeof(DraftCount));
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
                    Registration("Hosting");
                    if (Constants.GetBroadcastVersion() != localVersion)
                        throw new InvalidOperationException("Registered a room without features");
                    foreach (var (feature, set) in new (string, Action<bool>)[]
                        { ("FourImpostors", on => Setting("FourImpostors").Value = on), ("Mario", Mario) })
                    {
                        set(true);
                        Registration("Hosting");
                        if (Constants.GetBroadcastVersion() != localVersion + 25)
                            throw new InvalidOperationException($"Missing host-only registration for {feature}");
                        Registration("Clear");
                        if (Constants.GetBroadcastVersion() != localVersion)
                            throw new InvalidOperationException("Registration survived leaving");
                        set(false);
                    }
                }
                finally { client.NetworkMode = NetworkModes.LocalGame; }
                Record("PASS vanilla version by default, +25 only when hosting with a feature");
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
                    CheckImpostorLimit();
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

    // The vanilla role picker already includes GameData dummies.
    [HarmonyPatch(typeof(IGameOptionsExtensions), nameof(IGameOptionsExtensions.GetAdjustedNumImpostors))]
    private static class DraftCount
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(int playerCount, int __result) =>
            Record($"Role count: {playerCount} candidates, {__result} impostors");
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

    private static System.Reflection.FieldInfo MarioField => AccessTools.Field(ModType("EvilSelection"), "Mario");
    private static void Mario(bool on) => MarioField.SetValue(null, on);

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
            Click("4 Impostors");
            Click("Evil Tweaks");
            Click("Mario Mode");
            if (!Setting("FourImpostors").Value || !(bool)MarioField.GetValue(null))
                throw new InvalidOperationException("Tweaks buttons did not turn the features on");
            Next("Turned on 4 Impostors and Mario through Tweaks", 0.5f);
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
            GameStartManager.Instance.ReallyBegin(false);
            Next("Started nine-player draft", 5);
            return;
        }
        if (client.GameState != InnerNetClient.GameStates.Started ||
            AccessTools.Field(ModType("OnGameStartPatch"), "PastStartScreen").GetValue(null) is not true) return;
        if (step == 9)
        {
            int impostors = 0, crew = 0;
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                if (!player || !player.Data || !player.Data.Role || player.Data.Disconnected || player.Data.IsDead) continue;
                if (player.Data.Role.IsImpostor) impostors++;
                else crew++;
            }
            if (impostors != 4 || crew != 5)
                throw new InvalidOperationException($"Unexpected draft: {impostors} impostors, {crew} crew");
            var drawn = local.Data.Role;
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
            Next("PASS draft with 4 impostors and 5 crewmates after intro", 3);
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
            // Turning Mario off inside a vent must not trap the host.
            Mario(false);
            button.DoClick();
            Next("Left the vent with Mario turned off", 3);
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
        vent.CanUse(local.Data, out bool canUse, out bool couldUse);
        if (canUse || couldUse) throw new InvalidOperationException("Crewmate can still vent with Mario off");
        Record("PASS Mario: crewmate host entered and left a vent; no vent access once off");
        step = -1;
    }

    private static void CheckMatch(AmongUsClient client, PlayerControl local)
    {
        if (!client.AmConnected || client.AmHost != Host) throw new InvalidOperationException("Lost lobby connection");
        if (step == 7)
        {
            if (!File.Exists(Path.Combine(BepInEx.Paths.BepInExRootPath, "start.ready"))) return;
            CheckImpostorLimit();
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
        step = -1;
    }

    private static ConfigEntry<bool> Setting(string name) =>
        (ConfigEntry<bool>)ModType("Main").GetProperty(name)!.GetValue(null)!;

    private static void Registration(string method) =>
        AccessTools.Method(ModType("HostModRegistration"), method).Invoke(null, null);

    private static void SetToggle(string name, bool enabled) => SetOption(name, enabled ? 1 : 0);

    private static void SetOption(string name, int value)
    {
        var option = ModType("Options").GetField(name)!.GetValue(null)!;
        AccessTools.Method(option.GetType(), "SetValue", [typeof(int)]).Invoke(option, [value]);
    }

    private static void CheckImpostorLimit()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        int Count(int players) => IGameOptionsExtensions.GetAdjustedNumImpostors(options, players);
        int[] standard = Enumerable.Range(2, 14).Select(Count).ToArray();
        if (standard.Any(n => n > 3)) throw new InvalidOperationException("Fourth impostor enabled by default");
        var setting = Setting("FourImpostors");
        setting.Value = true;
        var client = AmongUsClient.Instance;
        try
        {
            // Compare synchronous selection logic under each mode, in the isolated network namespace.
            foreach (var mode in new[] { NetworkModes.LocalGame, NetworkModes.OnlineGame, NetworkModes.FreePlay })
            {
                client.NetworkMode = mode;
                for (int n = 2; n <= 15; n++)
                {
                    int result = Count(n);
                    bool four = Host && n >= 9 && mode == NetworkModes.LocalGame;
                    if (result != (four ? 4 : standard[n - 2]))
                        throw new InvalidOperationException($"{mode}: incorrect impostor count {result} for {n} players");
                }
            }
        }
        finally
        {
            client.NetworkMode = NetworkModes.LocalGame;
            setting.Value = false;
        }
        if (!standard.SequenceEqual(Enumerable.Range(2, 14).Select(Count)))
            throw new InvalidOperationException("Changed vanilla settings");
        Record("PASS simulated local, online and FreePlay counts for 2-15 players, toggle on/off");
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
