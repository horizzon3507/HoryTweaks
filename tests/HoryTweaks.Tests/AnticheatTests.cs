using HoryTweaks;
using System.Text;

internal static class AnticheatTests
{
    internal static void Run(Action<bool, string> check)
    {
        byte[] chat = [1, 97, 1, 98, 10, 0, 0, 0];
        foreach (byte id in new byte[] { 101, 119 })
        {
            check(new RpcPayload(chat).Signature(id, 1) != null, "full custom chat");
            for (int i = 0; i < chat.Length; i++)
                check(new RpcPayload(chat.AsSpan(0, i)).Signature(id, 1) == null, "truncated custom chat");
            check(new RpcPayload([.. chat, 0]).Signature(id, 1) == null, "custom chat with trailing bytes");
            check(new RpcPayload([0, 0, 0, 0, 0, 0]).Signature(id, 1) == null, "two empty strings");
        }
        check(new RpcPayload([7]).Signature(85, 7) != null, "one-byte signature");
        check(new RpcPayload([7, 1]).Signature(85, 7) == null, "different mod sharing an ID");
        check(new RpcPayload([0, 7, 1, 65, 0]).Signature(201, 7) != null, "custom chat sender");
        check(new RpcPayload([0, 7, 1, 65, 0]).Signature(201, 6) == null, "mismatched sender");
        check(new RpcPayload([0, 7, 1, 65]).Signature(202, 7) != null, "custom handshake");
        check(new RpcPayload([0, 7, 1, 65, 0]).Signature(202, 7) == null, "handshake trailing data");
        check(new RpcPayload([0]).Signature(250, 2) == null, "nonempty signature");
        check(new RpcPayload([]).Signature(164, 255) == null, "placeholder player");
        check(new RpcPayload([255, 255, 255, 255, 15]).Number(out uint n) && n == uint.MaxValue, "max packed value");
        foreach (byte[] invalid in new byte[][] { [], [128], [128, 0], [1, 2], [255, 255, 255, 255, 16], [255, 255, 255, 255, 255, 0] })
            check(!new RpcPayload(invalid).Number(out _), "invalid packed value");
        check(new RpcPayload([129, 1, 1]).Target(true), "net ID plus flag");
        check(!new RpcPayload([1, 2]).Target(true) && !new RpcPayload([1, 0]).Target(false), "invalid target shape");
        check(!new RpcPayload([0]).Target(false), "null target");
        foreach (byte[] invalid in new byte[][] { [], [3, 65], [1, 0], [1, 255], [0, 1], [128, 0], [3, 237, 160, 128] })
            check(!new RpcPayload(invalid).Text(120, out _), "invalid UTF-8 or length");
        var unicode = new string('中', 120);
        byte[] encoded = [232, 2, .. Encoding.UTF8.GetBytes(unicode)];
        check(new RpcPayload(encoded).Text(120, out string decoded) && decoded == unicode, "120 UTF-16 units");
        check(!new RpcPayload(encoded).Text(119, out _), "chat length limit");
        var random = new Random(250);
        for (int i = 0; i < 2000; i++)
        {
            byte[] bytes = new byte[random.Next(64)];
            random.NextBytes(bytes);
            byte[] original = (byte[])bytes.Clone();
            new RpcPayload(bytes).Text(120, out _);
            new RpcPayload(bytes).Number(out _);
            foreach (byte id in new byte[] { 85, 101, 119, 164, 201, 202, 250 })
                new RpcPayload(bytes).Signature(id, 3);
            check(bytes.AsSpan().SequenceEqual(original), "reader input unchanged");
        }

        var rate = new ChatRate();
        for (int i = 0; i < 5; i++) check(rate.Allow(7, i), "short burst");
        check(!rate.Allow(7, 1999) && rate.Allow(8, 1999), "isolate sender");
        check(rate.Allow(7, 2000), "window reset");
        rate.Forget(7);
        for (int i = 0; i < 5; i++) check(rate.Allow(7, 2001), "reused client");
        rate.Clear();
        check(rate.Allow(7, 2001), "new lobby");

        var names = new LobbyNames();
        check(names.Set(1, 10, "Hory") && names.Get(1, 10) == "Hory", "lobby alias");
        check(names.Get(1, 11) == null && names.Get(2, 10) == null, "reused client or net ID");
        check(!names.Set(1, 10, "<red>") && names.Get(1, 10) == "Hory", "invalid rename preserves alias");
        check(names.Set(2, 11, "Hory") && names.Set(1, 10, "João"), "duplicates and second rename");
        names.Forget(1);
        check(names.Get(1, 10) == null && names.Get(2, 11) == "Hory", "one player left");
        names.Clear();
        check(names.Get(2, 11) == null, "new lobby");

        var host = AmongUsClient.Instance;
        var player = new PlayerControl("Profile", 4, 2);
        host.Connection = new(player);
        Utils.IsLobby = true;
        PlayerNamePatches.Rename(player, "Guest");
        check(player.NamesSent.Count == 0, "guest cannot broadcast");
        host.AmHost = true;
        PlayerNamePatches.Rename(player, "Alias");
        PlayerNamePatches.Rename(player, "Alias");
        check(player.NamesSent.SequenceEqual(["Alias"]) && player.Data.PlayerName == "Alias" &&
            host.Connection.PlayerName == "Alias", "sync once");
        string saved = "Profile";
        PlayerNamePatches.KeepAlias(player, ref saved);
        player.SetName(saved);
        check(player.Data.PlayerName == "Alias", "profile repaint");
        saved = "Profile";
        check(!PlayerNamePatches.Sanitize(player, ref saved) && player.NamesSent.Count == 1, "late validation");
        player.Data.Object = player;
        string delayed = "Profile";
        PlayerNamePatches.KeepClientName(player.Data, ref delayed);
        check(delayed == "Alias", "direct client update keeps current alias");
        delayed = "Previous";
        PlayerNamePatches.KeepOutfitName(player.Data, ref delayed);
        check(delayed == "Alias", "delayed coroutine keeps latest alias");
        player.Data.PlayerName = "Profile";
        host.Connection.PlayerName = "Profile";
        PlayerNamePatches.Restore(player.Data);
        check(player.Data.PlayerName == "Alias" && host.Connection.PlayerName == "Alias" && player.Displayed == "Alias" && player.NamesSent.Count == 1,
            "roster update does not echo the rename");
        player.NetId++;
        delayed = "New player";
        PlayerNamePatches.KeepClientName(player.Data, ref delayed);
        check(delayed == "New player", "reused client id does not inherit the old object's alias");
        player.NetId--;
        Utils.IsLobby = false;
        PlayerNamePatches.KeepAlias(player, ref saved);
        check(saved == "Profile", "in-game outfit unaffected");
        PlayerNamePatches.Aliases.Clear();

        Utils.IsLobby = true;
        player.AmOwner = true;
        PlayerNamePatches.Rename(player, "Mine");
        PlayerNamePatches.Aliases.Clear();
        player.NetId++;
        string fresh = "Profile";
        check(!PlayerNamePatches.Sanitize(player, ref fresh) && player.Data.PlayerName == "Mine", "host name survives a new player object");
        PlayerNamePatches.Aliases.Leave();
        fresh = "Profile";
        check(PlayerNamePatches.Sanitize(player, ref fresh), "leaving the room forgets the host name");
        player.AmOwner = false;
        Utils.IsLobby = false;
        host.AmHost = false;
        host.Connection = null;

        var roster = new Dictionary<byte, MatchStats>
        {
            [0] = new(10, "Host", "Crewmate", "", false),
            [1] = new(11, "Ana", "Scientist", "", false),
            [2] = new(12, "Bob", "Engineer", "", false),
            [3] = new(13, "Lu Li", "Phantom", "", true),
            [4] = new(14, "Eve", "Viper", "", true)
        };
        const string claims = "ana é cientista, Bob: Engineer; Lu Li is phantom";
        bool Flagged(MatchStats speaker, params string[] lines)
        {
            var review = new RoleClaims();
            foreach (string line in lines) review.Observe(speaker, roster, line);
            return review.Noteworthy;
        }
        check(Flagged(roster[0], claims), "three distinct special roles");
        check(Flagged(roster[0], "Ana: Scientist", "Bob é engenheiro", "Lu Li: Phantom"), "across lines");
        check(!Flagged(roster[0], "/test, " + claims, "Ana: Scientist", "ANA: Scientist", "Bob: Engineer"), "repeats and command");
        check(!Flagged(roster[0], "Ana: Detective", claims), "wrong first claim");
        check(!Flagged(roster[1], claims), "self claim");
        check(!Flagged(roster[4], claims), "known teammate");
        roster[5] = new(15, "ana", "Tracker", "", false);
        check(!Flagged(roster[0], claims), "ambiguous name");
        roster.Remove(5);
        roster[3].Leave();
        check(!Flagged(roster[0], claims), "disconnected target");
        roster[0].Die();
        check(!Flagged(roster[0], "Ana: Scientist, Bob: Engineer, Eve: Viper"), "dead speaker");
    }
}
