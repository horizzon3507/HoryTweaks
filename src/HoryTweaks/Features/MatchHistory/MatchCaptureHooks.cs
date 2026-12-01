using System.Reflection;
using HarmonyLib;

namespace HoryTweaks.Features.MatchHistory;

/// <summary>
/// Additional capture hooks for <see cref="MatchRecorder"/>: chat messages, door state
/// transitions and zipline rides. As with <see cref="MatchRecorderPatch"/>, every hook
/// swallows its own errors so a recorder bug can never break gameplay.
/// </summary>
[HarmonyPatch]
internal static class MatchCaptureHooks
{
    [HarmonyPatch(typeof(ChatController), nameof(ChatController.AddChat))]
    [HarmonyPostfix]
    private static void ChatController_AddChat_Postfix(PlayerControl sourcePlayer, string chatText)
    {
        // The mod's own command output is injected straight into pooled bubbles and never
        // passes through AddChat, so everything seen here is real match chat.
        MatchRecorderPatch.Guard(() => MatchRecorder.RecordChatMessage(sourcePlayer, chatText));
    }
}

/// <summary>
/// Records door state transitions. <see cref="SomeKindaDoor.SetDoorway"/> is abstract on the
/// base class, so every concrete override is patched; redundant repeat notifications of the
/// same state are deduplicated inside <see cref="MatchRecorder.RecordDoorTransition"/>.
/// </summary>
[HarmonyPatch]
internal static class MatchCaptureDoorPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var doorTypes = new[]
        {
            typeof(PlainDoor),
            typeof(AutoOpenDoor),
            typeof(AutoCloseDoor),
            typeof(ManualDoor),
            typeof(MushroomWallDoor)
        };

        var seen = new HashSet<MethodBase>();
        foreach (var doorType in doorTypes)
        {
            var method = AccessTools.Method(doorType, nameof(SomeKindaDoor.SetDoorway), [typeof(bool)]);
            if (method != null && method.DeclaringType != typeof(SomeKindaDoor) && seen.Add(method))
            {
                yield return method;
            }
        }
    }

    [HarmonyPostfix]
    private static void SetDoorway_Postfix(SomeKindaDoor __instance, bool open)
    {
        MatchRecorderPatch.Guard(() =>
        {
            if (__instance == null)
                return;

            int doorId = __instance is OpenableDoor openable ? openable.Id : 0;
            MatchRecorder.RecordDoorTransition(__instance.Pointer, doorId, open, __instance.transform.position);
        });
    }
}

/// <summary>
/// Records zipline rides. The <c>Use(PlayerControl, bool)</c> overload is the replication
/// entry point every client runs when a ride starts. Rides have no networked end signal,
/// so only the start of each ride is recorded.
/// </summary>
[HarmonyPatch]
internal static class MatchCaptureZiplinePatch
{
    [HarmonyPatch(typeof(ZiplineBehaviour))]
    [HarmonyPatch(nameof(ZiplineBehaviour.Use))]
    [HarmonyPatch(MethodType.Normal)]
    [HarmonyPatch([typeof(PlayerControl), typeof(bool)])]
    [HarmonyPostfix]
    private static void ZiplineBehaviour_Use_Postfix(PlayerControl player)
    {
        MatchRecorderPatch.Guard(() => MatchRecorder.RecordZiplineUse(player));
    }
}
