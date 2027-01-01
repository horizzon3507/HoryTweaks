using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Hazel;

namespace HoryTweaks;

// Choose Class. The draw is held back, traded, and only then sent: a client accepts one living role per match.
[HarmonyPatch]
internal static class EvilRoles
{
    private static List<(PlayerControl Player, RoleTypes Role)> held;
    // Guests told "Viper" about a host who is on the crew. Nothing they see may give that away.
    private static readonly List<int> fooled = new();
    private static bool confirmHidden;

    // Guests were told the host is a Viper, which is what makes them draw viper bodies for its kills.
    internal static bool Disguised { get; private set; }

    internal static bool IsGhost(RoleTypes role) => RoleManager.IsGhostRole(role);

    private static bool Impostor(ushort role) => RoleManager.IsImpostorRole((RoleTypes)role);

    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles)), HarmonyPrefix]
    private static void Hold()
    {
        Disguised = false;
        held = null;
        fooled.Clear();
        if (!EvilTweaks.Applies || EvilSelection.Class == null && EvilSelection.Kill == KillKind.Off && !EvilSelection.FakeVisual) return;
        if (EvilTweaks.PowerBlock is { } reason) Logger.SendInGame(Translator.Get(reason));
        else if (!Main.GM.Value && (EvilSelection.Class != null || EvilSelection.Kill == KillKind.Viper)) held = new();
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole)), HarmonyPrefix]
    private static bool Keep(PlayerControl __instance, ref RoleTypes roleType)
    {
        if (held != null)
        {
            held.Add((__instance, roleType));
            return false;
        }
        // A ghost role picked in Choose Class arrives when the host dies.
        if (__instance.AmOwner && EvilSelection.Class is { } id && IsGhost((RoleTypes)id) && EvilTweaks.Powers &&
            roleType is RoleTypes.CrewmateGhost or RoleTypes.GuardianAngel or RoleTypes.SpiritGuide)
            roleType = (RoleTypes)id;
        return true;
    }

    [HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles)), HarmonyPostfix]
    private static void Deal()
    {
        if (held == null) return;
        var drawn = held;
        held = null;
        var roles = drawn.Select(seat => (ushort)seat.Role).ToArray();
        int host = drawn.FindIndex(seat => seat.Player.AmOwner);
        if (host >= 0 && EvilSelection.Class is { } chosen)
        {
            // A ghost role belongs to a crewmate until death.
            ushort wanted = IsGhost((RoleTypes)chosen) ? (ushort)RoleTypes.Crewmate : chosen;
            RoleTrade.Give(roles, host, wanted, Impostor, new System.Random());
        }
        for (int i = 0; i < roles.Length; i++)
            if (i != host) drawn[i].Player.RpcSetRole((RoleTypes)roles[i]);
        if (host < 0) return;
        var player = drawn[host].Player;
        var own = (RoleTypes)roles[host];
        if (EvilSelection.Kill != KillKind.Viper || Impostor((ushort)own)) player.RpcSetRole(own);
        // Others draw these two abilities from the role they were told, so a disguise would break them.
        else if (own is RoleTypes.Phantom or RoleTypes.Noisemaker)
        {
            player.RpcSetRole(own);
            Logger.SendInGame(Translator.Get("killViperRole", EvilTweaks.RoleName((ushort)own)));
        }
        else Disguise(player, own, drawn.Select(seat => seat.Player).ToArray(), roles);
    }

    // The host keeps its role. Crew guests are told Viper; impostor guests must see the real teammates.
    private static void Disguise(PlayerControl host, RoleTypes own, PlayerControl[] players, ushort[] roles)
    {
        var client = AmongUsClient.Instance;
        host.StartCoroutine(host.CoSetRole(own, false));
        foreach (var peer in client.allClients)
        {
            if (peer.Id == client.ClientId) continue;
            int seat = System.Array.FindIndex(players, player => player.OwnerId == peer.Id);
            var shown = seat >= 0 && Impostor(roles[seat]) ? own : RoleTypes.Viper;
            Tell(host, peer.Id, shown);
            if (shown != own && !Impostor((ushort)own)) fooled.Add(peer.Id);
        }
        Disguised = true;
    }

    private static void Tell(PlayerControl host, int clientId, RoleTypes role)
    {
        var client = AmongUsClient.Instance;
        var writer = client.StartRpcImmediately(host.NetId, (byte)RpcCalls.SetRole, SendOption.Reliable, clientId);
        writer.Write((ushort)role);
        writer.Write(false);
        client.FinishRpcImmediately(writer);
    }

    private static bool LivingLie => fooled.Count > 0 && AmongUsClient.Instance && AmongUsClient.Instance.AmHost &&
        PlayerControl.LocalPlayer && PlayerControl.LocalPlayer.Data && !PlayerControl.LocalPlayer.Data.IsDead;

    // Ejections name roles and count impostors from what each screen believes, so they stay silent meanwhile.
    // The option has to arrive before the vote ends, which is why it changes as the meeting opens.
    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start)), HarmonyPostfix]
    private static void HideConfirm()
    {
        if (!LivingLie || confirmHidden || Main.NormalOptions is not { ConfirmImpostor: true } options) return;
        options.ConfirmImpostor = false;
        confirmHidden = true;
        OptionManager.SyncGameOptions();
    }

    // The exile screen has read the option by the time it starts, so it comes back once that screen is gone.
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update)), HarmonyPostfix]
    private static void AfterExile()
    {
        if (confirmHidden && !MeetingHud.Instance && !ExileController.Instance) ShowConfirm();
    }

    internal static void ShowConfirm()
    {
        if (!confirmHidden) return;
        confirmHidden = false;
        if (Main.NormalOptions is not { } options) return;
        options.ConfirmImpostor = true;
        OptionManager.SyncGameOptions();
    }

    // The end screen sorts winners by role too. A ghost role is the one change a client still accepts,
    // and it puts the host back on the crew. A dead host already got one.
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame)), HarmonyPrefix]
    private static void ComeClean()
    {
        if (!LivingLie) return;
        var host = PlayerControl.LocalPlayer;
        foreach (int id in fooled)
        {
            Tell(host, id, RoleTypes.CrewmateGhost);
            Revive(host.Data, id);
        }
        fooled.Clear();
    }

    // Taking the ghost role marked the host dead on that client. Sending its player data again undoes that.
    private static void Revive(NetworkedPlayerInfo data, int clientId)
    {
        // Official servers own the player data and drop a host that writes it. The role above is enough to pick the winners.
        if (data.OwnerId != -2) return;
        var client = AmongUsClient.Instance;
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(InnerNet.Tags.GameDataTo);
        writer.Write(client.GameId);
        writer.WritePacked(clientId);
        writer.StartMessage(1);
        writer.WritePacked(data.NetId);
        data.Serialize(writer, false);
        writer.EndMessage();
        writer.EndMessage();
        client.connection.Send(writer);
        writer.Recycle();
    }

    [HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start)), HarmonyPostfix]
    private static void EnteredLobby()
    {
        held = null;
        Disguised = false;
        fooled.Clear();
    }
}
