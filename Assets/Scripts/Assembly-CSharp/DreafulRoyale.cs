// DreafulApes: APE ROYALE, a gun battle royale for the APE ROYALE lobby.
//
// How a match goes:
//   WAITING   in the room's sky deck over the arena until at least two apes are in the lobby
//   COUNTDOWN ten seconds, then everyone on the deck is dropped round the edge of the arena
//   FIGHT     everyone starts with a BLASTER; loot crates round the arena give a better gun and
//             some health. A storm ring closes in on a random spot; outside it you lose health.
//             Get knocked out (shot, storm, or falling off) and you go back up to the deck to watch.
//   OVER      the last ape standing wins; a few seconds later the next match counts down.
//
// The arena is built in code, far from the rest of the map, the same on every player's game (a
// fixed seed). The lobby's button is a copy of the DON'T SPLASH button, next to it. It all runs on
// the room's existing Fusion networking: see NetworkApe.Royale.cs for what's shared.
//
// Controls: VR, right trigger fires the gun in your right hand. Desktop, left mouse (or F) fires
// at the middle of the screen; F7 joins the APE ROYALE lobby.
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

public class DreafulRoyale : MonoBehaviour
{
    public const int CrateCount = 12;

    public const byte Waiting = 1;
    public const byte Countdown = 2;
    public const byte Fight = 3;
    public const byte Over = 4;

    public static bool Enabled = true;
    public static int LeastPlayers = 2;
    public static float CountdownSeconds = 10f;
    public static float FightSeconds = 210f;
    public static float OverSeconds = 7f;
    public static float CalmSeconds = 25f;      // the storm waits this long before it starts closing
    public static float ShrinkSeconds = 150f;
    public static float StartRadius = 52f;
    public static float EndRadius = 4f;
    public static float StormPerSecond = 7f;
    public const byte MaxHp = 100;
    private const float JoinLate = 5f;          // how far into a fight you can still be dropped in

    // the arena: well away from the rest of the map, above its lowest floor
    public static readonly Vector3 Origin = new Vector3(0f, 12f, 1600f);
    public const float Half = 56f;
    private const float DeckHeight = 24f;
    private const int SpawnCount = 16;
    private const float SpawnRing = 46f;

    private struct Gun
    {
        public string name;
        public float damage;
        public int pellets;
        public float every;
        public float spread;
        public float range;
        public Color colour;
        public float pitch;
    }

    private static readonly Gun[] Guns =
    {
        default(Gun),
        new Gun { name = "BLASTER",  damage = 20f, pellets = 1, every = 0.30f, spread = 0.6f, range = 70f,  colour = new Color(0.3f, 0.95f, 1f),  pitch = 1.0f },
        new Gun { name = "SCATTER",  damage = 9f,  pellets = 8, every = 0.85f, spread = 5.5f, range = 24f,  colour = new Color(1f, 0.55f, 0.15f), pitch = 0.7f },
        new Gun { name = "LONGSHOT", damage = 75f, pellets = 1, every = 1.40f, spread = 0f,   range = 140f, colour = new Color(0.95f, 0.3f, 1f),  pitch = 0.55f },
        new Gun { name = "BUZZER",   damage = 10f, pellets = 1, every = 0.10f, spread = 2.2f, range = 50f,  colour = new Color(0.5f, 1f, 0.35f),  pitch = 1.5f },
    };

    public static DreafulRoyale Instance { get; private set; }

    // ---- built once ----
    private Transform arena;
    private Transform deckArrive;
    private readonly Vector3[] crates = new Vector3[CrateCount];
    private readonly Transform[] crateShows = new Transform[CrateCount];
    private readonly Vector3[] spawns = new Vector3[SpawnCount];
    private LineRenderer[] stormRings;
    private Mesh cube;
    private Material unlit;
    private int arenaLayer;

    // ---- this player ----
    private bool wasInRoyale;
    private bool onDeckYet;
    private Vector3 homeFeet;
    private bool haveHome;
    private int seenMatch = -1;
    private readonly bool[] granted = new bool[CrateCount];
    private readonly float[] askedAt = new float[CrateCount];
    private float nextShot;
    private float stormOwed;
    private float hurtFlash;
    private string pickedUp = "";
    private float pickedUpTill;

    // ---- the director (master client) ----
    private float fightStartedAt;

    // ---- shown ----
    private readonly Dictionary<NetworkApe, GameObject> heldGuns = new Dictionary<NetworkApe, GameObject>();
    private readonly Dictionary<NetworkApe, byte> heldGunKind = new Dictionary<NetworkApe, byte>();
    private readonly List<KeyValuePair<string, float>> feed = new List<KeyValuePair<string, float>>();
    private TextMesh topText;
    private TextMesh bottomText;
    private TextMesh crosshair;
    private Camera hudCamera;
    private Font font;
    private AudioClip[] shotClips;
    private AudioClip hitClip;
    private float nextButtonLook;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("DreafulRoyale");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DreafulRoyale>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += Loaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= Loaded;
    }

    private void Loaded(Scene scene, LoadSceneMode mode)
    {
        nextButtonLook = 0f;
    }

    private void Update()
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null || player.headCollider == null) return;
        if (arena == null) Build(player);
        if (Enabled && Time.unscaledTime >= nextButtonLook)
        {
            nextButtonLook = Time.unscaledTime + 2f;
            MakeButton();
        }

        Vector3 eyes = player.headCollider.transform.position;
        bool nearArena = Mathf.Abs(eyes.x - Origin.x) < Half + 40f && Mathf.Abs(eyes.z - Origin.z) < Half + 40f;
        if (!nearArena)
        {
            homeFeet = DreafulTeleport.FloorUnder(eyes, 4f);
            haveHome = true;
        }

        if (Enabled && !XRSettings.isDeviceActive && Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame)
        {
            JoinLobby();
        }

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        bool going = boot != null && boot.Going == NetworkBootstrap.Lobby.Royale;
        bool inRoyale = boot != null && boot.Kind == NetworkBootstrap.Lobby.Royale && !boot.Joining
            && runner != null && runner.IsRunning;
        NetworkApe me = NetworkApe.Local;

        if (going && !onDeckYet)
        {
            onDeckYet = true;
            ToDeck();
        }
        if (!going && wasInRoyale)
        {
            // left the mode: out of any fight, and back to the map if still out here
            if (me != null && me.RoyReady)
            {
                me.RoyaleIn = 0;
                me.RoyaleGun = 0;
                me.RoyaleDirector = false;
            }
            bool elsewhere = boot != null && boot.Going == NetworkBootstrap.Lobby.Sandbox;
            if (nearArena && haveHome && !elsewhere && (KillCam.Local == null || !KillCam.Local.Busy))
            {
                DreafulTeleport.To(homeFeet, Vector3.forward);
            }
        }
        if (!going)
        {
            onDeckYet = false;
        }
        wasInRoyale = going;

        NetworkApe dir = null;
        if (inRoyale && me != null && me.RoyReady)
        {
            dir = Director(me, runner);
            if (dir != null) Play(me, dir, player);
        }
        Show(inRoyale ? dir : null, me);
    }

    // ---------------------------------------------------------------- the match

    private NetworkApe Director(NetworkApe me, NetworkRunner runner)
    {
        NetworkApe found = null;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || !ape.RoyReady || !ape.RoyaleDirector) continue;
            if (ape == me && !runner.IsSharedModeMasterClient) continue;
            if (found == null || ape.RoyaleMatch > found.RoyaleMatch) found = ape;
        }
        if (!runner.IsSharedModeMasterClient)
        {
            if (me.RoyaleDirector) me.RoyaleDirector = false;
            return found;
        }
        if (found != me)
        {
            // the master client runs the match: carry on from whoever ran it before
            if (found != null)
            {
                me.RoyaleMatch = found.RoyaleMatch;
                me.RoyalePhase = found.RoyalePhase;
                me.RoyaleLeft = found.RoyaleLeft;
                me.RoyaleRadius = found.RoyaleRadius;
                me.RoyaleCentre = found.RoyaleCentre;
                me.RoyaleWinner = found.RoyaleWinner;
                fightStartedAt = Time.time - (FightSeconds - found.RoyaleLeft);
            }
            else
            {
                int highest = me.RoyaleMatch;
                foreach (NetworkApe ape in NetworkApe.All)
                {
                    if (ape != null && ape.RoyReady) highest = Mathf.Max(highest, Mathf.Max(ape.RoyaleMatch, ape.RoyaleIn));
                }
                me.RoyaleMatch = highest;
                me.RoyalePhase = Waiting;
                me.RoyaleLeft = 0f;
            }
            me.RoyaleClearCrates();
            me.RoyaleDirector = true;
        }
        Direct(me, runner);
        return me;
    }

    private void Direct(NetworkApe me, NetworkRunner runner)
    {
        float dt = Time.deltaTime;
        int players = runner.ActivePlayers.Count();
        switch (me.RoyalePhase)
        {
            case Countdown:
                if (players < LeastPlayers)
                {
                    me.RoyalePhase = Waiting;
                    break;
                }
                me.RoyaleLeft -= dt;
                if (me.RoyaleLeft <= 0f) StartFight(me);
                break;

            case Fight:
            {
                me.RoyaleLeft -= dt;
                float gone = FightSeconds - me.RoyaleLeft;
                float t = Mathf.Clamp01((gone - CalmSeconds) / ShrinkSeconds);
                me.RoyaleRadius = Mathf.Lerp(StartRadius, EndRadius, t);
                if (Time.time - fightStartedAt < JoinLate + 1f) break;
                NetworkApe best = null;
                int alive = 0;
                foreach (NetworkApe ape in NetworkApe.All)
                {
                    if (!Alive(ape, me.RoyaleMatch)) continue;
                    alive++;
                    if (best == null || ape.RoyaleHp > best.RoyaleHp
                        || (ape.RoyaleHp == best.RoyaleHp && ape.RoyaleKills > best.RoyaleKills)) best = ape;
                }
                if (alive <= 1 || me.RoyaleLeft <= 0f)
                {
                    me.RoyaleWinner = best != null ? best.Owner : default(PlayerRef);
                    me.RoyalePhase = Over;
                    me.RoyaleLeft = OverSeconds;
                }
                break;
            }

            case Over:
                me.RoyaleLeft -= dt;
                if (me.RoyaleLeft <= 0f) me.RoyalePhase = Waiting;
                break;

            default:
                if (players >= LeastPlayers)
                {
                    me.RoyalePhase = Countdown;
                    me.RoyaleLeft = CountdownSeconds;
                }
                else if (me.RoyalePhase != Waiting)
                {
                    me.RoyalePhase = Waiting;
                }
                break;
        }
    }

    private void StartFight(NetworkApe me)
    {
        me.RoyaleMatch = me.RoyaleMatch + 1;
        me.RoyaleClearCrates();
        me.RoyaleRadius = StartRadius;
        Vector2 c = Random.insideUnitCircle * 16f;
        me.RoyaleCentre = c;
        me.RoyaleWinner = default(PlayerRef);
        me.RoyaleLeft = FightSeconds;
        me.RoyalePhase = Fight;
        fightStartedAt = Time.time;
    }

    private static bool Alive(NetworkApe ape, int match)
    {
        return ape != null && ape.RoyReady && match != 0 && ape.RoyaleIn == match && ape.RoyaleHp > 0;
    }

    // ---------------------------------------------------------------- this player

    private void Play(NetworkApe me, NetworkApe dir, GorillaLocomotion.Player player)
    {
        int match = dir.RoyaleMatch;
        byte phase = dir.RoyalePhase;
        bool newMatch = match != seenMatch;
        if (newMatch)
        {
            seenMatch = match;
            for (int i = 0; i < CrateCount; i++) { granted[i] = false; askedAt[i] = -10f; }
            // only at the very start of a fight: someone arriving mid-fight watches from the deck
            if (phase == Fight && FightSeconds - dir.RoyaleLeft < JoinLate) DropIn(me, match);
        }

        bool alive = Alive(me, match) && phase == Fight;
        if (me.RoyaleIn != 0 && (phase == Waiting || phase == Countdown || me.RoyaleIn != match))
        {
            // the match is over: back to the deck for the next one
            me.RoyaleIn = 0;
            me.RoyaleGun = 0;
            ToDeck();
        }
        if (!alive) return;

        Vector3 eyes = player.headCollider.transform.position;

        // the storm
        Vector3 centre = Origin + new Vector3(dir.RoyaleCentre.x, 0f, dir.RoyaleCentre.y);
        Vector2 flat = new Vector2(eyes.x - centre.x, eyes.z - centre.z);
        if (flat.magnitude > dir.RoyaleRadius)
        {
            stormOwed += StormPerSecond * Time.deltaTime;
            if (stormOwed >= 1f)
            {
                int hurt = Mathf.FloorToInt(stormOwed);
                stormOwed -= hurt;
                Hurt(me, hurt, default(PlayerRef));
                if (!Alive(me, match)) return;
            }
        }
        else
        {
            stormOwed = 0f;
        }

        // off the edge
        if (eyes.y < Origin.y - 8f || Mathf.Abs(eyes.x - Origin.x) > Half + 6f || Mathf.Abs(eyes.z - Origin.z) > Half + 6f)
        {
            Hurt(me, 255, default(PlayerRef));
            return;
        }

        // loot crates: walk or reach into one to ask the director for it
        Vector3 feet = eyes - Vector3.up * 1.2f;
        Transform lh = player.leftHandFollower;
        Transform rh = player.rightHandFollower;
        for (int i = 0; i < CrateCount; i++)
        {
            PlayerRef taker = dir.RoyaleCrate(i);
            if (taker == me.Owner && !granted[i])
            {
                granted[i] = true;
                byte gun = CrateGun(i, match);
                me.RoyaleGun = gun;
                me.RoyaleHp = (byte)Mathf.Min(MaxHp, me.RoyaleHp + 25);
                pickedUp = "GOT A " + Guns[gun].name + "  +25 HP";
                pickedUpTill = Time.time + 2.5f;
                Buzz(0.4f, 0.1f);
            }
            if (taker != default(PlayerRef)) continue;
            Vector3 at = crates[i];
            bool touching = Vector3.Distance(feet, at) < 1.5f
                || (lh != null && Vector3.Distance(lh.position, at) < 0.7f)
                || (rh != null && Vector3.Distance(rh.position, at) < 0.7f);
            if (touching && Time.time - askedAt[i] > 1f)
            {
                askedAt[i] = Time.time;
                dir.RPC_RoyClaim((byte)i, match);
            }
        }

        // the gun
        if (me.RoyaleGun == 0) me.RoyaleGun = 1;
        if (Firing() && Time.time >= nextShot)
        {
            Gun g = Guns[Mathf.Clamp(me.RoyaleGun, 1, Guns.Length - 1)];
            nextShot = Time.time + g.every;
            Shoot(me, match, g, me.RoyaleGun);
        }
    }

    private void DropIn(NetworkApe me, int match)
    {
        List<NetworkApe> order = NetworkApe.All.Where(a => a != null && a.RoyReady).OrderBy(a => a.Owner.PlayerId).ToList();
        int index = Mathf.Max(0, order.IndexOf(me));
        int spot = (index * 5 + match * 3) % SpawnCount;
        me.RoyaleIn = match;
        me.RoyaleHp = MaxHp;
        me.RoyaleKills = 0;
        me.RoyaleGun = 1;
        stormOwed = 0f;
        nextShot = Time.time + 0.5f;
        Vector3 at = spawns[spot];
        DreafulTeleport.To(at, Origin - at);
    }

    private void Hurt(NetworkApe me, int amount, PlayerRef by)
    {
        int hp = Mathf.Max(0, me.RoyaleHp - amount);
        me.RoyaleHp = (byte)hp;
        hurtFlash = Time.time + 0.25f;
        Buzz(0.6f, 0.08f);
        if (hp > 0) return;
        int match = me.RoyaleIn;
        me.RoyaleIn = 0;
        me.RoyaleGun = 0;
        me.RPC_RoyDown(by, match);
        ToDeck();
    }

    public static void HitHere(NetworkApe ape, byte damage, int match, PlayerRef shooter)
    {
        if (Instance == null || ape == null || ape != NetworkApe.Local) return;
        if (!Alive(ape, match)) return;
        Instance.Hurt(ape, damage, shooter);
    }

    public static void DownHere(NetworkApe ape, PlayerRef killer, int match)
    {
        if (Instance == null || ape == null) return;
        NetworkApe by = killer != default(PlayerRef) && killer != ape.Owner ? NetworkApe.Find(killer) : null;
        string victim = NameOf(ape);
        // a knockout is messy: the ape bursts (the real body comes back at the deck)
        if (ape.head != null && ape != NetworkApe.Local)
        {
            DreafulGoreFx.Gib(ape.head.position, ape.color != null ? ape.color.furColor : new Color(0.4f, 0.2f, 0.5f));
        }
        Instance.Say(by != null ? NameOf(by) + " KNOCKED OUT " + victim : victim + " WAS TAKEN BY THE STORM");
        NetworkApe me = NetworkApe.Local;
        if (by != null && by == me && me.RoyReady && me.RoyaleIn == match && match != 0)
        {
            me.RoyaleKills = (byte)Mathf.Min(255, me.RoyaleKills + 1);
        }
    }

    public static void ShotHere(Vector3 from, Vector3 to, byte gun, bool blood)
    {
        if (Instance == null) return;
        Instance.Tracer(from, to, Guns[Mathf.Clamp(gun, 1, Guns.Length - 1)].colour);
        Instance.Bang(from, gun);
        if (blood) DreafulGoreFx.Blood(to, to - from, 8);
    }

    private static string NameOf(NetworkApe ape)
    {
        string n = ape != null ? ape.PlayerName : "";
        return string.IsNullOrEmpty(n) ? "AN APE" : n.ToUpperInvariant();
    }

    private static byte CrateGun(int crate, int match)
    {
        return (byte)(2 + (crate * 7 + match * 3) % 3);
    }

    private void ToDeck()
    {
        if (deckArrive == null) return;
        DreafulTeleport.To(deckArrive.position, deckArrive.forward);
    }

    private void JoinLobby()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Going == NetworkBootstrap.Lobby.Royale) return;
        boot.JoinLobby(NetworkBootstrap.Lobby.Royale, boot.TakeWaiting(NetworkBootstrap.Lobby.Royale));
    }

    // ---------------------------------------------------------------- shooting

    private static bool Firing()
    {
        if (XRSettings.isDeviceActive)
        {
            UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            float v;
            return dev.isValid && dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out v) && v > 0.7f;
        }
        if (DreafulFreecam.On) return false;
        Mouse mouse = Mouse.current;
        Keyboard keys = Keyboard.current;
        return (mouse != null && mouse.leftButton.isPressed) || (keys != null && keys.fKey.isPressed);
    }

    private void Shoot(NetworkApe me, int match, Gun g, byte gunKind)
    {
        Vector3 muzzle;
        Vector3 aim;
        Transform held = null;
        GameObject model;
        if (heldGuns.TryGetValue(me, out model) && model != null) held = model.transform.Find("Muzzle");
        Camera cam = Camera.main;
        if (!XRSettings.isDeviceActive && cam != null)
        {
            muzzle = cam.transform.position;
            aim = cam.transform.forward;
        }
        else if (held != null)
        {
            muzzle = held.position;
            aim = held.forward;
        }
        else
        {
            return;
        }
        Vector3 drawFrom = held != null ? held.position : muzzle;

        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        Dictionary<NetworkApe, float> damage = new Dictionary<NetworkApe, float>();
        for (int p = 0; p < g.pellets; p++)
        {
            Vector3 dir = Quaternion.Euler(Random.Range(-g.spread, g.spread), Random.Range(-g.spread, g.spread), 0f)
                * Quaternion.LookRotation(aim) * Vector3.forward;
            float wall = g.range;
            RaycastHit[] hits = Physics.RaycastAll(muzzle, dir, g.range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
                if (h.collider.GetComponentInParent<NetworkApe>() != null) continue;
                if (h.distance < wall) wall = h.distance;
            }
            NetworkApe target = null;
            float best = wall;
            bool head = false;
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape == me || !Alive(ape, match) || ape.head == null) continue;
                Vector3 top = ape.head.position;
                float d;
                if (RaySphere(muzzle, dir, top, 0.24f, out d) && d < best)
                {
                    best = d; target = ape; head = true;
                }
                if (RayCapsule(muzzle, dir, top - Vector3.up * 0.25f, top - Vector3.up * 1.05f, 0.32f, out d) && d < best)
                {
                    best = d; target = ape; head = false;
                }
            }
            if (target != null)
            {
                float was;
                damage.TryGetValue(target, out was);
                damage[target] = was + g.damage * (head ? 1.5f : 1f);
            }
            Vector3 end = muzzle + dir * best;
            Tracer(drawFrom, end, g.colour);
            if (target != null) DreafulGoreFx.Blood(end, dir, head ? 14 : 8);
            me.RPC_RoyShot(drawFrom, end, gunKind, target != null);
        }
        Bang(drawFrom, gunKind);
        Buzz(0.3f, 0.04f);
        foreach (KeyValuePair<NetworkApe, float> kv in damage)
        {
            kv.Key.RPC_RoyHit((byte)Mathf.Clamp(Mathf.RoundToInt(kv.Value), 1, 255), match);
            if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, muzzle + aim * 0.5f, 0.6f);
        }
    }

    private static bool RaySphere(Vector3 o, Vector3 d, Vector3 c, float r, out float t)
    {
        Vector3 m = o - c;
        float b = Vector3.Dot(m, d);
        float cc = Vector3.Dot(m, m) - r * r;
        t = 0f;
        if (cc > 0f && b > 0f) return false;
        float disc = b * b - cc;
        if (disc < 0f) return false;
        t = Mathf.Max(0f, -b - Mathf.Sqrt(disc));
        return true;
    }

    // closest approach of the ray to the segment a-b, within r
    private static bool RayCapsule(Vector3 o, Vector3 d, Vector3 a, Vector3 b, float r, out float t)
    {
        Vector3 u = b - a;
        Vector3 w = o - a;
        float uu = Vector3.Dot(u, u);
        float ud = Vector3.Dot(u, d);
        float uw = Vector3.Dot(u, w);
        float dw = Vector3.Dot(d, w);
        float den = uu - ud * ud;
        float s = den > 1e-6f ? Mathf.Clamp01((uw - ud * dw) / den) : 0f;
        Vector3 p = a + u * s;
        t = Mathf.Max(0f, Vector3.Dot(p - o, d));
        Vector3 q = o + d * t;
        s = Mathf.Clamp01(Vector3.Dot(q - a, u) / Mathf.Max(uu, 1e-6f));
        p = a + u * s;
        t = Mathf.Max(0f, Vector3.Dot(p - o, d));
        return (o + d * t - p).sqrMagnitude <= r * r;
    }

    private void Tracer(Vector3 from, Vector3 to, Color colour)
    {
        GameObject go = new GameObject("RoyaleShot");
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.startWidth = 0.035f;
        line.endWidth = 0.015f;
        line.sharedMaterial = Coloured(colour);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.07f);
    }

    private void Bang(Vector3 at, byte gun)
    {
        if (shotClips == null) return;
        AudioSource.PlayClipAtPoint(shotClips[Mathf.Clamp(gun, 1, shotClips.Length - 1)], at, 0.7f);
    }

    private static void Buzz(float amount, float seconds)
    {
        if (!XRSettings.isDeviceActive) return;
        UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (dev.isValid) dev.SendHapticImpulse(0, amount, seconds);
    }

    // ---------------------------------------------------------------- what everyone sees

    private void Show(NetworkApe dir, NetworkApe me)
    {
        int match = dir != null ? dir.RoyaleMatch : 0;
        byte phase = dir != null ? dir.RoyalePhase : (byte)0;
        bool fighting = phase == Fight;

        // the storm ring
        if (stormRings != null)
        {
            for (int r = 0; r < stormRings.Length; r++)
            {
                LineRenderer ring = stormRings[r];
                ring.enabled = fighting;
                if (!fighting) continue;
                Vector3 c = Origin + new Vector3(dir.RoyaleCentre.x, 0.15f + r * 2.2f, dir.RoyaleCentre.y);
                float rad = dir.RoyaleRadius;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float a = i * Mathf.PI * 2f / ring.positionCount;
                    ring.SetPosition(i, c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
                }
            }
        }

        // loot crates still up for grabs
        for (int i = 0; i < CrateCount; i++)
        {
            Transform show = crateShows[i];
            if (show == null) continue;
            bool up = fighting && dir.RoyaleCrate(i) == default(PlayerRef);
            if (show.gameObject.activeSelf != up) show.gameObject.SetActive(up);
            if (up)
            {
                show.position = crates[i] + Vector3.up * (0.15f * Mathf.Sin(Time.time * 2f + i));
                show.rotation = Quaternion.Euler(0f, Time.time * 60f + i * 30f, 0f);
            }
        }

        // guns in hands
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null) continue;
            byte kind = fighting && Alive(ape, match) ? ape.RoyaleGun : (byte)0;
            if (kind >= Guns.Length) kind = 0;
            GameObject model;
            heldGuns.TryGetValue(ape, out model);
            byte had;
            heldGunKind.TryGetValue(ape, out had);
            if (model != null && had == kind) continue;
            if (model != null) Destroy(model);
            heldGuns.Remove(ape);
            heldGunKind.Remove(ape);
            if (kind == 0) continue;
            Transform hand = ape == me && GorillaLocomotion.Player.Instance != null && GorillaLocomotion.Player.Instance.rightHandFollower != null
                ? GorillaLocomotion.Player.Instance.rightHandFollower
                : ape.rightHand;
            if (hand == null) continue;
            heldGuns[ape] = MakeGun(hand, kind);
            heldGunKind[ape] = kind;
        }
        List<NetworkApe> gone = null;
        foreach (KeyValuePair<NetworkApe, GameObject> kv in heldGuns)
        {
            if (kv.Key == null || !NetworkApe.All.Contains(kv.Key))
            {
                if (gone == null) gone = new List<NetworkApe>();
                gone.Add(kv.Key);
            }
        }
        if (gone != null)
        {
            foreach (NetworkApe ape in gone)
            {
                if (heldGuns[ape] != null) Destroy(heldGuns[ape]);
                heldGuns.Remove(ape);
                heldGunKind.Remove(ape);
            }
        }

        Hud(dir, me, match, phase);
    }

    private void Hud(NetworkApe dir, NetworkApe me, int match, byte phase)
    {
        Camera cam = Camera.main;
        if (cam != hudCamera || topText == null)
        {
            if (topText != null) Destroy(topText.transform.parent.gameObject);
            hudCamera = cam;
            topText = null;
            if (cam == null) return;
            GameObject root = new GameObject("RoyaleHud");
            root.transform.SetParent(cam.transform, false);
            topText = Text(root.transform, new Vector3(0f, 0.17f, 0.6f), 0.0105f);
            bottomText = Text(root.transform, new Vector3(0f, -0.16f, 0.6f), 0.011f);
            crosshair = Text(root.transform, new Vector3(0f, 0f, 0.6f), 0.012f);
            crosshair.text = "+";
        }
        bool on = dir != null;
        topText.transform.parent.gameObject.SetActive(on);
        if (!on) return;

        string top;
        switch (phase)
        {
            case Countdown:
                top = "APE ROYALE STARTS IN " + Mathf.CeilToInt(Mathf.Max(0f, dir.RoyaleLeft));
                break;
            case Fight:
            {
                int left = NetworkApe.All.Count(a => Alive(a, match));
                int secs = Mathf.CeilToInt(Mathf.Max(0f, dir.RoyaleLeft));
                top = string.Format("APES LEFT {0}    TIME {1}:{2:00}", left, secs / 60, secs % 60);
                break;
            }
            case Over:
            {
                NetworkApe w = dir.RoyaleWinner != default(PlayerRef) ? NetworkApe.Find(dir.RoyaleWinner) : null;
                top = w != null ? NameOf(w) + " WINS!" : "NOBODY WINS";
                break;
            }
            default:
            {
                NetworkBootstrap boot = NetworkBootstrap.Instance;
                int n = boot != null ? boot.PlayerCount : 0;
                top = string.Format("APE ROYALE - WAITING FOR APES {0}/{1}", n, LeastPlayers);
                break;
            }
        }
        feed.RemoveAll(f => f.Value < Time.time);
        foreach (KeyValuePair<string, float> f in feed) top += "\n" + f.Key;
        topText.text = top;

        bool alive = me != null && Alive(me, match) && phase == Fight;
        string bottom = "";
        if (alive)
        {
            Gun g = Guns[Mathf.Clamp(me.RoyaleGun, 1, Guns.Length - 1)];
            bottom = string.Format("HP {0}    {1}    KO {2}", me.RoyaleHp, g.name, me.RoyaleKills);
            Vector3 eyes = cam.transform.position;
            Vector2 flat = new Vector2(eyes.x - (Origin.x + dir.RoyaleCentre.x), eyes.z - (Origin.z + dir.RoyaleCentre.y));
            if (flat.magnitude > dir.RoyaleRadius) bottom = "GET INSIDE THE RING!\n" + bottom;
            if (Time.time < pickedUpTill) bottom = pickedUp + "\n" + bottom;
        }
        else if (phase == Fight)
        {
            bottom = "KNOCKED OUT - WATCHING";
        }
        bottomText.text = bottom;
        bottomText.color = Time.time < hurtFlash ? new Color(1f, 0.3f, 0.3f) : Color.white;
        crosshair.gameObject.SetActive(alive && !XRSettings.isDeviceActive);
    }

    private void Say(string line)
    {
        feed.Add(new KeyValuePair<string, float>(line, Time.time + 4f));
        while (feed.Count > 3) feed.RemoveAt(0);
    }

    private TextMesh Text(Transform parent, Vector3 at, float size)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = font;
        t.fontSize = 64;
        t.characterSize = size * 10f / 64f * 6f;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.color = Color.white;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        Material m = new Material(font.material);
        m.renderQueue = 4000;
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    private GameObject MakeGun(Transform hand, byte kind)
    {
        Gun g = Guns[kind];
        GameObject root = new GameObject("RoyaleGun_" + g.name);
        root.transform.SetParent(hand, false);
        // the hands are held at a grip angle (DesktopTestRig.GripFromAim): point the barrel where you aim
        root.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
        root.transform.localPosition = new Vector3(0f, 0.02f, 0.02f);
        Material body = Coloured(new Color(0.16f, 0.14f, 0.2f));
        Material glow = Coloured(g.colour);
        float len = kind == 3 ? 0.42f : kind == 2 ? 0.26f : 0.22f;
        Piece(root.transform, new Vector3(0f, 0f, len * 0.5f - 0.04f), new Vector3(0.05f, 0.07f, len), body);
        Piece(root.transform, new Vector3(0f, -0.07f, -0.01f), new Vector3(0.04f, 0.1f, 0.05f), body);
        Piece(root.transform, new Vector3(0f, 0.012f, len - 0.02f), new Vector3(kind == 2 ? 0.045f : 0.025f, 0.025f, 0.1f), glow);
        Piece(root.transform, new Vector3(0f, 0.04f, len * 0.35f), new Vector3(0.056f, 0.012f, len * 0.5f), glow);
        if (kind == 3) Piece(root.transform, new Vector3(0f, 0.065f, 0.08f), new Vector3(0.03f, 0.03f, 0.12f), body);
        GameObject muzzle = new GameObject("Muzzle");
        muzzle.transform.SetParent(root.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 0.012f, len + 0.04f);
        return root;
    }

    // ---------------------------------------------------------------- the button in the map

    private void MakeButton()
    {
        DreafulModeButton[] buttons = FindObjectsByType<DreafulModeButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        DreafulModeButton splash = null;
        DreafulModeButton monster = null;
        foreach (DreafulModeButton b in buttons)
        {
            if (b.room == "ROYALE") return;
            if (b.room == "SPLASH") splash = b;
            if (b.room == "MONSTER") monster = b;
        }
        if (splash == null) return;
        Transform from = splash.transform;
        Vector3 step = monster != null ? from.position - monster.transform.position : from.right * 0.6f;
        if (step.magnitude > 3f || step.magnitude < 0.2f) step = from.right * 0.6f;
        GameObject copy = Instantiate(splash.gameObject, from.parent);
        copy.name = "DreafulModeButton_ROYALE";
        copy.transform.SetPositionAndRotation(from.position + step, from.rotation);
        DreafulModeButton button = copy.GetComponent<DreafulModeButton>();
        button.room = "ROYALE";
        button.arrive = deckArrive;
        button.readyColour = new Color(2.2f, 0.4f, 2.2f, 1f);

        TextMesh label = Text(copy.transform, Vector3.zero, 0.01f);
        label.transform.SetParent(null, true);
        label.transform.position = copy.transform.position + Vector3.up * 0.3f;
        label.transform.rotation = Quaternion.LookRotation(-copy.transform.forward, Vector3.up);
        label.transform.localScale = Vector3.one;
        label.text = "APE ROYALE";
        label.color = new Color(1f, 0.55f, 1f);
        label.characterSize = 0.012f;
        label.GetComponent<MeshRenderer>().sharedMaterial.renderQueue = 3000;
        label.transform.SetParent(copy.transform, true);
    }

    // ---------------------------------------------------------------- the arena

    private void Build(GorillaLocomotion.Player player)
    {
        GameObject prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = prim.GetComponent<MeshFilter>().sharedMesh;
        Destroy(prim);

        // a layer the player can walk and climb on, that the game's floor checks see
        arenaLayer = 0;
        int walk = player.locomotionEnabledLayers.value;
        for (int l = 0; l < 32; l++)
        {
            if ((walk & (1 << l)) != 0 && ((-7941 >> l) & 1) != 0) { arenaLayer = l; break; }
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
        Material Lit(Color c)
        {
            Material m = new Material(lit != null ? lit : Shader.Find("Universal Render Pipeline/Unlit"));
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            return m;
        }
        Material floor = Lit(new Color(0.1f, 0.18f, 0.22f));
        Material wall = Lit(new Color(0.3f, 0.17f, 0.45f));
        Material coverA = Lit(new Color(0.52f, 0.33f, 0.72f));
        Material coverB = Lit(new Color(0.18f, 0.5f, 0.55f));
        Material deck = Lit(new Color(0.22f, 0.22f, 0.3f));
        Material trim = Coloured(new Color(1f, 0.45f, 1f));

        arena = new GameObject("DreafulRoyale_Arena").transform;
        arena.position = Origin;
        DontDestroyOnLoad(arena.gameObject);

        // floor, with a glowing grid line every 8 m, and the outer walls
        Block(new Vector3(0f, -0.5f, 0f), new Vector3(Half * 2f, 1f, Half * 2f), floor, 0f, true);
        for (int i = -6; i <= 6; i++)
        {
            Block(new Vector3(i * 8f, 0.005f, 0f), new Vector3(0.08f, 0.01f, Half * 2f), trim, 0f, false);
            Block(new Vector3(0f, 0.005f, i * 8f), new Vector3(Half * 2f, 0.01f, 0.08f), trim, 0f, false);
        }
        Block(new Vector3(0f, 4f, Half + 0.5f), new Vector3(Half * 2f + 2f, 8f, 1f), wall, 0f, true);
        Block(new Vector3(0f, 4f, -Half - 0.5f), new Vector3(Half * 2f + 2f, 8f, 1f), wall, 0f, true);
        Block(new Vector3(Half + 0.5f, 4f, 0f), new Vector3(1f, 8f, Half * 2f), wall, 0f, true);
        Block(new Vector3(-Half - 0.5f, 4f, 0f), new Vector3(1f, 8f, Half * 2f), wall, 0f, true);
        // nobody climbs out over the top
        Invisible(new Vector3(0f, 20f, Half + 0.5f), new Vector3(Half * 2f + 2f, 24f, 1f));
        Invisible(new Vector3(0f, 20f, -Half - 0.5f), new Vector3(Half * 2f + 2f, 24f, 1f));
        Invisible(new Vector3(Half + 0.5f, 20f, 0f), new Vector3(1f, 24f, Half * 2f));
        Invisible(new Vector3(-Half - 0.5f, 20f, 0f), new Vector3(1f, 24f, Half * 2f));

        // spawn spots round the edge, facing in
        for (int i = 0; i < SpawnCount; i++)
        {
            float a = i * Mathf.PI * 2f / SpawnCount;
            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * SpawnRing;
            p.x = Mathf.Clamp(p.x, -Half + 3f, Half - 3f);
            p.z = Mathf.Clamp(p.z, -Half + 3f, Half - 3f);
            spawns[i] = Origin + p;
            Block(p + Vector3.up * 0.02f, new Vector3(1.6f, 0.04f, 1.6f), trim, a * Mathf.Rad2Deg, false);
        }

        // loot crates: an inner ring and an outer four
        for (int i = 0; i < CrateCount; i++)
        {
            Vector3 p;
            if (i < 8)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 22f;
            }
            else
            {
                float a = (i - 8) * 90f * Mathf.Deg2Rad;
                p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 36f;
            }
            crates[i] = Origin + p + Vector3.up * 0.7f;
            GameObject c = new GameObject("RoyaleCrate" + i);
            c.transform.SetParent(arena, false);
            c.transform.position = crates[i];
            Piece(c.transform, Vector3.zero, new Vector3(0.7f, 0.7f, 0.7f), Coloured(new Color(1f, 0.8f, 0.25f)));
            Piece(c.transform, Vector3.zero, new Vector3(0.76f, 0.12f, 0.76f), Coloured(new Color(0.6f, 0.2f, 0.9f)));
            Piece(c.transform, Vector3.zero, new Vector3(0.12f, 0.76f, 0.76f), Coloured(new Color(0.6f, 0.2f, 0.9f)));
            crateShows[i] = c.transform;
            c.SetActive(false);
        }

        // the middle: a raised stage with ramps up two sides
        Block(new Vector3(0f, 1.25f, 0f), new Vector3(10f, 2.5f, 10f), coverA, 0f, true);
        Ramp(new Vector3(0f, 1.2f, 8.2f), 0f, 2.5f, coverB);
        Ramp(new Vector3(0f, 1.2f, -8.2f), 180f, 2.5f, coverB);
        Block(new Vector3(0f, 3.1f, 4.6f), new Vector3(4f, 1.2f, 0.6f), coverB, 0f, true);
        Block(new Vector3(0f, 3.1f, -4.6f), new Vector3(4f, 1.2f, 0.6f), coverB, 0f, true);

        // four lookout towers to climb
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 30f;
            Block(p + Vector3.up * 3f, new Vector3(3f, 6f, 3f), wall, i * 90f, true);
            Block(p + Vector3.up * 6.2f, new Vector3(4.4f, 0.4f, 4.4f), coverA, i * 90f, true);
            for (int s = 0; s < 4; s++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 90f + s * 90f, 0f) * new Vector3(0f, 6.9f, 2.05f);
                Block(p + side, new Vector3(4.4f, 1f, 0.3f), coverB, i * 90f + s * 90f, true);
            }
        }

        // scattered cover, the same for everyone
        System.Random rng = new System.Random(20261206);
        int placed = 0;
        for (int tries = 0; tries < 400 && placed < 44; tries++)
        {
            Vector3 p = new Vector3((float)(rng.NextDouble() * 2 - 1) * (Half - 4f), 0f, (float)(rng.NextDouble() * 2 - 1) * (Half - 4f));
            Vector3 size = new Vector3(1f + (float)rng.NextDouble() * 4f, 1f + (float)rng.NextDouble() * 2.6f, 1f + (float)rng.NextDouble() * 3f);
            float turn = (float)rng.NextDouble() * 90f;
            if (p.magnitude < 10f) continue;
            bool clear = true;
            foreach (Vector3 s in spawns) if (Vector3.Distance(Flat(s - Origin), p) < 4.5f) { clear = false; break; }
            foreach (Vector3 c in crates) if (clear && Vector3.Distance(Flat(c - Origin), p) < 3.5f) { clear = false; break; }
            for (int i = 0; i < 4 && clear; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                if (Vector3.Distance(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 30f, p) < 5f) clear = false;
            }
            if (!clear) continue;
            Block(p + Vector3.up * size.y * 0.5f, size, placed % 2 == 0 ? coverA : coverB, turn, true);
            placed++;
        }

        // the sky deck: waiting room and spectator gallery
        Vector3 d = new Vector3(0f, DeckHeight, 0f);
        Block(d - Vector3.up * 0.25f, new Vector3(16f, 0.5f, 16f), deck, 0f, true);
        for (int s = 0; s < 4; s++)
        {
            Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
            Block(d + q * new Vector3(0f, 0.55f, 7.9f), new Vector3(16f, 0.1f, 0.2f), trim, s * 90f, false);
            Block(d + q * new Vector3(0f, 0.28f, 7.9f), new Vector3(16f, 0.56f, 0.06f), deck, s * 90f, true);
            Invisible(d + q * new Vector3(0f, 4f, 8.1f), new Vector3(16.4f, 8f, 0.4f), s * 90f);
        }
        Invisible(d + Vector3.up * 8f, new Vector3(16f, 0.4f, 16f));
        GameObject arrive = new GameObject("RoyaleDeckArrive");
        arrive.transform.SetParent(arena, false);
        arrive.transform.position = Origin + d + new Vector3(0f, 0f, -5f);
        arrive.transform.rotation = Quaternion.identity;
        deckArrive = arrive.transform;

        // the storm ring
        stormRings = new LineRenderer[4];
        for (int r = 0; r < stormRings.Length; r++)
        {
            GameObject go = new GameObject("RoyaleStorm" + r);
            go.transform.SetParent(arena, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 128;
            line.startWidth = line.endWidth = 0.18f;
            line.sharedMaterial = Coloured(new Color(1f, 0.2f, 0.75f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            stormRings[r] = line;
        }

        // sounds, made here: a short noisy zap per gun, and a hit tick
        shotClips = new AudioClip[Guns.Length];
        for (int i = 1; i < Guns.Length; i++) shotClips[i] = Zap("RoyaleShot" + i, Guns[i].pitch, i == 2 ? 0.22f : 0.12f, 100 + i);
        hitClip = Zap("RoyaleHit", 2.6f, 0.05f, 7);
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    private void Block(Vector3 local, Vector3 size, Material m, float turn, bool solid)
    {
        GameObject go = new GameObject("RoyaleBlock");
        go.layer = arenaLayer;
        go.transform.SetParent(arena, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = cube;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        if (solid) go.AddComponent<BoxCollider>();
    }

    private void Ramp(Vector3 local, float turn, float rise, Material m)
    {
        float run = 6f;
        float len = Mathf.Sqrt(run * run + rise * rise);
        GameObject go = new GameObject("RoyaleRamp");
        go.layer = arenaLayer;
        go.transform.SetParent(arena, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
        go.transform.localScale = new Vector3(4f, 0.3f, len);
        go.AddComponent<MeshFilter>().sharedMesh = cube;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<BoxCollider>();
    }

    private void Invisible(Vector3 local, Vector3 size, float turn = 0f)
    {
        GameObject go = new GameObject("RoyaleWall");
        go.layer = arenaLayer;
        go.transform.SetParent(arena, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        go.transform.localScale = size;
        go.AddComponent<BoxCollider>();
    }

    private void Piece(Transform parent, Vector3 local, Vector3 size, Material m)
    {
        GameObject go = new GameObject("Piece");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = cube;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private readonly Dictionary<Color, Material> colours = new Dictionary<Color, Material>();

    private Material Coloured(Color c)
    {
        Material m;
        if (colours.TryGetValue(c, out m) && m != null) return m;
        if (unlit == null) unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m = new Material(unlit);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        colours[c] = m;
        return m;
    }

    private static AudioClip Zap(string name, float pitch, float seconds, int seed)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * seconds);
        float[] data = new float[n];
        System.Random rng = new System.Random(seed);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float env = Mathf.Pow(1f - t, 2.2f);
            float freq = Mathf.Lerp(900f, 160f, t) * pitch;
            phase += freq / rate * Mathf.PI * 2f;
            float tone = Mathf.Sign(Mathf.Sin(phase)) * 0.35f;
            float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.65f;
            data[i] = (tone + noise * (1f - t)) * env * 0.6f;
        }
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
