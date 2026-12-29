using System;

namespace HoryTweaks;

internal sealed class ChatDelivery(Func<string, bool> send, string[] messages)
{
    private static ChatDelivery active;
    private int index;
    internal static bool Busy => active != null;
    internal static void LeaveRoom(TaskScope additional = 0)
    {
        active = null;
        LateTask.Cancel(TaskScope.Room | additional);
    }

    internal static bool Start(Func<string, bool> send, float delay, params string[] messages)
    {
        if (Busy || messages.Length == 0 || !float.IsFinite(delay)) return false;
        var delivery = active = new ChatDelivery(send, messages);
        if (delay <= 0) return delivery.Next();
        new LateTask(() => delivery.Next(), delay, "ChatStart");
        return true;
    }

    private bool Next()
    {
        if (active != this) return false;
        if (index >= messages.Length || string.IsNullOrEmpty(messages[index]))
        {
            active = null;
            return false;
        }
        try
        {
            if (send(messages[index++]) && active == this)
            {
                new LateTask(() => Next(), 2.2f, "ChatNext");
                return true;
            }
        }
        catch (Exception error) { Logger.Exception(error, "ChatDelivery"); }
        if (active == this) active = null;
        return false;
    }
}
