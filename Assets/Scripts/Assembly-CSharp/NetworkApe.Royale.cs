// DreafulApes: APE ROYALE, the gun battle royale. Everything the mode shares over the network
// lives on the apes the room already has (Fusion, shared mode), so no new network prefab is needed.
//
// Every ape carries its own fight state (in this match? health, kills, gun), which only its own
// player writes. One ape, the master client's, is the director: it also carries the match itself
// (phase, time left, the zone, who won, which loot crates are taken). DreafulRoyale reads and
// drives all of it.
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // ---- the match (written only on the director's ape) ----
    [Networked] private NetworkBool RoyDirector { get; set; }
    [Networked] private int RoyMatch { get; set; }
    [Networked] private byte RoyPhase { get; set; }
    [Networked] private float RoyLeft { get; set; }
    [Networked] private float RoyRadius { get; set; }
    [Networked] private Vector2 RoyCentre { get; set; }
    [Networked] private PlayerRef RoyWinner { get; set; }
    [Networked] [Capacity(DreafulRoyale.CrateCount)] private NetworkArray<PlayerRef> RoyCrates { get; }

    // ---- this player's fight (written only by its own player) ----
    [Networked] private int RoyIn { get; set; }
    [Networked] private byte RoyHp { get; set; }
    [Networked] private byte RoyKills { get; set; }
    [Networked] private byte RoyGun { get; set; }

    public bool RoyReady { get { return Live && Object.IsValid; } }

    public bool RoyaleDirector { get { return RoyReady && RoyDirector; } set { if (IsLocal) RoyDirector = value; } }
    public int RoyaleMatch { get { return RoyReady ? RoyMatch : 0; } set { if (IsLocal) RoyMatch = value; } }
    public byte RoyalePhase { get { return RoyReady ? RoyPhase : (byte)0; } set { if (IsLocal) RoyPhase = value; } }
    public float RoyaleLeft { get { return RoyReady ? RoyLeft : 0f; } set { if (IsLocal) RoyLeft = value; } }
    public float RoyaleRadius { get { return RoyReady ? RoyRadius : 0f; } set { if (IsLocal) RoyRadius = value; } }
    public Vector2 RoyaleCentre { get { return RoyReady ? RoyCentre : Vector2.zero; } set { if (IsLocal) RoyCentre = value; } }
    public PlayerRef RoyaleWinner { get { return RoyReady ? RoyWinner : default(PlayerRef); } set { if (IsLocal) RoyWinner = value; } }

    public PlayerRef RoyaleCrate(int i)
    {
        return RoyReady && i >= 0 && i < DreafulRoyale.CrateCount ? RoyCrates[i] : default(PlayerRef);
    }

    public void RoyaleClearCrates()
    {
        if (!IsLocal) return;
        for (int i = 0; i < DreafulRoyale.CrateCount; i++) RoyCrates.Set(i, default(PlayerRef));
    }

    public int RoyaleIn { get { return RoyReady ? RoyIn : 0; } set { if (IsLocal) RoyIn = value; } }
    public byte RoyaleHp { get { return RoyReady ? RoyHp : (byte)0; } set { if (IsLocal) RoyHp = value; } }
    public byte RoyaleKills { get { return RoyReady ? RoyKills : (byte)0; } set { if (IsLocal) RoyKills = value; } }
    public byte RoyaleGun { get { return RoyReady ? RoyGun : (byte)0; } set { if (IsLocal) RoyGun = value; } }

    // Someone shot this ape: only its own player applies the damage.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_RoyHit(byte damage, int match, RpcInfo info = default)
    {
        DreafulRoyale.HitHere(this, damage, match, info.Source);
    }

    // This ape was knocked out (killer is default when the zone or a fall got them).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_RoyDown(PlayerRef killer, int match)
    {
        DreafulRoyale.DownHere(this, killer, match);
    }

    // This ape fired: everyone else draws the shot.
    [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
    public void RPC_RoyShot(Vector3 from, Vector3 to, byte gun, NetworkBool blood)
    {
        DreafulRoyale.ShotHere(from, to, gun, blood);
    }

    // Asked of the director: may this player have crate i?
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_RoyClaim(byte crate, int match, RpcInfo info = default)
    {
        if (!RoyDirector || match != RoyMatch || crate >= DreafulRoyale.CrateCount) return;
        if (RoyCrates[crate] != default(PlayerRef)) return;
        RoyCrates.Set(crate, info.Source);
    }
}
