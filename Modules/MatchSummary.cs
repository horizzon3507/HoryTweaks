using System;
using InnerNet;
using UnityEngine;

namespace HoryTweaks;

[HarmonyPatch]
internal static class MatchSummary
{
    private static readonly Dictionary<byte, MatchStats> Players = new(15);
    private static readonly List<string> Events = new();
    private static readonly List<string> Report = new();
    // The finished match, for the list on the end screen.
    internal static readonly List<MatchStats> Results = new();
    internal static string Place { get; private set; }
    internal static string Outcome { get; private set; }
    private static float start;
    private static string title;
    private static string map;
    private static bool active;
    private static int panelPage;
    private static string Elapsed => LocalPages.Duration((int)(Time.realtimeSinceStartup - start));

    internal static void Clear()
    {
        active = false;
        Players.Clear();
        Utils.StoredRoleText.Clear();
        Events.Clear();
        Report.Clear();
        Results.Clear();
        panelPage = 0;
    }

    internal static void Begin()
    {
        Clear();
        active = true;
        start = Time.realtimeSinceStartup;
        map = ((MapNames)Utils.GetActiveMapId()).ToString();
        foreach (var p in PlayerControl.AllPlayerControls)
        {
            if (!p) continue;
            var data = p.Data;
            if (!data || data.Disconnected || !data.Role) continue;
            byte id = p.PlayerId;
            Utils.StoredRoleText[id] = Utils.GetRoleText(p);
            bool impostor = data.Role.IsImpostor;
            Players[id] = new(data.ClientId, data.PlayerName, data.RoleType.ToString(), data.ColorName.ToString(), impostor)
                { ColorId = data.DefaultOutfit?.ColorId ?? 0 };
            if (!impostor) UpdateTasks(data);
        }
    }

    internal static TaskProgress? UpdateTasks(NetworkedPlayerInfo data)
    {
        if (!data) return null;
        var tasks = data.Tasks;
        if (tasks == null) return null;
        int done = 0;
        foreach (var task in tasks) if (task != null && task.Complete) done++;
        var progress = new TaskProgress(done, tasks.Count);
        if (active && Players.TryGetValue(data.PlayerId, out var row)) row.RecordTasks(data.ClientId, progress);
        return progress;
    }

    internal static int Kills(byte id) => Players.GetValueOrDefault(id)?.Kills ?? 0;

    private static MatchStats Find(NetworkedPlayerInfo data) =>
        data && Players.TryGetValue(data.PlayerId, out var row) && row.Client == data.ClientId ? row : null;

    internal static void CheckClaims(NetworkedPlayerInfo sender, string message)
    {
        if (!active || sender.IsDead || sender.Disconnected || !MeetingVotes.Open(MeetingHud.Instance)
            || !Options.ReviewRoleClaims.GetBool() || Options.Gamemode.GetValue() != 0 || Utils.isHideNSeek) return;
        Find(sender)?.ObserveClaims(Players, message);
    }

    internal static void RecordKill(NetworkedPlayerInfo source, NetworkedPlayerInfo target)
    {
        if (!active || Find(source) is not { } killer || Find(target) is not { } victim || !victim.Die(killer)) return;
        Events.Add($"{Elapsed}  {killer.Name}  †  {victim.Name}");
    }

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Exiled)), HarmonyPrefix]
    private static void Exile(PlayerControl __instance)
    {
        if (active && MeetingHud.Instance == null && !ExileController.Instance && Main.GM.Value && __instance.AmOwner) return;
        if (active && Find(__instance.Data) is { } row && row.Die())
            Events.Add($"{Elapsed}  {row.Name}  ·  {Translator.Get("summaryExile")}");
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft)), HarmonyPrefix]
    private static void Leave(ClientData __0)
    {
        if (!active || __0 == null) return;
        int client = __0.Id;
        var player = __0.Character;
        var data = player ? player.Data : null;
        var row = Find(data);
        if (row == null || row.Client != client) row = Players.Values.FirstOrDefault(p => p.Client == client);
        else if (!row.Impostor) UpdateTasks(data);
        if (row == null || !row.Leave()) return;
        Events.Add($"{Elapsed}  {row.Name}  ·  {Translator.Get("summaryLeft")}");
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd)), HarmonyPrefix]
    private static void Finish(EndGameResult __0)
    {
        if (!active) return;
        foreach (var p in PlayerControl.AllPlayerControls)
            if (p && Players.TryGetValue(p.PlayerId, out var entry) && !entry.Impostor && !entry.Left)
                UpdateTasks(p.Data);
        active = false;
        if (AmongUsClient.Instance.AmHost)
            NormalGameEndChecker.Finish(__0.GameOverReason, Players.Values.Where(p => p.Impostor).Select(p => $"{p.Name} {p.Color}"));
        string outcome = NormalGameEndChecker.Describe(__0.GameOverReason);
        if (AmongUsClient.Instance.AmHost && Options.Gamemode.GetValue() != 0 &&
            !string.IsNullOrWhiteSpace(NormalGameEndChecker.LastWinReason))
            outcome = LocalPages.Plain(NormalGameEndChecker.LastWinReason.Split('\n')[0]);
        (Place, Outcome) = ($"{map}  ·  {Elapsed}", outcome);
        title = $"{Place}  ·  {outcome}";
        Results.AddRange(Players.Values.OrderByDescending(p => p.Impostor).ThenByDescending(p => p.Alive).ThenBy(p => p.Left));
        foreach (var row in Players.Values.OrderByDescending(p => p.Impostor))
        {
            var color = row.Impostor ? "#FF5858" : "#45B5CE";
            var kills = row.Impostor ? $"  †{row.Kills}" : "";
            Report.Add($"<b>{row.Name}</b>  <color={color}>{row.Role}</color>{row.Tasks}{kills}");
        }
        if (AmongUsClient.Instance.AmHost && Options.ReviewRoleClaims.GetBool())
        {
            foreach (var (id, row) in Players)
                if (row.Claims?.Noteworthy == true)
                    Report.Insert(0, "[EACR] " + Translator.Get("roleClaimsNotice", row.Name, id));
        }
        Report.AddRange(Events);
        Events.Clear();
        Players.Clear();
    }

    internal static void ShowPanel()
    {
        if (Report.Count == 0 || !Utils.IsLobby || !HudManager.InstanceExists ||
            !HudManager.Instance.Chat || HudManager.Instance.Chat.IsOpenOrOpening || GameSettingMenu.Instance) return;
        panelPage = panelPage % ((Report.Count + 5) / 6) + 1;
        HudManager.Instance.ShowPopUp(LocalPages.Render(title, Report, panelPage, 6, false));
    }

    internal static string Page(int page) =>
        !Utils.IsLobby || Report.Count == 0 ? Translator.Get("noSummary") :
        LocalPages.Render(title, Report, page, 8, false);

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined)), HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void Announce()
    {
        if (Report.Count == 0) return;
        _ = new LateTask(() =>
        {
            if (Utils.IsLobby && Report.Count > 0 && HudManager.InstanceExists && HudManager.Instance.Chat && PlayerControl.LocalPlayer)
                HudManager.Instance.Chat.AddChat(PlayerControl.LocalPlayer, $"<b>{title}</b>\n/summary  ·  {Translator.Get("summaryDesc")}", false);
        }, 1.5f, "Local match summary");
    }
}
