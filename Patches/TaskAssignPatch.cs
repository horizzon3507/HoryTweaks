using AmongUs.GameOptions;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Random = UnityEngine.Random;

namespace HoryTweaks;

//  https://github.com/Gurge44/EndlessHostRoles/blob/main/Patches/TaskAssignPatch.cs

// Works Standard and HNS
[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.AddTasksFromList))]
internal static class AddTasksFromListPatch
{
    public static bool Prefix([HarmonyArgument(0)] ref int start,
        [HarmonyArgument(4)] Il2CppSystem.Collections.Generic.List<NormalPlayerTask> unusedTasks)
    {
        if (!AmongUsClient.Instance.AmHost || !Options.IsLoaded || !Options.OverrideTaskSettings.GetBool() || unusedTasks == null) return true;

        int count = unusedTasks.Count, kept = 0, before = 0;
        for (int i = 0; i < count; i++)
        {
            var task = unusedTasks[i];
            if (!task) continue;
            var type = task.TaskType;
            if (Options.TaskFilters.TryGetValue(type, out var option) && option.GetBool())
            {
                Logger.Msg($"Deleted assigned task: {type}", "AddTask");
                continue;
            }
            if (i < start) before++;
            if (kept != i) unusedTasks[kept] = task;
            kept++;
        }
        if (kept < count) unusedTasks.RemoveRange(kept, count - kept);
        start = before < kept ? before : 0;
        return kept > 0;
    }
}

[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.RpcSetTasks))]
internal static class RpcSetTasksPatch
{
    internal static byte[] GlobalTaskIds;

    public static void Prefix(NetworkedPlayerInfo __instance, [HarmonyArgument(0)] ref Il2CppStructArray<byte> taskTypeIds)
    {
        if (!AmongUsClient.Instance.AmHost || !__instance || __instance.Disconnected) return;
        var pc = __instance.Object;
        if (!pc) return;
        if (Main.GM.Value && pc == PlayerControl.LocalPlayer)
        {
            taskTypeIds = new Il2CppStructArray<byte>(0);
            return;
        }

        if (taskTypeIds == null || !Options.IsLoaded) return;
        if (Options.AllPlayersSameTasks.GetBool())
        {
            if (GlobalTaskIds != null) taskTypeIds = new Il2CppStructArray<byte>(GlobalTaskIds);
            else if (taskTypeIds.Length > 0) GlobalTaskIds = taskTypeIds;
            return;
        }

        if (taskTypeIds.Length == 0 && ShipStatus.Instance && GameOptionsManager.Instance?.CurrentGameOptions != null)
            taskTypeIds = RerollTasks();
    }

    private static Il2CppStructArray<byte> RerollTasks()
    {
        // Default number of tasks
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        var ship = ShipStatus.Instance;
        var ids = new Il2CppSystem.Collections.Generic.List<byte>();
        var used = new Il2CppSystem.Collections.Generic.HashSet<TaskTypes>();

        void Add(Il2CppReferenceArray<NormalPlayerTask> source, int count)
        {
            if (count <= 0 || source == null || source.Length == 0) return;
            var candidates = new List<NormalPlayerTask>(source.Length);
            foreach (var task in source) if (task) candidates.Add(task);
            if (candidates.Count == 0) return;
            var pool = new Il2CppSystem.Collections.Generic.List<NormalPlayerTask>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                int pick = i + 1 == candidates.Count ? i : Random.Range(i, candidates.Count);
                pool.Add(candidates[pick]);
                candidates[pick] = candidates[i];
            }
            int start = 0;
            ship.AddTasksFromList(ref start, count, ids, used, pool);
        }

        int longs = options.GetInt(Int32OptionNames.NumLongTasks);
        int shorts = options.GetInt(Int32OptionNames.NumShortTasks);
        Add(ship.CommonTasks, options.GetInt(Int32OptionNames.NumCommonTasks));
        Add(ship.LongTasks, longs);
        Add(ship.ShortTasks, longs == 0 && shorts == 0 ? 1 : shorts);
        return (Il2CppStructArray<byte>)ids.ToArray();
    }
}
