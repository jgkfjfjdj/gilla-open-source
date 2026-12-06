// DreafulApes: small shared helpers for the features built in code at runtime (the sandbox, the
// casino, space, the loading show, gore): meshes, materials, text, push buttons, sounds, input,
// and moving the player's rig.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public static class DreafulKit
{
    // ---------------------------------------------------------------- meshes and materials

    private static Mesh cube, cylinder, sphere;

    public static Mesh Cube { get { if (cube == null) cube = Grab(PrimitiveType.Cube); return cube; } }
    public static Mesh Cylinder { get { if (cylinder == null) cylinder = Grab(PrimitiveType.Cylinder); return cylinder; } }
    public static Mesh Sphere { get { if (sphere == null) sphere = Grab(PrimitiveType.Sphere); return sphere; } }

    private static Mesh Grab(PrimitiveType type)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Mesh m = go.GetComponent<MeshFilter>().sharedMesh;
        UnityEngine.Object.Destroy(go);
        return m;
    }

    private static readonly Dictionary<Color, Material> lits = new Dictionary<Color, Material>();
    private static readonly Dictionary<Color, Material> unlits = new Dictionary<Color, Material>();
    private static Shader litShader, unlitShader;

    public static Material Lit(Color c)
    {
        Material m;
        if (lits.TryGetValue(c, out m) && m != null) return m;
        if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
        m = new Material(litShader != null ? litShader : UnlitShader());
        Tint(m, c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
        lits[c] = m;
        return m;
    }

    public static Material Unlit(Color c)
    {
        Material m;
        if (unlits.TryGetValue(c, out m) && m != null) return m;
        m = new Material(UnlitShader());
        Tint(m, c);
        unlits[c] = m;
        return m;
    }

    private static Shader UnlitShader()
    {
        if (unlitShader == null) unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        return unlitShader;
    }

    private static void Tint(Material m, Color c)
    {
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    public static GameObject Shape(Transform parent, Mesh mesh, Vector3 localPos, Vector3 size, Material m, Quaternion localRot, bool collider, int layer = -1)
    {
        GameObject go = new GameObject(mesh == Cube ? "Box" : "Shape");
        if (layer >= 0) go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        if (collider)
        {
            if (mesh == Cube) go.AddComponent<BoxCollider>();
            else if (mesh == Sphere) go.AddComponent<SphereCollider>();
            else go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return go;
    }

    public static GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Material m, bool collider = true, float yaw = 0f, int layer = -1)
    {
        return Shape(parent, Cube, localPos, size, m, Quaternion.Euler(0f, yaw, 0f), collider, layer);
    }

    public static GameObject Wall(Transform parent, Vector3 localPos, Vector3 size, int layer, float yaw = 0f)
    {
        GameObject go = new GameObject("InvisibleWall");
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = size;
        go.AddComponent<BoxCollider>();
        return go;
    }

    // A layer the player can walk and climb on and that the game's floor checks see.
    public static int WalkLayer()
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        int walk = player != null ? player.locomotionEnabledLayers.value : 1;
        for (int l = 0; l < 32; l++)
        {
            if ((walk & (1 << l)) != 0 && ((-7941 >> l) & 1) != 0) return l;
        }
        return 0;
    }

    // ---------------------------------------------------------------- text

    private static Font font;

    // Text that reads correctly to someone standing on the towardReader side of it.
    public static TextMesh Text(Transform parent, Vector3 worldPos, Vector3 towardReader, string text, float height, Color colour)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.LookRotation(-towardReader, Vector3.up);
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = font;
        t.fontSize = 64;
        t.characterSize = height / 6.4f;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.color = colour;
        t.text = text;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    // A line of text fixed in front of the camera (for counters and messages).
    public static TextMesh HudText(Camera cam, Vector3 local, float height)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject go = new GameObject("HudText");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = local;
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = font;
        t.fontSize = 64;
        t.characterSize = height / 6.4f;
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

    // ---------------------------------------------------------------- input

    public static bool Desktop { get { return !XRSettings.isDeviceActive; } }

    public static bool Key(Key k)
    {
        Keyboard kb = Keyboard.current;
        return Desktop && kb != null && kb[k] != null && kb[k].isPressed;
    }

    public static bool KeyDown(Key k)
    {
        Keyboard kb = Keyboard.current;
        return Desktop && kb != null && kb[k] != null && kb[k].wasPressedThisFrame;
    }

    public static bool MouseDown()
    {
        Mouse m = Mouse.current;
        return Desktop && m != null && m.leftButton.wasPressedThisFrame;
    }

    public static bool XR(XRNode hand, InputFeatureUsage<bool> usage)
    {
        if (Desktop) return false;
        UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(hand);
        bool on;
        return dev.isValid && dev.TryGetFeatureValue(usage, out on) && on;
    }

    public static float XRAxis(XRNode hand, InputFeatureUsage<float> usage)
    {
        if (Desktop) return 0f;
        UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(hand);
        float v;
        return dev.isValid && dev.TryGetFeatureValue(usage, out v) ? v : 0f;
    }

    private static readonly Dictionary<string, bool> held = new Dictionary<string, bool>();
    private static readonly Dictionary<string, int> seen = new Dictionary<string, int>();
    private static readonly Dictionary<string, bool> downNow = new Dictionary<string, bool>();

    // True on the frame the button goes down (asked any number of times in that frame).
    public static bool XRDown(XRNode hand, InputFeatureUsage<bool> usage)
    {
        string id = hand + usage.name;
        int frame;
        if (seen.TryGetValue(id, out frame) && frame == Time.frameCount) return downNow[id];
        bool now = XR(hand, usage);
        bool was;
        held.TryGetValue(id, out was);
        held[id] = now;
        seen[id] = Time.frameCount;
        downNow[id] = now && !was;
        return downNow[id];
    }

    public static void Buzz(XRNode hand, float amount, float seconds)
    {
        if (Desktop) return;
        UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(hand);
        if (dev.isValid) dev.SendHapticImpulse(0, amount, seconds);
    }

    // Where the player is pointing: the middle of the screen on desktop, the right hand in VR.
    public static bool Aim(out Vector3 origin, out Vector3 dir)
    {
        origin = Vector3.zero;
        dir = Vector3.forward;
        if (Desktop)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            origin = cam.transform.position;
            dir = cam.transform.forward;
            return true;
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null || player.rightHandFollower == null) return false;
        Transform hand = player.rightHandFollower;
        origin = hand.position;
        // the hands are held at a grip angle (DesktopTestRig.GripFromAim)
        dir = hand.rotation * Quaternion.Euler(60f, 0f, 0f) * Vector3.forward;
        return true;
    }

    // ---------------------------------------------------------------- the player

    public static Transform Head
    {
        get
        {
            GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
            return p != null && p.headCollider != null ? p.headCollider.transform : null;
        }
    }

    public static Rigidbody Body
    {
        get
        {
            GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
            Rigidbody rb;
            return p != null && p.TryGetComponent<Rigidbody>(out rb) ? rb : null;
        }
    }

    public static bool Grounded(float reach = 1.9f)
    {
        GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
        Transform head = Head;
        if (p == null || head == null) return false;
        return Physics.Raycast(head.position, Vector3.down, reach, p.locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore);
    }

    // Move the whole rig so the eyes land at 'eyes' (used while seated in a car or a rocket).
    public static void PutEyes(Vector3 eyes)
    {
        GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
        Transform head = Head;
        if (p == null || head == null) return;
        Transform root = p.transform;
        root.position += eyes - head.position;
        Rigidbody rb = Body;
        if (rb != null)
        {
            rb.position = root.position;
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }
    }

    private static int holds;

    // While held (seated in a car or a rocket), the rig's body doesn't fall: the seat moves it with
    // PutEyes every frame. Counted, so two holders can't fight. The body stays non-kinematic, because
    // the desktop rig sets its velocity every physics step.
    public static void Hold(bool on)
    {
        holds = Mathf.Max(0, holds + (on ? 1 : -1));
        Rigidbody rb = Body;
        if (rb == null) return;
        rb.useGravity = holds == 0;
        if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        if (holds == 0)
        {
            GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
            if (p != null) p.InitializeValues();
        }
    }

    public static bool Holding { get { return holds > 0; } }

    public static void JoinLobby(NetworkBootstrap.Lobby kind)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Going == kind) return;
        boot.JoinLobby(kind, boot.TakeWaiting(kind));
    }

    // A copy of the DON'T SPLASH mode button, 'steps' buttons further along the row, for another lobby.
    public static void CloneModeButton(string room, string label, Color colour, Transform arrive, int steps)
    {
        DreafulModeButton[] buttons = UnityEngine.Object.FindObjectsByType<DreafulModeButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        DreafulModeButton splash = null;
        DreafulModeButton monster = null;
        foreach (DreafulModeButton b in buttons)
        {
            if (b.room == room) return;
            if (b.room == "SPLASH") splash = b;
            if (b.room == "MONSTER") monster = b;
        }
        if (splash == null) return;
        Transform from = splash.transform;
        Vector3 step = monster != null ? from.position - monster.transform.position : from.right * 0.6f;
        if (step.magnitude > 3f || step.magnitude < 0.2f) step = from.right * 0.6f;
        GameObject copy = UnityEngine.Object.Instantiate(splash.gameObject, from.parent);
        copy.name = "DreafulModeButton_" + room;
        copy.transform.SetPositionAndRotation(from.position + step * steps, from.rotation);
        DreafulModeButton button = copy.GetComponent<DreafulModeButton>();
        button.room = room;
        button.arrive = arrive;
        button.readyColour = colour * 2.2f;
        TextMesh t = Text(copy.transform, copy.transform.position + Vector3.up * 0.3f, copy.transform.forward, label, 0.075f, colour);
        t.GetComponent<MeshRenderer>().sharedMaterial.renderQueue = 3000;
    }

    // ---------------------------------------------------------------- sounds

    public static AudioClip Noise(string name, float seconds, float pitchFrom, float pitchTo, float tone, float noise, int seed)
    {
        const int rate = 44100;
        int n = Mathf.Max(1, Mathf.CeilToInt(rate * seconds));
        float[] data = new float[n];
        System.Random rng = new System.Random(seed);
        float phase = 0f;
        float low = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float env = Mathf.Pow(1f - t, 2f) * Mathf.Min(1f, i / 200f);
            phase += Mathf.Lerp(pitchFrom, pitchTo, t) / rate * Mathf.PI * 2f;
            low = Mathf.Lerp(low, (float)rng.NextDouble() * 2f - 1f, 0.25f);
            data[i] = (Mathf.Sin(phase) * tone + low * noise) * env;
        }
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip boom, click, ding, chunk;

    public static AudioClip Boom { get { if (boom == null) boom = Noise("Boom", 1.4f, 70f, 30f, 0.5f, 1f, 3); return boom; } }
    public static AudioClip Click { get { if (click == null) click = Noise("Click", 0.05f, 1800f, 900f, 0.6f, 0.2f, 4); return click; } }
    public static AudioClip Ding { get { if (ding == null) ding = Noise("Ding", 0.6f, 1320f, 1320f, 0.7f, 0f, 5); return ding; } }
    public static AudioClip Chunk { get { if (chunk == null) chunk = Noise("Chunk", 0.18f, 220f, 90f, 0.4f, 0.9f, 6); return chunk; } }

    public static void Play(AudioClip clip, Vector3 at, float volume = 0.8f)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, at, volume);
    }
}

// A big push button made in code: pressed by touching it with either hand, or clicking it on desktop.
public class KitButton : MonoBehaviour
{
    public Action pressed;
    public Renderer face;
    public Color colour;
    private BoxCollider box;
    private bool touching;
    private float lastPress = -10f;

    public static KitButton Make(Transform parent, Vector3 worldPos, Vector3 towardPresser, Vector3 size, string label, Color colour, Action pressed)
    {
        GameObject go = new GameObject("KitButton_" + label);
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.LookRotation(towardPresser, Vector3.up);
        KitButton b = go.AddComponent<KitButton>();
        b.colour = colour;
        b.pressed = pressed;
        b.box = go.AddComponent<BoxCollider>();
        b.box.isTrigger = true;
        b.box.size = size + new Vector3(0f, 0f, 0.1f);
        b.face = DreafulKit.Box(go.transform, Vector3.zero, size, DreafulKit.Unlit(colour), false).GetComponent<Renderer>();
        DreafulKit.Text(go.transform, worldPos + towardPresser.normalized * (size.z * 0.5f + 0.01f), towardPresser, label, Mathf.Min(size.y * 0.5f, 0.12f), Color.black);
        return b;
    }

    private void Update()
    {
        bool touch = false;
        GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
        if (p != null && box != null)
        {
            touch = Inside(p.leftHandFollower) || Inside(p.rightHandFollower);
        }
        if (touch && !touching) Press();
        touching = touch;
        if (DreafulKit.MouseDown() && Camera.main != null)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            RaycastHit hit;
            if (box.Raycast(ray, out hit, 6f)) Press();
        }
        if (face != null)
        {
            float k = Time.time - lastPress < 0.25f ? 0.03f : 0f;
            face.transform.localPosition = new Vector3(0f, 0f, -k);
        }
    }

    private bool Inside(Transform hand)
    {
        if (hand == null) return false;
        Vector3 local = transform.InverseTransformPoint(hand.position) - box.center;
        Vector3 half = box.size * 0.5f + Vector3.one * 0.03f;
        return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z;
    }

    private void Press()
    {
        if (Time.time - lastPress < 0.4f) return;
        lastPress = Time.time;
        DreafulKit.Play(DreafulKit.Click, transform.position, 0.6f);
        DreafulKit.Buzz(XRNode.RightHand, 0.4f, 0.05f);
        DreafulKit.Buzz(XRNode.LeftHand, 0.4f, 0.05f);
        if (pressed != null) pressed();
    }
}
