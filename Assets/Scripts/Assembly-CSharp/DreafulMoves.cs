// DreafulApes: extra moves.
//
// FLIPS (anywhere): click the right stick (VR) or press B (desktop) for a backflip; click the left
// stick or press N for a front flip. You need to be standing on something.
//
// JETPACK (in the SANDBOX lobby, and on the Moon and Mars): hold the left trigger (VR) or G
// (desktop) to fly; the left stick / WASD steers. It runs on fuel that refills, faster on the
// ground. Everyone sees your flames (NetworkApe.Jetting).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class DreafulMoves : MonoBehaviour
{
    public static DreafulMoves Instance { get; private set; }

    public static bool FlipsOn = true;
    public static bool JetpackOn = true;
    public static float FlipSeconds = 0.62f;
    public static float FlipUp = 5.4f;
    public static float FuelSeconds = 3.5f;
    public static float JetLift = 9f;
    public static float JetSteer = 7f;
    public static float JetTopSpeed = 10f;

    private bool flipping;
    private float flipStarted;
    private float flipTurned;
    private float flipWay;
    private Quaternion flipFrom;

    private float fuel;
    private bool jetting;
    private readonly Dictionary<NetworkApe, GameObject> flames = new Dictionary<NetworkApe, GameObject>();
    private AudioClip roar;
    private TextMesh fuelText;
    private Camera fuelCam;

    public static bool Busy { get { return Instance != null && Instance.flipping; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("DreafulMoves");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DreafulMoves>();
        Instance.fuel = FuelSeconds;
    }

    private static bool Stuck
    {
        get
        {
            return (KillCam.Local != null && KillCam.Local.Busy) || MonsterPlayer.IsMonster || DreafulFreecam.On || DreafulSandbox.Seated;
        }
    }

    public static bool JetpackAllowed
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return JetpackOn && boot != null && boot.Going == NetworkBootstrap.Lobby.Sandbox;
        }
    }

    private void Update()
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null || player.headCollider == null) return;

        if (FlipsOn && !flipping && !Stuck)
        {
            bool back = DreafulKit.XRDown(XRNode.RightHand, UnityEngine.XR.CommonUsages.primary2DAxisClick) || DreafulKit.KeyDown(Key.B);
            bool front = DreafulKit.XRDown(XRNode.LeftHand, UnityEngine.XR.CommonUsages.primary2DAxisClick) || DreafulKit.KeyDown(Key.N);
            if ((back || front) && DreafulKit.Grounded()) StartFlip(player, back ? -1f : 1f);
        }

        bool want = JetpackAllowed && !Stuck && !flipping
            && (DreafulKit.XRAxis(XRNode.LeftHand, UnityEngine.XR.CommonUsages.trigger) > 0.6f || DreafulKit.Key(Key.G));
        jetting = want && fuel > 0f;
        if (jetting) fuel = Mathf.Max(0f, fuel - Time.deltaTime);
        else fuel = Mathf.Min(FuelSeconds, fuel + Time.deltaTime * (DreafulKit.Grounded(2.2f) ? 1.4f : 0.35f));
        if (jetting) DreafulKit.Buzz(XRNode.LeftHand, 0.15f, 0.03f);

        NetworkApe me = NetworkApe.Local;
        if (me != null && me.RoyReady) me.Jetting = jetting;

        Flames();
        FuelHud();
    }

    private void LateUpdate()
    {
        if (!flipping) return;
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        Transform head = DreafulKit.Head;
        if (player == null || head == null) { flipping = false; return; }
        float t = Mathf.Clamp01((Time.time - flipStarted) / FlipSeconds);
        // ease in and out, so the turn is quickest at the top
        float want = 360f * (t * t * (3f - 2f * t));
        float step = want - flipTurned;
        flipTurned = want;
        Transform root = player.transform;
        Vector3 pivot = head.position;
        Vector3 axis = Vector3.Cross(Vector3.up, Flat(head.forward)).normalized;
        if (axis.sqrMagnitude < 0.5f) axis = head.right;
        root.RotateAround(pivot, axis * flipWay, step);   // +right pitches forward (front flip), -right backward
        Rigidbody rb = DreafulKit.Body;
        if (t >= 1f)
        {
            flipping = false;
            // land exactly the way you started, upright
            Vector3 eyes = head.position;
            root.rotation = flipFrom;
            DreafulKit.PutEyes(eyes);
            if (rb != null) rb.rotation = root.rotation;
            player.InitializeValues();
            return;
        }
        if (rb != null) { rb.position = root.position; rb.rotation = root.rotation; }
    }

    private void FixedUpdate()
    {
        if (!jetting) return;
        Rigidbody rb = DreafulKit.Body;
        Transform head = DreafulKit.Head;
        if (rb == null || rb.isKinematic || head == null) return;
        Vector2 stick = DreafulSticks.Read(XRNode.LeftHand);
        Quaternion yaw = Quaternion.LookRotation(Flat(head.forward), Vector3.up);
        Vector3 steer = yaw * new Vector3(stick.x, 0f, stick.y) * JetSteer;
        float g = -Physics.gravity.y;
        rb.AddForce(Vector3.up * (g + JetLift) + steer, ForceMode.Acceleration);
        Vector3 v = rb.linearVelocity;
        if (v.y > JetTopSpeed) v.y = JetTopSpeed;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (flat.magnitude > JetTopSpeed) flat = flat.normalized * JetTopSpeed;
        rb.linearVelocity = new Vector3(flat.x, v.y, flat.z);
    }

    private void StartFlip(GorillaLocomotion.Player player, float way)
    {
        flipping = true;
        flipStarted = Time.time;
        flipTurned = 0f;
        flipWay = way;
        flipFrom = player.transform.rotation;
        Rigidbody rb = DreafulKit.Body;
        Transform head = DreafulKit.Head;
        if (rb != null && !rb.isKinematic && head != null)
        {
            rb.linearVelocity = Vector3.up * FlipUp + Flat(head.forward) * (1.6f * way);
        }
        DreafulKit.Play(DreafulKit.Click, head != null ? head.position : Vector3.zero, 0.4f);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    // ---------------------------------------------------------------- flames everyone sees

    private void Flames()
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.head == null) continue;
            bool on = ape.RoyReady && ape.Jetting;
            GameObject f;
            flames.TryGetValue(ape, out f);
            if (on && f == null)
            {
                f = MakeFlame();
                flames[ape] = f;
            }
            if (f == null) continue;
            if (f.activeSelf != on) f.SetActive(on);
            if (!on) continue;
            Vector3 back = Flat(ape.head.forward);
            f.transform.position = ape.head.position - back * 0.28f - Vector3.up * 0.55f;
            f.transform.rotation = Quaternion.LookRotation(back, Vector3.up);
            float flicker = 0.75f + 0.5f * Mathf.PerlinNoise(Time.time * 18f, (ape.GetHashCode() & 1023) * 0.37f);
            for (int i = 0; i < f.transform.childCount; i++)
            {
                Transform c = f.transform.GetChild(i);
                if (c.name == "Flame") c.localScale = new Vector3(0.09f, 0.22f * flicker, 0.09f);
            }
        }
        List<NetworkApe> gone = null;
        foreach (KeyValuePair<NetworkApe, GameObject> kv in flames)
        {
            if (kv.Key != null && NetworkApe.All.Contains(kv.Key)) continue;
            if (gone == null) gone = new List<NetworkApe>();
            gone.Add(kv.Key);
        }
        if (gone != null)
        {
            foreach (NetworkApe a in gone)
            {
                if (flames[a] != null) Destroy(flames[a]);
                flames.Remove(a);
            }
        }
    }

    private GameObject MakeFlame()
    {
        GameObject root = new GameObject("Jetpack");
        Material metal = DreafulKit.Lit(new Color(0.55f, 0.58f, 0.62f));
        Material fire = DreafulKit.Unlit(new Color(1f, 0.55f, 0.1f));
        for (int s = -1; s <= 1; s += 2)
        {
            DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0.09f * s, 0.25f, 0f), new Vector3(0.1f, 0.18f, 0.1f), metal, Quaternion.identity, false);
            GameObject flame = DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0.09f * s, -0.05f, 0f), new Vector3(0.09f, 0.22f, 0.09f), fire, Quaternion.identity, false);
            flame.name = "Flame";
        }
        if (roar == null) roar = DreafulKit.Noise("JetRoar", 1f, 90f, 90f, 0.1f, 1f, 11);
        AudioSource a = root.AddComponent<AudioSource>();
        a.clip = roar;
        a.loop = true;
        a.spatialBlend = 1f;
        a.volume = 0.35f;
        a.maxDistance = 30f;
        a.Play();
        return root;
    }

    private void FuelHud()
    {
        Camera cam = Camera.main;
        if (cam != fuelCam || fuelText == null)
        {
            if (fuelText != null) Destroy(fuelText.gameObject);
            fuelText = null;
            fuelCam = cam;
            if (cam == null) return;
            fuelText = DreafulKit.HudText(cam, new Vector3(0f, -0.24f, 0.6f), 0.022f);
        }
        bool show = JetpackAllowed && fuel < FuelSeconds - 0.01f;
        fuelText.gameObject.SetActive(show);
        if (!show) return;
        int bars = Mathf.RoundToInt(fuel / FuelSeconds * 10f);
        fuelText.text = "JET " + new string('|', bars) + new string('.', 10 - bars);
        fuelText.color = fuel < 0.6f ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.75f, 0.3f);
    }
}
