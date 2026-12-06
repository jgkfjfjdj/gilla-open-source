// DreafulApes: SANDBOX, a big island to build on, drive around, mine and fly off to space from.
//
// Getting there: the green SANDBOX button by the other mode buttons, SANDBOX LOBBY in the mod menu,
// or F8 on desktop. Everything you build is shared with the room (NetworkApe.Sandbox.cs); someone
// arriving later gets it all from the master client.
//
// BUILDING   turn build mode on and off with Y (left hand) in VR or Tab on desktop.
//            VR:      A puts the piece down where your right hand points, B picks the next piece,
//                     X removes one of your own pieces, flick the right stick sideways to turn it.
//            Desktop: left click puts it down where you look, 1-9 pick a piece, X removes, R turns.
//            Pieces: block, wall, floor, roof, glass, pillar, ramp, a whole HOUSE, and a CAR.
// CARS       stand by a car and press A (VR) or V (desktop) to get in or out; drive with the left
//            stick or WASD. There are three on the island's road, and you can build more.
// MINING     punch the glowing ore in the quarry (or click it on desktop). Each rock takes a few hits
//            and pays bolts; it grows back after a minute. Moon and Mars ore pays much more.
// Also here: the APE CASINO (DreafulCasino) and the rocket pad to the Moon and Mars (DreafulSpace).
using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class DreafulSandbox : MonoBehaviour
{
    public static readonly Vector3 Origin = new Vector3(-1600f, 12f, 0f);
    public const float Half = 90f;
    public static bool Enabled = true;
    public static int MostPiecesEach = 250;

    public const byte KindBox = 0;
    public const byte KindGlass = 1;
    public const byte KindCar = 2;

    private struct PieceType
    {
        public string name;
        public Vector3 size;
        public Color colour;
        public float tilt;
        public byte kind;
    }

    private static readonly PieceType[] Types =
    {
        new PieceType { name = "BLOCK",  size = new Vector3(1f, 1f, 1f),       colour = new Color(0.85f, 0.7f, 0.5f) },
        new PieceType { name = "WALL",   size = new Vector3(2f, 2.4f, 0.2f),   colour = new Color(0.92f, 0.88f, 0.78f) },
        new PieceType { name = "FLOOR",  size = new Vector3(2f, 0.2f, 2f),     colour = new Color(0.55f, 0.36f, 0.2f) },
        new PieceType { name = "ROOF",   size = new Vector3(2.2f, 0.15f, 2.6f), colour = new Color(0.7f, 0.18f, 0.15f), tilt = 35f },
        new PieceType { name = "GLASS",  size = new Vector3(2f, 2.4f, 0.08f),  colour = new Color(0.6f, 0.85f, 1f), kind = KindGlass },
        new PieceType { name = "PILLAR", size = new Vector3(0.35f, 2.6f, 0.35f), colour = new Color(0.6f, 0.6f, 0.65f) },
        new PieceType { name = "RAMP",   size = new Vector3(2f, 0.2f, 3f),     colour = new Color(0.45f, 0.55f, 0.6f), tilt = -22f },
        new PieceType { name = "HOUSE",  size = new Vector3(6f, 3.2f, 6f),     colour = new Color(0.92f, 0.88f, 0.78f) },
        new PieceType { name = "CAR",    size = new Vector3(1.9f, 1.5f, 3.8f), colour = new Color(0.9f, 0.2f, 0.25f), kind = KindCar },
    };

    private static readonly Color[] CarColours =
    {
        new Color(0.9f, 0.2f, 0.25f), new Color(0.2f, 0.45f, 0.95f), new Color(1f, 0.8f, 0.15f),
        new Color(0.3f, 0.85f, 0.4f), new Color(0.75f, 0.3f, 0.95f), new Color(0.95f, 0.95f, 0.95f),
    };

    public static DreafulSandbox Instance { get; private set; }

    public static bool Seated { get { return (Instance != null && Instance.driving != null) || DreafulSpace.Flying; } }

    public static bool InSandbox
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Going == NetworkBootstrap.Lobby.Sandbox;
        }
    }

    // ---- built ----
    private Transform world;
    private Transform arrive;
    private int layer;

    // ---- pieces (everything built, by id) ----
    private class Piece
    {
        public int id;
        public byte kind;
        public Vector3 pos;
        public Vector3 euler;
        public Vector3 size;
        public int colour;
        public GameObject go;
        public Car car;
    }

    private readonly Dictionary<int, Piece> pieces = new Dictionary<int, Piece>();
    private int counter;
    private NetworkRunner seenRunner;
    private bool saidHello;

    // ---- cars ----
    private class Car
    {
        public int id;
        public Transform root;
        public Transform[] wheels;
        public int driver = -1;
        public float yaw;
        public float speed;
        public Vector3 netPos;
        public float netYaw;
        public float netSpeed;
        public float lastSend;
    }

    private Car driving;

    // ---- mining ----
    private class Ore
    {
        public Vector3 pos;
        public float radius;
        public int tier;
        public int hp;
        public GameObject go;
        public bool broken;
        public float back;
    }

    private static readonly List<Ore> ores = new List<Ore>();
    private static readonly int[] OrePay = { 3, 8, 20, 30, 40 };
    private static readonly int[] OreHits = { 3, 4, 6, 5, 6 };
    private static readonly string[] OreName = { "COPPER", "GOLD", "CRYSTAL", "MOONSTONE", "MARS RUBY" };
    private static readonly Color[] OreColour =
    {
        new Color(1f, 0.55f, 0.2f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.95f, 1f),
        new Color(0.8f, 0.9f, 1f), new Color(1f, 0.15f, 0.35f),
    };
    private Vector3 lastLeft, lastRight;
    private float nextPunch;

    // ---- this player ----
    private bool building;
    private int typeIndex;
    private float turn;
    private bool stickTurned;
    private GameObject ghost;
    private Vector3 homeFeet;
    private bool haveHome;
    private bool onIsland;
    private bool wasHere;
    private TextMesh hud;
    private Camera hudCam;
    private string message = "";
    private float messageTill;
    private float nextButtonLook;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("DreafulSandbox");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DreafulSandbox>();
    }

    public static void Say(string text, float seconds = 2.5f)
    {
        if (Instance == null) return;
        Instance.message = text;
        Instance.messageTill = Time.time + seconds;
    }

    private void Update()
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null || player.headCollider == null) return;
        if (world == null) Build();
        if (Enabled && Time.unscaledTime >= nextButtonLook)
        {
            nextButtonLook = Time.unscaledTime + 2f;
            DreafulKit.CloneModeButton("SANDBOX", "SANDBOX", new Color(0.35f, 1f, 0.45f), arrive, 2);
        }

        Vector3 eyes = player.headCollider.transform.position;
        bool atHome = Mathf.Abs(eyes.x) < 1000f && Mathf.Abs(eyes.z) < 1000f;
        if (atHome)
        {
            homeFeet = DreafulTeleport.FloorUnder(eyes, 4f);
            haveHome = true;
        }

        if (Enabled && DreafulKit.KeyDown(Key.F8)) DreafulKit.JoinLobby(NetworkBootstrap.Lobby.Sandbox);

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        bool going = InSandbox;
        if (going && !onIsland)
        {
            onIsland = true;
            DreafulTeleport.To(arrive.position, arrive.forward);
        }
        if (!going && wasHere)
        {
            building = false;
            if (driving != null) GetOut();
            DreafulSpace.Abort();
            // back to the map, unless off to another far-away mode (that one puts you where it wants)
            bool elsewhere = boot != null && boot.Going == NetworkBootstrap.Lobby.Royale;
            if (!atHome && haveHome && !elsewhere) DreafulTeleport.To(homeFeet, Vector3.forward);
        }
        if (!going) onIsland = false;
        wasHere = going;

        // a new room: what was built in the last one goes
        if (runner != seenRunner)
        {
            seenRunner = runner;
            saidHello = false;
            ClearBuilt();
        }
        bool live = going && runner != null && runner.IsRunning && !boot.Joining;
        NetworkApe me = NetworkApe.Local;
        if (live && !saidHello && me != null && me.RoyReady)
        {
            saidHello = true;
            me.RPC_SbHello();
        }

        Mining(player);
        if (live && me != null && me.RoyReady)
        {
            Build(me, player);
            Cars(me, player);
        }
        else if (ghost != null)
        {
            ghost.SetActive(false);
        }
        RemoteCars();
        Hud(going);
    }

    private void FixedUpdate()
    {
        if (driving != null) DreafulKit.PutEyes(SeatEyes(driving));
    }

    private void LateUpdate()
    {
        if (driving != null) DreafulKit.PutEyes(SeatEyes(driving));
    }

    // ---------------------------------------------------------------- building

    private void Build(NetworkApe me, GorillaLocomotion.Player player)
    {
        if (DreafulKit.XRDown(XRNode.LeftHand, UnityEngine.XR.CommonUsages.secondaryButton) || DreafulKit.KeyDown(Key.Tab))
        {
            building = !building && driving == null;
            Say(building ? "BUILD MODE ON" : "BUILD MODE OFF");
        }
        if (!building || driving != null || DreafulSpace.Flying)
        {
            if (ghost != null) ghost.SetActive(false);
            return;
        }

        if (DreafulKit.XRDown(XRNode.RightHand, UnityEngine.XR.CommonUsages.secondaryButton)) typeIndex = (typeIndex + 1) % Types.Length;
        for (int i = 0; i < Types.Length; i++)
        {
            if (DreafulKit.KeyDown(Key.Digit1 + i)) typeIndex = i;
        }
        if (DreafulKit.KeyDown(Key.R)) turn += 45f;
        Vector2 rs = DreafulSticks.Read(XRNode.RightHand);
        if (Mathf.Abs(rs.x) > 0.7f && !stickTurned) { turn += 45f * Mathf.Sign(rs.x); stickTurned = true; }
        if (Mathf.Abs(rs.x) < 0.3f) stickTurned = false;

        PieceType type = Types[typeIndex];
        Vector3 pos;
        Quaternion rot;
        RaycastHit hit;
        bool aimed = Target(out hit);
        if (aimed)
        {
            rot = Quaternion.Euler(type.tilt, turn, 0f);
            Vector3 size = type.kind == KindCar ? type.size : (typeIndex == 7 ? new Vector3(6f, 0.2f, 6f) : type.size);
            pos = Snap(hit.point + hit.normal * Reach(rot, size, hit.normal));
            if (typeIndex == 7 || type.kind == KindCar) pos = Snap(hit.point);
            Ghost(pos, rot, typeIndex == 7 ? new Vector3(6f, 3.4f, 6f) : type.size, typeIndex == 7 || type.kind == KindCar);
        }
        else if (ghost != null)
        {
            ghost.SetActive(false);
            pos = Vector3.zero;
            rot = Quaternion.identity;
        }
        else
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
        }

        bool place = DreafulKit.XRDown(XRNode.RightHand, UnityEngine.XR.CommonUsages.primaryButton) || DreafulKit.MouseDown();
        if (place && aimed)
        {
            if (Mine() >= MostPiecesEach) { Say("YOU'VE BUILT THE MOST YOU CAN (" + MostPiecesEach + ")"); return; }
            if (typeIndex == 7) House(me, pos, turn);
            else if (type.kind == KindCar) Send(me, KindCar, pos, new Vector3(0f, turn, 0f), type.size, CarColours[Random.Range(0, CarColours.Length)]);
            else Send(me, type.kind, pos, rot.eulerAngles, type.size, type.colour);
            DreafulKit.Play(DreafulKit.Click, pos, 0.5f);
        }

        bool remove = DreafulKit.XRDown(XRNode.LeftHand, UnityEngine.XR.CommonUsages.primaryButton) || DreafulKit.KeyDown(Key.X);
        if (remove && aimed)
        {
            SandboxPiece sp = hit.collider.GetComponentInParent<SandboxPiece>();
            NetworkRunner runner = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.Runner : null;
            bool master = runner != null && runner.IsSharedModeMasterClient;
            if (sp == null) Say("THAT ISN'T A BUILT PIECE");
            else if (sp.id < 0) Say("THAT ONE CAN'T BE REMOVED");
            else if (Owner(sp.id) != MyTag() && !master) Say("YOU CAN ONLY REMOVE YOUR OWN PIECES");
            else me.RPC_SbRemove(sp.id);
        }
    }

    private bool Target(out RaycastHit best)
    {
        best = default(RaycastHit);
        Vector3 o, d;
        if (!DreafulKit.Aim(out o, out d)) return false;
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        float near = 14f;
        bool found = false;
        foreach (RaycastHit h in Physics.RaycastAll(o, d, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.collider.GetComponentInParent<NetworkApe>() != null) continue;
            if (h.distance < near) { near = h.distance; best = h; found = true; }
        }
        return found;
    }

    private static float Reach(Quaternion rot, Vector3 size, Vector3 normal)
    {
        Vector3 half = size * 0.5f;
        return Mathf.Abs(Vector3.Dot(rot * Vector3.right, normal)) * half.x
             + Mathf.Abs(Vector3.Dot(rot * Vector3.up, normal)) * half.y
             + Mathf.Abs(Vector3.Dot(rot * Vector3.forward, normal)) * half.z;
    }

    private static Vector3 Snap(Vector3 p)
    {
        return new Vector3(Mathf.Round(p.x * 4f) / 4f, Mathf.Round(p.y * 4f) / 4f, Mathf.Round(p.z * 4f) / 4f);
    }

    private void Ghost(Vector3 pos, Quaternion rot, Vector3 size, bool fromFloor)
    {
        if (ghost == null)
        {
            ghost = new GameObject("BuildGhost");
            Material m = DreafulKit.Unlit(new Color(0.4f, 1f, 0.5f));
            for (int i = 0; i < 12; i++) DreafulKit.Box(ghost.transform, Vector3.zero, Vector3.one, m, false);
        }
        ghost.SetActive(true);
        ghost.transform.SetPositionAndRotation(fromFloor ? pos + rot * Vector3.up * size.y * 0.5f : pos, rot);
        // twelve thin edges of the box
        float w = 0.03f;
        int n = 0;
        for (int a = 0; a < 3; a++)
        {
            for (int s1 = -1; s1 <= 1; s1 += 2)
            {
                for (int s2 = -1; s2 <= 1; s2 += 2)
                {
                    Transform e = ghost.transform.GetChild(n++);
                    Vector3 p = Vector3.zero, sc = Vector3.one * w;
                    if (a == 0) { p = new Vector3(0f, s1 * size.y / 2f, s2 * size.z / 2f); sc.x = size.x; }
                    if (a == 1) { p = new Vector3(s1 * size.x / 2f, 0f, s2 * size.z / 2f); sc.y = size.y; }
                    if (a == 2) { p = new Vector3(s1 * size.x / 2f, s2 * size.y / 2f, 0f); sc.z = size.z; }
                    e.localPosition = p;
                    e.localScale = sc;
                }
            }
        }
    }

    // A whole little house: floor, four walls with a door and a window, and a pitched roof.
    private void House(NetworkApe me, Vector3 at, float yaw)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Color wall = new Color(0.92f, 0.86f, 0.74f);
        Color trim = new Color(0.45f, 0.3f, 0.2f);
        Color roof = new Color(0.68f, 0.2f, 0.16f);
        Color glass = new Color(0.6f, 0.85f, 1f);
        Vector3 up = Vector3.up;
        void Part(Vector3 local, Vector3 size, Color c, float tilt = 0f, byte kind = KindBox)
        {
            Send(me, kind, at + q * local, (q * Quaternion.Euler(tilt, 0f, 0f)).eulerAngles, size, c);
        }
        Part(up * 0.1f, new Vector3(6f, 0.2f, 6f), trim);
        Part(new Vector3(0f, 1.6f, 2.9f), new Vector3(6f, 3f, 0.2f), wall);                  // back
        Part(new Vector3(2.9f, 1.6f, 0f), new Vector3(0.2f, 3f, 5.6f), wall);                // sides
        Part(new Vector3(-2.9f, 1.6f, -1.7f), new Vector3(0.2f, 3f, 2.2f), wall);
        Part(new Vector3(-2.9f, 1.6f, 1.7f), new Vector3(0.2f, 3f, 2.2f), wall);
        Part(new Vector3(-2.9f, 0.6f, 0f), new Vector3(0.2f, 1f, 1.2f), wall);
        Part(new Vector3(-2.9f, 2.6f, 0f), new Vector3(0.2f, 1f, 1.2f), wall);
        Part(new Vector3(-2.9f, 1.6f, 0f), new Vector3(0.08f, 1f, 1.2f), glass, 0f, KindGlass);  // window
        Part(new Vector3(-1.85f, 1.6f, -2.9f), new Vector3(2.3f, 3f, 0.2f), wall);           // front, with a door gap
        Part(new Vector3(1.85f, 1.6f, -2.9f), new Vector3(2.3f, 3f, 0.2f), wall);
        Part(new Vector3(0f, 2.75f, -2.9f), new Vector3(1.4f, 0.7f, 0.2f), wall);
        Part(new Vector3(0f, 4f, -1.55f), new Vector3(6.6f, 0.16f, 3.6f), roof, 36f);
        Part(new Vector3(0f, 4f, 1.55f), new Vector3(6.6f, 0.16f, 3.6f), roof, -36f);
        Part(new Vector3(0f, 3.45f, 2.9f), new Vector3(6f, 0.9f, 0.2f), wall);
        Part(new Vector3(0f, 3.45f, -2.9f), new Vector3(6f, 0.9f, 0.2f), wall);
        Say("HOUSE BUILT");
    }

    private void Send(NetworkApe me, byte kind, Vector3 pos, Vector3 euler, Vector3 size, Color c)
    {
        int id = (MyTag() << 20) | (++counter & 0xFFFFF);
        me.RPC_SbPlace(id, kind, pos, euler, size, Pack(c));
    }

    private static int MyTag()
    {
        NetworkApe me = NetworkApe.Local;
        return me != null ? (me.Owner.PlayerId & 0x3FF) : 0;
    }

    private static int Owner(int id) { return (id >> 20) & 0x3FF; }

    private int Mine()
    {
        int tag = MyTag(), n = 0;
        foreach (KeyValuePair<int, Piece> kv in pieces) if (kv.Key >= 0 && Owner(kv.Key) == tag) n++;
        return n;
    }

    public static int Pack(Color c)
    {
        Color32 k = c;
        return (k.r << 24) | (k.g << 16) | (k.b << 8) | k.a;
    }

    public static Color Unpack(int v)
    {
        return new Color32((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static void PlaceHere(int id, byte kind, Vector3 pos, Vector3 euler, Vector3 size, int colour)
    {
        if (Instance != null) Instance.Place(id, kind, pos, euler, size, colour);
    }

    private void Place(int id, byte kind, Vector3 pos, Vector3 euler, Vector3 size, int colour)
    {
        if (world == null) Build();
        Piece p;
        if (pieces.TryGetValue(id, out p))
        {
            // known already (a resend): just put it where it's said to be
            if (p.car != null && p.car.driver < 0) { p.car.root.position = pos; p.car.yaw = euler.y; p.car.root.rotation = Quaternion.Euler(0f, euler.y, 0f); p.car.netPos = pos; p.car.netYaw = euler.y; }
            return;
        }
        if (pieces.Count >= 4000) return;
        p = new Piece { id = id, kind = kind, pos = pos, euler = euler, size = size, colour = colour };
        Color c = Unpack(colour);
        if (kind == KindCar)
        {
            p.car = MakeCar(id, pos, euler.y, c);
            p.go = p.car.root.gameObject;
        }
        else
        {
            Material m = kind == KindGlass ? GlassMaterial(c) : DreafulKit.Lit(c);
            p.go = DreafulKit.Shape(world, DreafulKit.Cube, Vector3.zero, size, m, Quaternion.identity, true, layer);
            p.go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            p.go.name = "Built" + id;
            p.go.AddComponent<SandboxPiece>().id = id;
        }
        pieces[id] = p;
    }

    private static Material glassMat;

    private static Material GlassMaterial(Color c)
    {
        if (glassMat == null)
        {
            glassMat = new Material(DreafulKit.Lit(c));
            if (glassMat.HasProperty("_Smoothness")) glassMat.SetFloat("_Smoothness", 0.95f);
            if (glassMat.HasProperty("_Metallic")) glassMat.SetFloat("_Metallic", 0.3f);
        }
        return glassMat;
    }

    public static void RemoveHere(int id)
    {
        if (Instance == null) return;
        Piece p;
        if (!Instance.pieces.TryGetValue(id, out p)) return;
        if (p.car != null && Instance.driving == p.car) Instance.GetOut();
        if (p.go != null)
        {
            DreafulGoreFx.Burst(p.go.transform.position, Unpack(p.colour), 6, 2f, 1f, 0.12f);
            Destroy(p.go);
        }
        Instance.pieces.Remove(id);
    }

    public static void HelloHere(NetworkApe from)
    {
        if (Instance == null || from == null || from == NetworkApe.Local) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner == null || !runner.IsSharedModeMasterClient) return;
        Instance.StartCoroutine(Instance.SendAll());
    }

    // The master client sends everything built so far (a few a frame), so latecomers see it.
    private IEnumerator SendAll()
    {
        List<Piece> all = new List<Piece>(pieces.Values);
        int sent = 0;
        foreach (Piece p in all)
        {
            NetworkApe me = NetworkApe.Local;
            if (me == null || !me.RoyReady) yield break;
            if (p.go == null) continue;
            Vector3 pos = p.car != null ? p.car.root.position : p.pos;
            Vector3 euler = p.car != null ? new Vector3(0f, p.car.yaw, 0f) : p.euler;
            me.RPC_SbPlace(p.id, p.kind, pos, euler, p.size, p.colour);
            if (p.car != null && p.car.driver >= 0) me.RPC_SbSeat(p.id, p.car.driver);
            if (++sent % 12 == 0) yield return null;
        }
    }

    private void ClearBuilt()
    {
        if (driving != null) GetOut();
        List<int> drop = new List<int>();
        foreach (KeyValuePair<int, Piece> kv in pieces) if (kv.Key >= 0) drop.Add(kv.Key);
        foreach (int id in drop)
        {
            if (pieces[id].go != null) Destroy(pieces[id].go);
            pieces.Remove(id);
        }
        foreach (KeyValuePair<int, Piece> kv in pieces) if (kv.Value.car != null) kv.Value.car.driver = -1;
    }

    // ---------------------------------------------------------------- cars

    private Car MakeCar(int id, Vector3 pos, float yaw, Color colour)
    {
        Transform root = new GameObject("Car" + id).transform;
        root.SetParent(world, true);
        root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        root.gameObject.AddComponent<SandboxPiece>().id = id;
        Material paint = DreafulKit.Lit(colour);
        Material dark = DreafulKit.Lit(new Color(0.08f, 0.08f, 0.1f));
        Material window = DreafulKit.Lit(new Color(0.2f, 0.3f, 0.4f));
        Material lamp = DreafulKit.Unlit(new Color(1f, 0.95f, 0.7f));
        Material tail = DreafulKit.Unlit(new Color(1f, 0.1f, 0.1f));
        DreafulKit.Box(root, new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 0.55f, 3.7f), paint, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(0f, 1.12f, -0.25f), new Vector3(1.6f, 0.5f, 1.9f), window, false);
        DreafulKit.Box(root, new Vector3(0f, 1.4f, -0.25f), new Vector3(1.62f, 0.08f, 1.92f), paint, false);
        DreafulKit.Box(root, new Vector3(0.6f, 0.65f, 1.86f), new Vector3(0.3f, 0.15f, 0.05f), lamp, false);
        DreafulKit.Box(root, new Vector3(-0.6f, 0.65f, 1.86f), new Vector3(0.3f, 0.15f, 0.05f), lamp, false);
        DreafulKit.Box(root, new Vector3(0.6f, 0.65f, -1.86f), new Vector3(0.3f, 0.12f, 0.05f), tail, false);
        DreafulKit.Box(root, new Vector3(-0.6f, 0.65f, -1.86f), new Vector3(0.3f, 0.12f, 0.05f), tail, false);
        Transform[] wheels = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 at = new Vector3(i % 2 == 0 ? -0.95f : 0.95f, 0.38f, i < 2 ? 1.25f : -1.2f);
            Transform hub = new GameObject("Wheel").transform;
            hub.SetParent(root, false);
            hub.localPosition = at;
            DreafulKit.Shape(hub, DreafulKit.Cylinder, Vector3.zero, new Vector3(0.76f, 0.13f, 0.76f), dark, Quaternion.Euler(0f, 0f, 90f), false);
            DreafulKit.Box(hub, Vector3.zero, new Vector3(0.28f, 0.3f, 0.08f), DreafulKit.Lit(new Color(0.75f, 0.75f, 0.8f)), false);
            wheels[i] = hub;
        }
        return new Car { id = id, root = root, wheels = wheels, yaw = yaw, netPos = pos, netYaw = yaw };
    }

    private static Vector3 SeatEyes(Car car)
    {
        return car.root.position + car.root.rotation * new Vector3(-0.38f, 1.42f, -0.2f);
    }

    private void Cars(NetworkApe me, GorillaLocomotion.Player player)
    {
        bool button = (!building && DreafulKit.XRDown(XRNode.RightHand, UnityEngine.XR.CommonUsages.primaryButton)) || DreafulKit.KeyDown(Key.V);
        if (button)
        {
            if (driving != null)
            {
                me.RPC_SbSeat(driving.id, -1);
                GetOut();
            }
            else
            {
                Car near = null;
                float best = 2.4f;
                Vector3 eyes = player.headCollider.transform.position;
                foreach (Piece p in pieces.Values)
                {
                    if (p.car == null || p.car.driver >= 0) continue;
                    float d = Vector3.Distance(eyes, SeatEyes(p.car));
                    if (d < best) { best = d; near = p.car; }
                }
                if (near != null)
                {
                    me.RPC_SbSeat(near.id, me.Owner.PlayerId);
                    driving = near;
                    Solid(near, false);
                    DreafulKit.Hold(true);
                    building = false;
                    Say("DRIVING - LEFT STICK / WASD.  A / V TO GET OUT");
                }
            }
        }
        if (driving == null) return;
        if (driving.root == null) { GetOut(); return; }
        Drive(me, driving);
    }

    private void Drive(NetworkApe me, Car car)
    {
        float dt = Time.deltaTime;
        Vector2 stick = DreafulSticks.Read(XRNode.LeftHand);
        if (DreafulKit.Desktop)
        {
            stick.y = (DreafulKit.Key(Key.W) || DreafulKit.Key(Key.UpArrow) ? 1f : 0f) - (DreafulKit.Key(Key.S) || DreafulKit.Key(Key.DownArrow) ? 1f : 0f);
            stick.x = (DreafulKit.Key(Key.D) ? 1f : 0f) - (DreafulKit.Key(Key.A) ? 1f : 0f);
        }
        float throttle = stick.y;
        if (Mathf.Abs(throttle) > 0.1f) car.speed += throttle * 9f * dt;
        else car.speed = Mathf.MoveTowards(car.speed, 0f, 5f * dt);
        car.speed = Mathf.Clamp(car.speed, -6f, 18f);
        car.yaw += stick.x * 75f * dt * Mathf.Clamp(car.speed / 4f, -1f, 1f);
        Quaternion q = Quaternion.Euler(0f, car.yaw, 0f);
        Vector3 forward = q * Vector3.forward;
        Vector3 pos = car.root.position;
        float move = car.speed * dt;
        RaycastHit hit;
        if (Mathf.Abs(move) > 1e-4f && CastSkip(pos + Vector3.up * 0.8f, 0.7f, forward * Mathf.Sign(move), Mathf.Abs(move) + 1.3f, car, out hit))
        {
            if (Mathf.Abs(car.speed) > 6f) DreafulKit.Play(DreafulKit.Chunk, hit.point, 0.8f);
            car.speed = -car.speed * 0.25f;
            move = 0f;
        }
        Vector3 next = pos + forward * move;
        float ground;
        if (GroundSkip(next, car, out ground)) next.y = Mathf.Lerp(next.y, ground, Mathf.Clamp01(dt * 12f));
        else next.y -= 9f * dt;
        car.root.SetPositionAndRotation(next, q);
        Spin(car, car.speed);
        if (Time.time - car.lastSend > 1f / 15f)
        {
            car.lastSend = Time.time;
            me.RPC_SbCar(car.id, next, car.yaw, car.speed);
        }
    }

    private bool CastSkip(Vector3 from, float radius, Vector3 dir, float dist, Car car, out RaycastHit best)
    {
        best = default(RaycastHit);
        bool found = false;
        float near = dist;
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        foreach (RaycastHit h in Physics.SphereCastAll(from, radius, dir, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(car.root)) continue;
            if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.collider.GetComponentInParent<NetworkApe>() != null) continue;
            if (h.distance <= 0f) continue;
            if (Vector3.Dot(h.normal, Vector3.up) > 0.6f) continue;   // ramps and floors aren't walls
            if (h.distance < near) { near = h.distance; best = h; found = true; }
        }
        return found;
    }

    private bool GroundSkip(Vector3 at, Car car, out float y)
    {
        y = at.y;
        float near = 10f;
        bool found = false;
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 1.6f, Vector3.down, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(car.root)) continue;
            if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.distance < near) { near = h.distance; y = h.point.y; found = true; }
        }
        return found;
    }

    private static void Spin(Car car, float speed)
    {
        foreach (Transform w in car.wheels)
        {
            if (w != null) w.Rotate(Vector3.right, speed / 0.38f * Mathf.Rad2Deg * Time.deltaTime, Space.Self);
        }
    }

    private void GetOut()
    {
        Car car = driving;
        driving = null;
        DreafulKit.Hold(false);
        if (car != null && car.root != null)
        {
            Solid(car, true);
            Vector3 side = car.root.position + car.root.rotation * new Vector3(-2.2f, 0f, 0f);
            DreafulTeleport.To(DreafulTeleport.FloorUnder(side + Vector3.up * 2f, 6f), car.root.forward);
            car.driver = -1;
            car.speed = 0f;
        }
    }

    // the driver's own car doesn't push them about (others can still stand on it)
    private static void Solid(Car car, bool on)
    {
        if (car.root == null) return;
        foreach (Collider c in car.root.GetComponentsInChildren<Collider>()) c.enabled = on;
    }

    private void RemoteCars()
    {
        foreach (Piece p in pieces.Values)
        {
            Car car = p.car;
            if (car == null || car == driving || car.root == null || car.driver < 0) continue;
            float k = Mathf.Clamp01(Time.deltaTime * 10f);
            car.root.position = Vector3.Lerp(car.root.position, car.netPos, k);
            car.yaw = Mathf.LerpAngle(car.yaw, car.netYaw, k);
            car.root.rotation = Quaternion.Euler(0f, car.yaw, 0f);
            Spin(car, car.netSpeed);
        }
    }

    public static void CarHere(int id, Vector3 pos, float yaw, float speed)
    {
        Piece p;
        if (Instance == null || !Instance.pieces.TryGetValue(id, out p) || p.car == null || p.car == Instance.driving) return;
        p.car.netPos = pos;
        p.car.netYaw = yaw;
        p.car.netSpeed = speed;
    }

    public static void SeatHere(int id, int driver)
    {
        Piece p;
        if (Instance == null || !Instance.pieces.TryGetValue(id, out p) || p.car == null) return;
        Car car = p.car;
        NetworkApe me = NetworkApe.Local;
        int mine = me != null && me.RoyReady ? me.Owner.PlayerId : -2;
        if (Instance.driving == car && driver != mine && driver >= 0)
        {
            // two got in at once: the lower player number keeps it
            if (driver < mine) { Instance.GetOut(); Say("SOMEONE ELSE GOT IN FIRST"); }
            else return;
        }
        car.driver = driver;
        if (driver < 0) { car.netSpeed = 0f; car.netPos = car.root.position; car.netYaw = car.yaw; }
    }

    // ---------------------------------------------------------------- mining

    // Registers an ore rock (in a fixed order on every player's game, so the numbers match).
    public static int AddOre(Transform parent, Vector3 pos, int tier, float scale = 1f)
    {
        Ore ore = new Ore { pos = pos, radius = 0.75f * scale, tier = tier, hp = OreHits[tier] };
        GameObject go = new GameObject("Ore" + ores.Count);
        go.transform.SetParent(parent, true);
        go.transform.position = pos;
        int l = DreafulKit.WalkLayer();
        Color rockColour = tier >= 3 ? (tier == 3 ? new Color(0.55f, 0.55f, 0.58f) : new Color(0.45f, 0.2f, 0.12f)) : new Color(0.35f, 0.33f, 0.32f);
        DreafulKit.Shape(go.transform, DreafulKit.Cube, Vector3.zero, Vector3.one * 1.1f * scale, DreafulKit.Lit(rockColour), Quaternion.Euler(20f, 35f, 10f), true, l);
        System.Random rng = new System.Random(ores.Count * 31 + 7);
        Material glow = DreafulKit.Unlit(OreColour[tier]);
        for (int i = 0; i < 5; i++)
        {
            Vector3 dir = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 0.8f + 0.2f, (float)rng.NextDouble() * 2 - 1).normalized;
            DreafulKit.Shape(go.transform, DreafulKit.Cube, dir * 0.55f * scale, new Vector3(0.14f, 0.38f, 0.14f) * scale, glow,
                Quaternion.FromToRotation(Vector3.up, dir), false);
        }
        ore.go = go;
        ores.Add(ore);
        return ores.Count - 1;
    }

    private void Mining(GorillaLocomotion.Player player)
    {
        float now = Time.time;
        foreach (Ore ore in ores)
        {
            if (ore.broken && now >= ore.back)
            {
                ore.broken = false;
                ore.hp = OreHits[ore.tier];
                if (ore.go != null) ore.go.SetActive(true);
            }
        }
        Transform lh = player.leftHandFollower, rh = player.rightHandFollower;
        if (lh == null || rh == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-3f);
        float ls = (lh.position - lastLeft).magnitude / dt;
        float rsp = (rh.position - lastRight).magnitude / dt;
        lastLeft = lh.position;
        lastRight = rh.position;
        if (now < nextPunch) return;

        Vector3 o = Vector3.zero, d = Vector3.forward;
        bool click = DreafulKit.MouseDown() && !building && DreafulKit.Aim(out o, out d);
        for (int i = 0; i < ores.Count; i++)
        {
            Ore ore = ores[i];
            if (ore.broken || ore.go == null) continue;
            float reach = ore.radius + 0.25f;
            bool hit = (Vector3.Distance(lh.position, ore.pos) < reach && ls > 1.6f)
                    || (Vector3.Distance(rh.position, ore.pos) < reach && rsp > 1.6f);
            if (!hit && click)
            {
                Vector3 to = ore.pos - o;
                float along = Vector3.Dot(to, d);
                hit = along > 0f && along < 4f && (to - d * along).magnitude < ore.radius;
            }
            if (!hit) continue;
            nextPunch = now + 0.22f;
            Strike(i, ore);
            break;
        }
    }

    private void Strike(int index, Ore ore)
    {
        ore.hp--;
        DreafulKit.Play(DreafulKit.Chunk, ore.pos, 0.7f);
        DreafulKit.Buzz(XRNode.LeftHand, 0.5f, 0.05f);
        DreafulKit.Buzz(XRNode.RightHand, 0.5f, 0.05f);
        DreafulGoreFx.Burst(ore.pos + Vector3.up * 0.4f, OreColour[ore.tier], 5, 3f, 1f, 0.07f, true);
        if (ore.hp > 0) return;
        Break(ore);
        int pay = OrePay[ore.tier];
        // the server pays for the rock by its tier (CloudScript "Mine"); it shows here at once
        if (DreafulCloud.HasBank) Coins.Mined(ore.tier, pay);
        else Coins.AddBoltsHere(pay);
        Say("+" + pay + " BOLTS (" + OreName[ore.tier] + ")    YOU HAVE " + Coins.BoltsText);
        DreafulKit.Play(DreafulKit.Ding, ore.pos, 0.6f);
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.RoyReady) me.RPC_SbOre(index);
    }

    private static void Break(Ore ore)
    {
        ore.broken = true;
        ore.back = Time.time + 60f;
        if (ore.go != null) ore.go.SetActive(false);
        DreafulGoreFx.Burst(ore.pos, new Color(0.35f, 0.33f, 0.32f), 10, 4f, 1.6f, 0.16f);
    }

    public static void OreHere(int index)
    {
        if (index < 0 || index >= ores.Count || ores[index].broken) return;
        Break(ores[index]);
    }

    // ---------------------------------------------------------------- the island

    private void Build()
    {
        layer = DreafulKit.WalkLayer();
        world = new GameObject("DreafulSandbox_World").transform;
        world.position = Origin;
        DontDestroyOnLoad(world.gameObject);

        Material grass = DreafulKit.Lit(new Color(0.32f, 0.62f, 0.28f));
        Material sand = DreafulKit.Lit(new Color(0.9f, 0.82f, 0.6f));
        Material road = DreafulKit.Lit(new Color(0.18f, 0.18f, 0.2f));
        Material paint = DreafulKit.Unlit(new Color(1f, 0.95f, 0.6f));
        Material water = DreafulKit.Lit(new Color(0.15f, 0.45f, 0.75f));
        Material rock = DreafulKit.Lit(new Color(0.45f, 0.42f, 0.4f));
        Material trunk = DreafulKit.Lit(new Color(0.45f, 0.3f, 0.18f));
        Material leaf = DreafulKit.Lit(new Color(0.2f, 0.5f, 0.22f));

        // ground, beach, sea and the walls at the edge of the world
        DreafulKit.Box(world, new Vector3(0f, -1f, 0f), new Vector3(Half * 2f, 2f, Half * 2f), grass, true, 0f, layer);
        DreafulKit.Box(world, new Vector3(0f, -1.1f, 0f), new Vector3(Half * 2f + 16f, 2f, Half * 2f + 16f), sand, true, 0f, layer);
        DreafulKit.Box(world, new Vector3(0f, -2.4f, 0f), new Vector3(900f, 0.5f, 900f), water, true, 0f, layer);
        for (int s = 0; s < 4; s++)
        {
            Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
            DreafulKit.Wall(world, q * new Vector3(0f, 150f, Half + 30f), new Vector3(Half * 2f + 62f, 320f, 2f), layer, s * 90f);
        }

        // a road loop for the cars
        float r = 62f;
        for (int s = 0; s < 4; s++)
        {
            Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
            DreafulKit.Box(world, q * new Vector3(0f, 0.02f, r), new Vector3(r * 2f + 8f, 0.04f, 8f), road, true, s * 90f, layer);
            for (int k = -7; k <= 7; k++) DreafulKit.Box(world, q * new Vector3(k * 8f, 0.05f, r), new Vector3(3f, 0.02f, 0.25f), paint, false, s * 90f);
        }
        for (int i = 0; i < 3; i++)
        {
            Place(-(i + 1), KindCar, Origin + new Vector3(-8f + i * 8f, 0.1f, -r), new Vector3(0f, 90f, 0f), Types[8].size, Pack(CarColours[i]));
        }

        // the plaza you arrive in
        DreafulKit.Box(world, new Vector3(0f, 0.05f, -40f), new Vector3(20f, 0.1f, 14f), DreafulKit.Lit(new Color(0.75f, 0.74f, 0.7f)), true, 0f, layer);
        GameObject a = new GameObject("SandboxArrive");
        a.transform.SetParent(world, false);
        a.transform.localPosition = new Vector3(0f, 0.1f, -42f);
        arrive = a.transform;
        DreafulKit.Box(world, new Vector3(0f, 3f, -34f), new Vector3(9f, 2.2f, 0.3f), DreafulKit.Lit(new Color(0.2f, 0.22f, 0.3f)), true, 0f, layer);
        DreafulKit.Text(world, Origin + new Vector3(0f, 3.4f, -34.2f), Vector3.back, "SANDBOX", 0.9f, new Color(0.4f, 1f, 0.5f));
        DreafulKit.Text(world, Origin + new Vector3(0f, 2.5f, -34.2f), Vector3.back,
            DreafulKit.Desktop ? "TAB BUILD  1-9 PIECE  CLICK PLACE  X REMOVE  R TURN  V CAR  G JETPACK  B FLIP"
                               : "Y BUILD  A PLACE  B PIECE  X REMOVE  STICK TURN  A CAR  L-TRIGGER JETPACK", 0.22f, Color.white);

        // the quarry: rocks to climb and ore to mine
        Vector3 quarry = new Vector3(48f, 0f, 30f);
        System.Random rng = new System.Random(4242);
        for (int i = 0; i < 14; i++)
        {
            Vector3 p = quarry + new Vector3((float)rng.NextDouble() * 30f - 15f, 0f, (float)rng.NextDouble() * 30f - 15f);
            float h = 1.5f + (float)rng.NextDouble() * 5f;
            DreafulKit.Box(world, p + Vector3.up * h * 0.5f, new Vector3(3f + (float)rng.NextDouble() * 4f, h, 3f + (float)rng.NextDouble() * 4f), rock, true, (float)rng.NextDouble() * 90f, layer);
        }
        DreafulKit.Text(world, Origin + quarry + new Vector3(0f, 9f, -18f), Vector3.back, "QUARRY - PUNCH THE ORE FOR BOLTS", 0.6f, new Color(1f, 0.8f, 0.3f));
        for (int i = 0; i < 12; i++)
        {
            float ang = i * 30f * Mathf.Deg2Rad;
            Vector3 p = quarry + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (8f + (i % 3) * 5f);
            AddOre(world, Origin + p + Vector3.up * 0.55f, i % 7 == 0 ? 2 : (i % 3 == 0 ? 1 : 0));
        }

        // trees
        for (int i = 0; i < 40; i++)
        {
            Vector3 p = new Vector3((float)rng.NextDouble() * 2f - 1f, 0f, (float)rng.NextDouble() * 2f - 1f) * (Half - 6f);
            if (Mathf.Abs(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) - r) < 7f) continue;           // not on the road
            if ((p - quarry).magnitude < 22f || (p - new Vector3(0f, 0f, -40f)).magnitude < 14f) continue;
            if ((p - DreafulCasino.Spot).magnitude < 14f || (p - DreafulSpace.PadSpot).magnitude < 16f) continue;
            float h = 3f + (float)rng.NextDouble() * 3f;
            DreafulKit.Box(world, p + Vector3.up * h * 0.5f, new Vector3(0.5f, h, 0.5f), trunk, true, 0f, layer);
            DreafulKit.Box(world, p + Vector3.up * (h + 0.8f), new Vector3(3f, 2f, 3f), leaf, true, (float)rng.NextDouble() * 90f, layer);
        }

        DreafulCasino.Build(world);
        DreafulSpace.Build(world);
    }

    // ---------------------------------------------------------------- what you see

    private void Hud(bool here)
    {
        Camera cam = Camera.main;
        if (cam != hudCam || hud == null)
        {
            if (hud != null) Destroy(hud.gameObject);
            hud = null;
            hudCam = cam;
            if (cam == null) return;
            hud = DreafulKit.HudText(cam, new Vector3(0f, -0.13f, 0.6f), 0.02f);
        }
        string text = "";
        if (here && building) text = "BUILDING: " + Types[typeIndex].name + "   (" + Mine() + "/" + MostPiecesEach + ")";
        if (Time.time < messageTill) text = message + (text.Length > 0 ? "\n" + text : "");
        hud.text = text;
        hud.gameObject.SetActive(text.Length > 0);
    }
}

// Marks a built piece (or car) with its id, so it can be found from a collider.
public class SandboxPiece : MonoBehaviour
{
    public int id;
}
