using AmongUs.Data;
using Assets.InnerNet;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace HoryTweaks;

// Keep this version's changelog on top of the News list, with or without a connection.
[HarmonyPatch]
internal static class AnnouncementPatches
{
    private static string loaded;
    private static Changelog changelog;

    // The game stores the newest official number before it calls these methods, so the save never keeps ours there.
    [HarmonyPatch(typeof(AnnouncementPopUp), nameof(AnnouncementPopUp.CreateAnnouncementList)), HarmonyPrefix]
    private static void BeforeList() => Insert();

    [HarmonyPatch(typeof(NewsCountButton), nameof(NewsCountButton.UpdateCountText)), HarmonyPrefix]
    private static void BeforeCount() => Insert();

    [HarmonyPatch(typeof(AnnouncementPopUp), nameof(AnnouncementPopUp.Show)), HarmonyPrefix]
    private static void Opening() => Insert();

    // The game only builds the list after a successful download. Without one, show what is already here.
    [HarmonyPatch(typeof(AnnouncementPopUp), nameof(AnnouncementPopUp.Show)), HarmonyPostfix]
    private static void Opened(AnnouncementPopUp __instance)
    {
        if (__instance.visibleAnnouncements is { Count: 0 }) __instance.CreateAnnouncementList();
    }

    private static void Insert()
    {
        var saved = DataManager.Player?.Announcements;
        var news = saved?.AllAnnouncements;
        if (news == null) return;

        var game = DataManager.Settings.Language.CurrentLanguage;
        string language = Changelog.PickLanguage(Translator._currentLang, game.ToString());
        if (loaded != language)
        {
            changelog = Changelog.Load(language);
            loaded = language;
        }
        if (news.Count > 0 && news[0].Number == changelog.Number && news[0].Text == changelog.Text) return;

        var entries = new List<Announcement>
        {
            new()
            {
                Id = "HoryTweaks",
                Number = changelog.Number,
                Language = (uint)game,
                Title = changelog.Title,
                ShortTitle = changelog.Title,
                SubTitle = changelog.Subtitle,
                Text = changelog.Text,
                Date = changelog.Date
            }
        };
        for (int i = 0; i < news.Count; i++)
            if (news[i].Number < Changelog.FirstNumber) entries.Add(news[i]);
        // Adding to the game's list directly corrupts it: the interop layer passes this struct with its object header.
        saved.SetAnnouncements(new Il2CppReferenceArray<Announcement>(entries.ToArray()));

        // Unread news are counted as all minus read, so entries of older versions would hide new ones.
        var read = saved.AnnouncementsRead;
        for (int i = read.Count - 1; i >= 0; i--)
            if (read[i] >= Changelog.FirstNumber && read[i] != changelog.Number) read.RemoveAt(i);
    }
}
