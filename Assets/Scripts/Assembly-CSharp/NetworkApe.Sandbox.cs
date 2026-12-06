// DreafulApes: what the sandbox shares over the room's Fusion networking. Each player sends from
// their own ape; DreafulSandbox (building, cars, mining) and DreafulMoves (jetpack) handle it.
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Networked] private NetworkBool SbJet { get; set; }

    // whether this ape's jetpack is firing (its own player sets it)
    public bool Jetting { get { return Live && Object.IsValid && SbJet; } set { if (IsLocal && SbJet != value) SbJet = value; } }

    // A building piece was put down (or moved). colour is packed RGBA, 8 bits each.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SbPlace(int id, byte kind, Vector3 pos, Vector3 euler, Vector3 size, int colour)
    {
        DreafulSandbox.PlaceHere(id, kind, pos, euler, size, colour);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SbRemove(int id)
    {
        DreafulSandbox.RemoveHere(id);
    }

    // Someone just arrived in the sandbox: the master client sends them everything that's built.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SbHello()
    {
        DreafulSandbox.HelloHere(this);
    }

    // Where the car this ape is driving is now (often, so unreliable is fine).
    [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Unreliable)]
    public void RPC_SbCar(int id, Vector3 pos, float yaw, float speed)
    {
        DreafulSandbox.CarHere(id, pos, yaw, speed);
    }

    // driver is a PlayerId, or -1 when the seat's free again
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SbSeat(int id, int driver)
    {
        DreafulSandbox.SeatHere(id, driver);
    }

    // An ore rock was mined out.
    [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
    public void RPC_SbOre(int index)
    {
        DreafulSandbox.OreHere(index);
    }

    // A big APE CASINO win (game 0 slots, 1 coin flip, 2 wheel), told to the whole room. The bolts
    // themselves were already paid by the server; this is only the show.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SbJackpot(byte game, int amount)
    {
        DreafulCasino.JackpotHere(this, game, amount);
    }
}
