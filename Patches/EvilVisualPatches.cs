using AmongUs.GameOptions;
using UnityEngine;

namespace HoryTweaks;

// Fake Visual. An impostor host uses the real consoles and vents of the visual tasks, whether or not the match
// dealt them. The game then does what it does for a crewmate, so others see it only with Visual Tasks on.
[HarmonyPatch]
internal static class FakeVisual
{
    private static readonly TaskTypes[] Kinds =
        [TaskTypes.VentCleaning, TaskTypes.SubmitScan, TaskTypes.PrimeShields, TaskTypes.EmptyGarbage, TaskTypes.EmptyChute];

    // Local copies of the ship's tasks. They are in nobody's task list and completing one tells nobody.
    private static readonly Dictionary<TaskTypes, NormalPlayerTask> fakes = new();
    private static GameObject holder;

    private static bool Active
    {
        get
        {
            if (!EvilSelection.FakeVisual || !Utils.InGame || !EvilTweaks.Powers) return false;
            var player = PlayerControl.LocalPlayer;
            return player && player.Data && !player.Data.IsDead && player.Data.Role && player.Data.Role.IsImpostor;
        }
    }

    // The task a console offers, with the step it stands for.
    private static bool Offers(Console console, out TaskTypes kind, out int step)
    {
        (kind, step) = (default, 0);
        if (!console) return false;
        if (console.ValidTasks != null)
            foreach (var set in console.ValidTasks)
                if (set != null && Kinds.Contains(set.taskType))
                {
                    (kind, step) = (set.taskType, set.taskStep.min);
                    return true;
                }
        if (console.TaskTypes != null)
            foreach (var type in console.TaskTypes)
                if (Kinds.Contains(type))
                {
                    kind = type;
                    return true;
                }
        return false;
    }

    private static NormalPlayerTask Fake(TaskTypes kind)
    {
        var ship = ShipStatus.Instance;
        if (!ship) return null;
        if (!holder)
        {
            holder = new GameObject("HT.FakeTasks");
            holder.SetActive(false);
            holder.transform.SetParent(ship.transform, false);
            fakes.Clear();
        }
        if (fakes.TryGetValue(kind, out var known) && known) return known;
        var prefab = Prefab(ship, kind);
        // Polus has cleaning consoles on its vents but no such task, so The Skeld lends its own.
        if (!prefab && kind == TaskTypes.VentCleaning) prefab = Prefab(Skeld(), kind);
        if (!prefab) return null;
        var task = Object.Instantiate(prefab, holder.transform);
        task.Owner = PlayerControl.LocalPlayer;
        task.Id = uint.MaxValue;
        task.Initialize();
        return fakes[kind] = task;
    }

    private static NormalPlayerTask Prefab(ShipStatus ship, TaskTypes kind)
    {
        if (ship)
            foreach (var group in new[] { ship.CommonTasks, ship.LongTasks, ship.ShortTasks })
                foreach (var prefab in group)
                    if (prefab && prefab.TaskType == kind) return prefab;
        return null;
    }

    // The map's asset only, nothing is placed in the scene.
    private static ShipStatus Skeld()
    {
        var reference = AmongUsClient.Instance.ShipPrefabs[0];
        var map = reference.OperationHandle.IsValid()
            ? reference.OperationHandle.Convert<GameObject>().WaitForCompletion()
            : reference.LoadAssetAsync<GameObject>().WaitForCompletion();
        return map ? map.GetComponent<ShipStatus>() : null;
    }

    [HarmonyPatch(typeof(Console), nameof(Console.FindTask)), HarmonyPostfix]
    private static void Offer(Console __instance, [HarmonyArgument(0)] PlayerControl pc, ref PlayerTask __result)
    {
        if (!pc || !pc.AmOwner || !Active || !Offers(__instance, out var kind, out int step)) return;
        var task = Fake(kind);
        if (!task) return;
        task.taskStep = step;
        __result = task;
    }

    // Impostors are kept off consoles by their role.
    [HarmonyPatch(typeof(ImpostorRole), nameof(ImpostorRole.CanUse)), HarmonyPostfix]
    private static void ImpostorTarget([HarmonyArgument(0)] IUsable usable, ref bool __result) => Allow(usable, ref __result);

    [HarmonyPatch(typeof(PhantomRole), nameof(PhantomRole.CanUse)), HarmonyPostfix]
    private static void PhantomTarget(PhantomRole __instance, [HarmonyArgument(0)] IUsable usable, ref bool __result)
    {
        if (!__instance.IsInvisible) Allow(usable, ref __result);
    }

    private static void Allow(IUsable usable, ref bool result)
    {
        if (!result && usable != null && Active && Offers(usable.TryCast<Console>(), out _, out _)) result = true;
    }

    [HarmonyPatch(typeof(NormalPlayerTask), nameof(NormalPlayerTask.NextStep)), HarmonyPrefix]
    private static bool Finish(NormalPlayerTask __instance)
    {
        if (__instance.Id != uint.MaxValue) return true;
        __instance.taskStep++;
        return false;
    }
}
