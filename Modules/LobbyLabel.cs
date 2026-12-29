using InnerNet;

namespace HoryTweaks;

internal readonly record struct LobbyLabel(string Name, int Access, uint Level, Platforms? Platform)
{
    private static readonly (LobbyLabel Data, string Text)[] Labels = new (LobbyLabel, string)[256];

    private static readonly Dictionary<int, Platforms> Connections = new(15);

    internal static void Clear()
    {
        System.Array.Clear(Labels);
        Connections.Clear();
    }

    internal static void Forget(int clientId) => Connections.Remove(clientId);

    internal static Platforms? Resolve<T>(int clientId, T player, System.Func<T, Platforms?> lookup)
    {
        if (Connections.TryGetValue(clientId, out var cached)) return cached;
        var platform = lookup(player);
        if (clientId >= 0 && platform is { } value && value != Platforms.Unknown) Connections[clientId] = value;
        return platform;
    }

    internal string Render(byte id)
    {
        ref var cached = ref Labels[id];
        if (cached.Text != null && cached.Data == this) return cached.Text;
        string color = Access switch { 1 => "yellow", 2 => "purple", 3 => "red", _ => "white" };
        string label = $"<color={color}>{Name}</color>";
        if (Platform is { } platform)
            label = $"<size=60%><color=#00ffff>Lv.{(long)Level + 1}</color> | <color=yellow>{Utils.ConvertPlatform(platform)}</size>\n{label}\v\v";
        cached = (this, label);
        return label;
    }
}
