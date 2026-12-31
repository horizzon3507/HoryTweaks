using System;
using System.Text;

namespace HoryTweaks;

// A private cursor over the unread part of a single Hazel message. Never advance the game's reader.
internal ref struct RpcPayload(ReadOnlySpan<byte> bytes)
{
    private ReadOnlySpan<byte> remaining = bytes;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal readonly int Length => remaining.Length;
    internal readonly byte First => remaining[0];
    internal readonly bool Flag => !remaining.IsEmpty && remaining[0] <= 1;
    internal readonly bool Single(byte value) => remaining.Length == 1 && remaining[0] == value;

    private bool Packed(out uint value)
    {
        value = 0;
        for (int shift = 0; shift <= 28 && !remaining.IsEmpty; shift += 7)
        {
            byte b = remaining[0];
            remaining = remaining[1..];
            if (shift == 28 && b > 15) return false;
            value |= (uint)(b & 127) << shift;
            if (b < 128) return shift == 0 || b != 0;
        }
        return false;
    }

    internal bool Number(out uint value) => Packed(out value) && remaining.IsEmpty;

    internal bool Target(bool withFlag) => Packed(out uint id) && id != 0 &&
        (withFlag ? Length == 1 && Flag : Length == 0);

    private bool StringBytes(out ReadOnlySpan<byte> text)
    {
        text = default;
        if (!Packed(out uint size) || size > remaining.Length) return false;
        text = remaining[..(int)size];
        remaining = remaining[(int)size..];
        return true;
    }

    internal bool Text(int limit, out string text)
    {
        text = null;
        if (Length > limit * 3 + 2 || !StringBytes(out var data) || !remaining.IsEmpty || data.Contains((byte)0)) return false;
        try { text = Utf8.GetString(data); }
        catch (DecoderFallbackException) { return false; }
        return text.Length <= limit;
    }

    private bool Field(out int size)
    {
        size = 0;
        if (!StringBytes(out var data)) return false;
        try { size = Utf8.GetCharCount(data); }
        catch (DecoderFallbackException) { return false; }
        return true;
    }

    // Signatures follow https://github.com/D1GQ/BetterAmongUs/tree/main/src/Modules/AntiCheat/RPCHandlers/Cheats
    internal string Signature(byte id, byte player)
    {
        if (Length > 1200 || player >= 254) return null;
        switch (id)
        {
            case 101: // Aum Chat
            case 119: // KN Chat
                if (Field(out int first) && Field(out int second) && first + second > 0 && Length == 4)
                    return id == 101 ? "Among Us Menu Chat" : "KillNetwork Chat";
                break;
            case 201: // SMC Chat
                if (Length == 0) break;
                remaining = remaining[1..];
                if (Packed(out uint sender) && sender == player && Field(out int a) && Field(out int b) &&
                    a + b > 0 && Length == 0) return "SlopMenuCrew Chat";
                break;
            case unchecked((byte)42069): // 85 AUM
                if (Single(player)) return "Among Us Menu";
                break;
            case 250: // KN
                if (Length == 0) return "KillNetwork";
                break;
            case unchecked((byte)420): // 164 Sicko
                if (Length == 0) return "SickoMenu";
                break;
            case 202: // SMC
                if (!Field(out int left) || Length == 0 || remaining[0] != player) break;
                remaining = remaining[1..];
                if (Field(out int right) && left + right > 0 && Length == 0) return "SlopMenuCrew";
                break;
        }
        return null;
    }
}

// One bucket per connection. Keep normal chat bursts, including commands, well below the limit.
internal sealed class ChatRate
{
    private readonly Dictionary<int, (long Start, int Count)> windows = new(15);

    internal bool Allow(int id, long now)
    {
        if (!windows.TryGetValue(id, out var window) || now - window.Start >= 2000)
            window = (now, 0);
        if (window.Count >= 5) return false;
        windows[id] = (window.Start, window.Count + 1);
        return true;
    }

    internal void Forget(int id) => windows.Remove(id);
    internal void Clear() => windows.Clear();
}
