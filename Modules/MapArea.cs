namespace HoryTweaks;

internal readonly record struct MapArea(float X, float Y, float Radius)
{
    internal bool Contains(float x, float y)
    {
        float dx = x - X, dy = y - Y;
        return dx * dx + dy * dy <= Radius * Radius;
    }

    internal static int IconSlot(int index) => index < 3 ? index : index == 5 ? 3 : index + 1;
    internal static byte BaseMap(byte id) => id == 3 ? (byte)0 : id;
    internal static byte ResolveMap(byte id, bool flipped) => id == 0 && flipped ? (byte)3 : id;

    internal static bool AtSpawn(byte map, float x, float y) => map switch
    {
        0 => new MapArea(-0.8f, 1.2f, 4).Contains(x, y),
        1 => new MapArea(-4.4f, 2.4f, 4).Contains(x, y) || new MapArea(23.9f, 2.6f, 4).Contains(x, y),
        2 => new MapArea(16.6f, -1.1f, 4).Contains(x, y) || new MapArea(19.5f, -16.9f, 4).Contains(x, y),
        3 => new MapArea(0.8f, 1.2f, 4).Contains(x, y),
        4 => new MapArea(11f, 15.3f, 4).Contains(x, y),
        5 => new MapArea(-9.8f, 1.8f, 4).Contains(x, y) || new MapArea(-3.1f, -1.3f, 4).Contains(x, y),
        _ => false
    };
}
