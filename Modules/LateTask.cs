using System;
using System.Runtime.CompilerServices;

namespace HoryTweaks;

[Flags]
internal enum TaskScope { Room = 1, Menu = 2, Rehost = 4 }

internal sealed class LateTask
{
    private static PriorityQueue<LateTask, (double Due, long Sequence)> queue = new();
    private static long sequence;
    private static double now;
    private static bool updating;
    private readonly string name;
    private readonly Action action;
    private readonly TaskScope scope;

    internal static int Count => queue.Count;

    internal LateTask(Action action, float time, string name = null, TaskScope scope = TaskScope.Room,
        [CallerMemberName] string caller = "")
    {
        if (!float.IsFinite(time)) throw new ArgumentOutOfRangeException(nameof(time));
        this.action = action ?? throw new ArgumentNullException(nameof(action));
        this.name = name ?? caller + " Task";
        this.scope = scope;
        queue.Enqueue(this, (now + Math.Max(0, time), sequence++));
        if (this.name.Length > 0) Logger.Info($"\"{this.name}\" is created", "LateTask");
    }

    internal static void Cancel(TaskScope scope)
    {
        if (queue.Count == 0) return;
        int removed = 0;
        foreach (var entry in queue.UnorderedItems)
            if ((entry.Element.scope & scope) != 0) removed++;
        if (removed == 0) return;
        if (removed == queue.Count) queue.Clear();
        else queue = new(queue.UnorderedItems.Where(entry => (entry.Element.scope & scope) == 0));
    }

    internal static void Update(float deltaTime)
    {
        if (queue.Count == 0 || updating || !float.IsFinite(deltaTime) || deltaTime < 0) return;
        now += deltaTime;
        // Callbacks can add tasks or cancel the rest of the current batch.
        long cutoff = sequence;
        updating = true;
        try
        {
            while (queue.TryPeek(out var task, out var due) && due.Due <= now && due.Sequence < cutoff)
            {
                queue.Dequeue();
                try
                {
                    task.action();
                    if (task.name.Length > 0) Logger.Info($"\"{task.name}\" is finished", "LateTask");
                }
                catch (Exception ex)
                {
                    Logger.Error($"{ex.GetType()}: {ex.Message}  in \"{task.name}\"\n{ex.StackTrace}", "LateTask.Error", false);
                }
            }
        }
        finally { updating = false; }
    }
}
