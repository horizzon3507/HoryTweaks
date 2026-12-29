using System.Text;

namespace HoryTweaks;

// /player from https://github.com/D1GQ/BetterAmongUs. The result stays in the local chat.
internal static class PlayerCard
{
    internal static string Describe(string target)
    {
        var players = PlayerTarget.Search(target);
        if (players.Count == 0) return Translator.Get("playerMissing", LocalPages.Plain(target));
        var output = new StringBuilder();
        foreach (var data in players)
        {
            if (output.Length > 0) output.Append(target.Length == 0 ? "\n" : "\n\n");
            var client = AmongUsClient.Instance.GetClient(data.ClientId);
            string platform = client?.PlatformData == null ? "?" : Utils.ConvertPlatform(client.PlatformData.Platform);
            // The level stays at its maximum until the player reports one.
            string level = data.PlayerLevel == uint.MaxValue ? "?" : $"{data.PlayerLevel + 1}";
            output.Append("<b>").Append(LocalPages.Plain(data.PlayerName)).Append("</b>  ID").Append(data.PlayerId);
            if (target.Length == 0)
            {
                output.Append("  ").Append(platform).Append("  Lv.").Append(level);
                continue;
            }
            Row("playerColor", Palette.GetColorName(data.DefaultOutfit.ColorId));
            Row("playerLevel", level);
            Row("playerPlatform", platform);
            Row("playerFriendCode", data.FriendCode);
            Row("playerHash", BanManager.GetHashedPuid(data.Puid));
        }
        return output.ToString();

        void Row(string key, string value) => output.Append('\n').Append(Translator.Get(key)).Append(": ")
            .Append(string.IsNullOrWhiteSpace(value) ? "?" : LocalPages.Plain(value));
    }
}
