internal class PlayerControl(string name, byte id, byte color)
{
    internal static PlayerControl[] AllPlayerControls;
    internal NetworkedPlayerInfo Data = new(name, id, color);
    internal int OwnerId => Data.ClientId;
    internal uint NetId = id;
    internal readonly List<string> NamesSent = new();
    internal void RpcSetName(string value) => NamesSent.Add(value);
    internal string Displayed;
    internal void RawSetName(string value) => Displayed = value;
    internal void SetName(string value) => Data.PlayerName = value;
    internal void CheckName(string value) => Data.PlayerName = value;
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
    internal PlayerControl Object;
    internal void Deserialize() { }
    internal string PlayerName = name;
    internal void UpdateName(string value, ClientData client) => PlayerName = client.PlayerName = value;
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

internal sealed class ClientData(PlayerControl player)
{
    internal PlayerControl Character = player;
    internal string PlayerName = player.Data.PlayerName;
}

internal sealed class AmongUsClient
{
    internal static readonly AmongUsClient Instance = new();
    internal bool AmHost;
    internal ClientData Connection;
    internal ClientData GetClient(int id) => Connection?.Character.OwnerId == id ? Connection : null;
    public static implicit operator bool(AmongUsClient client) => client != null;
}
