using InnerNet;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// https://github.com/EnhancedNetwork/TownofHost-Enhanced/blob/main/Modules/BanManager.cs
namespace HoryTweaks;

public static class BanManager
{
    public static readonly string DataPath =
#if ANDROID
        Application.persistentDataPath;
#else
        ".";
#endif

    public static string RemoveHtmlTags(this string str) => Regex.Replace(str, "<[^>]*?>", "");
    private static readonly string Folder = Path.Combine(DataPath, "HT-DATA");
    private static readonly string DenyNameListPath = AccessList.ResolvePath(Folder, "Deniednames.txt", "DeniedNames.txt");
    private static readonly string BanListPath = AccessList.ResolvePath(Folder, "Banlist.txt");
    private static readonly string BanWordPath = AccessList.ResolvePath(Folder, "Deniedwords.txt", "DeniedWords.txt");
    public static string VipListPath = AccessList.ResolvePath(Folder, "VIP.txt");
    public static string ModeratorListPath = AccessList.ResolvePath(Folder, "Moderator.txt");
    public static string AdminListPath = AccessList.ResolvePath(Folder, "Admin.txt");
    private static readonly string TemplatePath = AccessList.ResolvePath(Folder, "Templates.txt");
    private static readonly string StartWordsPath = AccessList.ResolvePath(Folder, "Startwords.txt", "StartWords.txt");
    public static Dictionary<string, string> Templates = new(StringComparer.OrdinalIgnoreCase);
    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(Folder);

            CheckFile(DenyNameListPath, "bannameWelcome");
            CheckFile(BanListPath, "banlistWelcome");
            CheckFile(BanWordPath, "banwordWelcome");
            CheckFile(VipListPath, "vipWelcome");
            CheckFile(ModeratorListPath, "moderatorWelcome");
            CheckFile(AdminListPath, "adminWelcome");
            CheckFile(TemplatePath, "templateWelcome");
            CheckFile(StartWordsPath, "startWordsWelcome");

            LoadTemplates();

        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "BanManager");
        }
    }
    public static string GetHashedPuid(this ClientData player)
    {
        if (player == null) return "";
        string puid = player.ProductUserId;
        return GetHashedPuid(puid);
    }
    public static string GetHashedPuid(string puid)
    {
        if (string.IsNullOrEmpty(puid)) return "";

        // get sha-256 hash
        byte[] sha256Bytes = SHA256.HashData(Encoding.UTF8.GetBytes(puid));
        string sha256Hash = Convert.ToHexString(sha256Bytes).ToLowerInvariant();

        // pick front 5 and last 4
        return string.Concat(sha256Hash.AsSpan(0, 5), sha256Hash.AsSpan(sha256Hash.Length - 4));
    }

    public static void AddBanPlayer(ClientData player)
    {
        if (!AmongUsClient.Instance.AmHost || player == null) return;
        string hash = player.GetHashedPuid();
        string code = player.FriendCode;
        if (CheckBanList(code, hash)) return;
        string name = (player.PlayerName ?? "").RemoveHtmlTags().Replace("\r", "").Replace("\n", "");
        if (hash.Length == 0 || hash == "e3b0cb855")
        {
            Logger.Info($"Failed to add player {name}/{code}/{hash} to the BanList", "AddBanPlayer");
            return;
        }
        try
        {
            using var file = File.Open(BanListPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            using var writer = new StreamWriter(file);
            if (file.Length > 0)
            {
                file.Seek(-1, SeekOrigin.End);
                if (file.ReadByte() != '\n') writer.WriteLine();
            }
            writer.WriteLine($"{code},{hash},{name}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(ex, "AddBanPlayer");
            return;
        }
        Logger.SendInGame($"Added {name}/{code}/{hash} to the BanList");
    }

    public static bool CheckBanPlayer(ClientData player)
    {
        // Check file BanList.txt
        if (!AmongUsClient.Instance.AmHost || player == null ||
            !CheckBanList(player.FriendCode, player.GetHashedPuid())) return false;
        AmongUsClient.Instance.KickPlayer(player.Id, true);
        Logger.Info($"{player.PlayerName} was in the BanList and has been banned", "BanListBan");
        return true;
    }
    public static bool CheckBanList(string code, string hashedpuid = "")
    {
        try
        {
            if (!File.Exists(BanListPath))
            {
                Directory.CreateDirectory(Folder);
                using var file = File.Open(BanListPath, FileMode.OpenOrCreate);
            }
            return BanList.Contains(File.ReadLines(BanListPath), code, hashedpuid);
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "CheckBanList");
        }
        return false;
    }
    public static bool IsPlayerInDenyName(ClientData client, string name)
    {
        if (string.IsNullOrEmpty(name) || !AmongUsClient.Instance.AmHost) return false;
        try
        {
            foreach (var code in File.ReadLines(DenyNameListPath))
            {
                if (string.IsNullOrWhiteSpace(code) || code[0] == '#' ||
                    !name.Contains(code, StringComparison.OrdinalIgnoreCase)) continue;
                AmongUsClient.Instance.KickPlayer(client.Id, false);
                string message = $"{name} was kicked because their name was in DenyNameList.txt";
                Logger.Info(message, "Kick");
                Logger.SendInGame(message);
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Exception(ex, "DeniedNames");
        }
        return false;
    }

    internal static bool Moderate(PlayerControl player, string input, ref int? level)
    {
        string normalized = ChatText.Normalize(input).Trim();
        if (normalized.Length == 0) return false;
        if (Options.AutoKickStart.GetBool() && Utils.IsLobby &&
            CheckWords(ref level, StartWordsPath, Options.AutoKickStartStrength.GetBool(), Main.SayStartTimes,
                Options.AutoKickStartTimes.GetInt(), Options.AutoKickStartAsBan.GetBool(), "startWord")) return true;

        return Options.EnableDeniedWords.GetBool() &&
            CheckWords(ref level, BanWordPath, Options.DeniedWordsStrength.GetBool(), Main.SayDeniedWordTimes,
                Options.DeniedWordsToKick.GetInt(), Options.DeniedWordsAsBan.GetBool(), "banWord");

        bool CheckWords(ref int? access, string path, bool partial, Dictionary<int, int> counts, int limit, bool ban, string key)
        {
            var data = player.Data;
            if (!data || !Utils.Access.ShouldPenalize(path, normalized, partial, data.ClientId, data.FriendCode,
                    ref access, counts, limit)) return false;
            string message = Translator.Get(key + (ban ? "Ban" : "Kick"), data.PlayerName, limit);
            AmongUsClient.Instance.KickPlayer(data.ClientId, ban);
            Logger.SendInGame(message);
            Logger.Info(message, key);
            return true;
        }
    }

    [HarmonyPatch(typeof(BanMenu), nameof(BanMenu.Select))]
    class BanMenuSelectPatch
    {
        public static void Postfix(BanMenu __instance, int clientId)
        {
            ClientData recentClient = AmongUsClient.Instance.GetRecentClient(clientId);
            if (recentClient == null) return;

            if (!BanManager.CheckBanList(recentClient?.FriendCode, recentClient?.GetHashedPuid()))
                __instance.BanButton.GetComponent<ButtonRolloverHandler>().SetEnabledColors();
        }
    }

    public static void LoadTemplates()
    {
        Templates.Clear();

        try
        {
            foreach (var line in File.ReadLines(TemplatePath))
            {
                int split = line.IndexOf(':');
                if (split <= 0 || line[0] == '#') continue;
                Templates.TryAdd(line[..split].Trim(), line[(split + 1)..].Trim());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Templates.Clear();
            Logger.Exception(ex, "LoadTemplates");
        }
    }

    private static void CheckFile(string path, string key)
    {
        try
        {
            if (!File.Exists(path))
            {
                Logger.Warn($"Creating a new {Path.GetFileName(path)} file", "BanManager");
                File.WriteAllText(path, Translator.Get(key));
            }
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "BanManager");
        }
    }

    public static string CheckTemplate(string text)
    {
        return text.Replace("{ModVersion}", Main.ModVersion)
            .Replace("{\\n}", Environment.NewLine)
            .Replace("{FirstDeath}", NormalGameEndChecker.firstDeath)
            .Replace("\\n", Environment.NewLine);
    }
}
