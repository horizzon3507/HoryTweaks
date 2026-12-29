internal class PlayerControl(string name, byte id, byte color)
{
    internal static PlayerControl[] AllPlayerControls;
    internal NetworkedPlayerInfo Data = new(name, id, color);
    internal bool AmOwner;
    internal int protectedByGuardianId = -1;
    internal Cosmetics cosmetics = new();
    internal class Cosmetics
    {
        internal int ColorId => 0;
        public static implicit operator bool(Cosmetics layer) => layer != null;
    }
    internal void RpcProtectPlayer(PlayerControl player, int colorId) => player.protectedByGuardianId = Data.PlayerId;
    public static implicit operator bool(PlayerControl player) => player != null;
}

internal class NetworkedPlayerInfo(string name, byte id, byte color)
{
    internal string PlayerName = name;
    internal byte PlayerId = id;
    internal int ClientId = id;
    internal bool Disconnected;
    internal bool IsDead;
    internal string FriendCode = "";
    internal AmongUs.GameOptions.RoleTypes RoleType;
    internal int Updates;
    internal void MarkDirty() => Updates++;
    internal Outfit DefaultOutfit = new(color);
    internal record Outfit(byte ColorId);
    public static implicit operator bool(NetworkedPlayerInfo player) => player != null;
}

internal enum SystemTypes
{
    LifeSupp, Comms, Electrical, Laboratory, Reactor, HeliSabotage, MushroomMixupSabotage, Other
}

namespace AmongUs.GameOptions
{
    internal enum RoleTypes { Crewmate, Shapeshifter }
}
