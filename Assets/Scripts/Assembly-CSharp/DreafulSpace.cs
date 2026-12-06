// DreafulApes: the rocket on the sandbox island, and the Moon and Mars to fly it to.
//
// Push FLY TO MOON or FLY TO MARS on the panel by the rocket pad (in the SANDBOX lobby). You're
// strapped into the rocket for a countdown, a launch into a black sky full of stars, and a landing
// on the other world's pad; push FLY HOME there to come back. It's your own flight: others see you
// arrive. The Moon has very low gravity and a black sky with the Earth in it; Mars is red and dusty
// with about a third of Earth's gravity. Both have ore worth far more than the island's.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class DreafulSpace
{
    public static readonly Vector3 PadSpot = new Vector3(35f, 0f, -22f);     // on the island
    public static readonly Vector3 Moon = new Vector3(1600f, 12f, -1600f);
    public static readonly Vector3 Mars = new Vector3(-1600f, 12f, -1600f);
    public const float WorldHalf = 100f;

    public static bool Flying { get; private set; }
    public static float MoonGravity = 1.62f;
    public static float MarsGravity = 3.71f;

    private enum Place { Earth, Moon, Mars }

    private static SpaceRunner runner;
    private static readonly Dictionary<Place, GameObject> rockets = new Dictionary<Place, GameObject>();
    private static GameObject flight;
    private static Coroutine flying;
    private static Vector3 seat;
    private static Transform stars;

    // ---------------------------------------------------------------- building it all

    public static void Build(Transform island)
    {
        runner = new GameObject("DreafulSpace").AddComponent<SpaceRunner>();
        UnityEngine.Object.DontDestroyOnLoad(runner.gameObject);
        Vector3 pad = DreafulSandbox.Origin + PadSpot;
        Pad(island, pad, Place.Earth);
        BuildMoon();
        BuildMars();
        BuildStars();
    }

    private static void Pad(Transform parent, Vector3 at, Place here)
    {
        int layer = DreafulKit.WalkLayer();
        Transform root = new GameObject("RocketPad_" + here).transform;
        root.SetParent(parent, true);
        root.position = at;
        DreafulKit.Shape(root, DreafulKit.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(14f, 0.15f, 14f), DreafulKit.Lit(new Color(0.4f, 0.4f, 0.42f)), Quaternion.identity, true, layer);
        DreafulKit.Shape(root, DreafulKit.Cylinder, new Vector3(0f, 0.31f, 0f), new Vector3(9f, 0.01f, 9f), DreafulKit.Unlit(new Color(1f, 0.8f, 0.2f)), Quaternion.identity, false);
        DreafulKit.Shape(root, DreafulKit.Cylinder, new Vector3(0f, 0.32f, 0f), new Vector3(8.4f, 0.01f, 8.4f), DreafulKit.Lit(new Color(0.4f, 0.4f, 0.42f)), Quaternion.identity, false);
        GameObject rocket = MakeRocket(root, at + Vector3.up * 0.3f);
        rockets[here] = rocket;

        // the launch panel, at the edge of the pad, facing out
        Vector3 panel = at + new Vector3(0f, 0f, -7.5f);
        DreafulKit.Box(root, panel - at + new Vector3(0f, 1f, 0.2f), new Vector3(3.2f, 2f, 0.3f), DreafulKit.Lit(new Color(0.2f, 0.22f, 0.3f)), true, 0f, layer);
        DreafulKit.Text(root, panel + new Vector3(0f, 2.4f, 0f), Vector3.back, here == Place.Earth ? "ROCKET" : here == Place.Moon ? "THE MOON" : "MARS", 0.4f, new Color(1f, 0.8f, 0.3f));
        Place[] goes = here == Place.Earth ? new[] { Place.Moon, Place.Mars } : here == Place.Moon ? new[] { Place.Earth, Place.Mars } : new[] { Place.Earth, Place.Moon };
        for (int i = 0; i < 2; i++)
        {
            Place to = goes[i];
            string label = to == Place.Earth ? "FLY HOME" : to == Place.Moon ? "FLY TO MOON" : "FLY TO MARS";
            Color c = to == Place.Earth ? new Color(0.4f, 0.8f, 1f) : to == Place.Moon ? new Color(0.85f, 0.85f, 0.9f) : new Color(1f, 0.45f, 0.3f);
            KitButton.Make(root, panel + new Vector3(i == 0 ? -0.75f : 0.75f, 1.3f, -0.05f), Vector3.back, new Vector3(1.3f, 0.45f, 0.15f), label, c, () => Launch(here, to));
        }
    }

    private static GameObject MakeRocket(Transform parent, Vector3 at)
    {
        GameObject root = new GameObject("Rocket");
        root.transform.SetParent(parent, true);
        root.transform.position = at;
        Material white = DreafulKit.Lit(new Color(0.92f, 0.92f, 0.95f));
        Material red = DreafulKit.Lit(new Color(0.85f, 0.15f, 0.15f));
        Material dark = DreafulKit.Lit(new Color(0.15f, 0.15f, 0.18f));
        Material glass = DreafulKit.Unlit(new Color(0.5f, 0.85f, 1f));
        DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0f, 1.2f, 0f), new Vector3(2.2f, 0.6f, 2.2f), dark, Quaternion.identity, false);
        DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0f, 6.8f, 0f), new Vector3(3.2f, 5f, 3.2f), white, Quaternion.identity, true, DreafulKit.WalkLayer());
        DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0f, 9.6f, 0f), new Vector3(3.24f, 0.4f, 3.24f), red, Quaternion.identity, false);
        float y = 11.8f;
        for (int i = 0; i < 5; i++)
        {
            float w = 3f - i * 0.6f;
            DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0f, y + i * 0.6f, 0f), new Vector3(w, 0.3f, w), i == 4 ? red : white, Quaternion.identity, false);
        }
        for (int i = 0; i < 3; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 120f, 0f);
            GameObject fin = DreafulKit.Box(root.transform, q * new Vector3(0f, 2.6f, 1.9f), new Vector3(0.15f, 2.6f, 1.4f), red, false);
            fin.transform.localRotation = q;
        }
        DreafulKit.Shape(root.transform, DreafulKit.Cylinder, new Vector3(0f, 8f, -1.58f), new Vector3(0.9f, 0.03f, 0.9f), glass, Quaternion.Euler(90f, 0f, 0f), false);
        DreafulKit.Box(root.transform, new Vector3(0f, 2.9f, -1.6f), new Vector3(1f, 1.8f, 0.05f), dark, false);
        DreafulKit.Text(root.transform, at + new Vector3(0f, 5.4f, -1.63f), Vector3.back, "DREAFUL 1", 0.35f, new Color(0.2f, 0.2f, 0.25f));
        return root;
    }

    private static void BuildMoon()
    {
        Transform root = new GameObject("TheMoon").transform;
        root.position = Moon;
        UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
        System.Random rng = new System.Random(1969);
        List<Vector4> craters = new List<Vector4>();
        for (int i = 0; i < 28; i++)
        {
            Vector2 c = new Vector2((float)rng.NextDouble() * 180f - 90f, (float)rng.NextDouble() * 180f - 90f);
            if (c.magnitude < 22f) continue;
            craters.Add(new Vector4(c.x, c.y, 4f + (float)rng.NextDouble() * 14f, 1f + (float)rng.NextDouble() * 3f));
        }
        Func<float, float, float> height = (x, z) =>
        {
            float h = (Mathf.PerlinNoise(x * 0.05f + 10f, z * 0.05f + 10f) - 0.5f) * 1.6f;
            foreach (Vector4 c in craters)
            {
                float d = new Vector2(x - c.x, z - c.y).magnitude / c.z;
                if (d < 1f) h -= c.w * (1f - d * d);
                else if (d < 1.35f) h += c.w * 0.35f * (1f - (d - 1f) / 0.35f);
            }
            return Flatten(x, z, h);
        };
        Terrain(root, height, DreafulKit.Lit(new Color(0.55f, 0.55f, 0.57f)));
        Walls(root);
        Pad(root, Moon, Place.Moon);
        // the Earth in the sky, and a flag
        GameObject earth = DreafulKit.Shape(root, DreafulKit.Sphere, new Vector3(150f, 140f, 260f), Vector3.one * 60f, DreafulKit.Unlit(new Color(0.25f, 0.5f, 1f)), Quaternion.identity, false);
        DreafulKit.Shape(earth.transform, DreafulKit.Sphere, new Vector3(0.15f, 0.1f, -0.2f), Vector3.one * 0.55f, DreafulKit.Unlit(new Color(0.3f, 0.75f, 0.35f)), Quaternion.identity, false);
        DreafulKit.Box(root, new Vector3(10f, 2f, 6f), new Vector3(0.08f, 4f, 0.08f), DreafulKit.Lit(Color.white), true, 0f, DreafulKit.WalkLayer());
        DreafulKit.Box(root, new Vector3(10.7f, 3.5f, 6f), new Vector3(1.4f, 0.9f, 0.03f), DreafulKit.Lit(new Color(0.6f, 0.2f, 0.9f)), false);
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36f * Mathf.Deg2Rad;
            float r = 24f + (i % 4) * 12f;
            Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            p.y = height(p.x, p.z) + 0.5f;
            DreafulSandbox.AddOre(root, Moon + p, 3);
        }
    }

    private static void BuildMars()
    {
        Transform root = new GameObject("Mars").transform;
        root.position = Mars;
        UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
        Func<float, float, float> height = (x, z) =>
        {
            float h = (Mathf.PerlinNoise(x * 0.015f + 3f, z * 0.015f + 7f) - 0.4f) * 14f;
            h += (Mathf.PerlinNoise(x * 0.07f, z * 0.07f) - 0.5f) * 2.5f;
            float mesa = Mathf.PerlinNoise(x * 0.025f + 50f, z * 0.025f + 50f);
            if (mesa > 0.68f) h += 7f;
            return Flatten(x, z, h);
        };
        Terrain(root, height, DreafulKit.Lit(new Color(0.62f, 0.3f, 0.16f)));
        Walls(root);
        Pad(root, Mars, Place.Mars);
        // a little base with a dome
        int layer = DreafulKit.WalkLayer();
        DreafulKit.Shape(root, DreafulKit.Sphere, new Vector3(-20f, height(-20f, 18f), 18f), new Vector3(12f, 9f, 12f), DreafulKit.Lit(new Color(0.9f, 0.92f, 0.95f)), Quaternion.identity, true, layer);
        DreafulKit.Box(root, new Vector3(-12f, height(-12f, 18f) + 1.2f, 18f), new Vector3(6f, 2.4f, 2.4f), DreafulKit.Lit(new Color(0.8f, 0.8f, 0.82f)), true, 0f, layer);
        System.Random rng = new System.Random(2030);
        for (int i = 0; i < 30; i++)
        {
            float x = (float)rng.NextDouble() * 180f - 90f, z = (float)rng.NextDouble() * 180f - 90f;
            if (new Vector2(x, z).magnitude < 16f) continue;
            float s = 0.6f + (float)rng.NextDouble() * 2.5f;
            DreafulKit.Shape(root, DreafulKit.Cube, new Vector3(x, height(x, z) + s * 0.3f, z), new Vector3(s, s * 0.7f, s * 1.2f), DreafulKit.Lit(new Color(0.45f, 0.2f, 0.1f)), Quaternion.Euler(rng.Next(0, 40), rng.Next(0, 360), rng.Next(0, 40)), true, layer);
        }
        for (int i = 0; i < 10; i++)
        {
            float a = (i * 36f + 18f) * Mathf.Deg2Rad;
            float r = 26f + (i % 4) * 13f;
            Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            p.y = height(p.x, p.z) + 0.5f;
            DreafulSandbox.AddOre(root, Mars + p, 4);
        }
    }

    // level ground round the landing pad
    private static float Flatten(float x, float z, float h)
    {
        float d = new Vector2(x, z).magnitude;
        return Mathf.Lerp(0f, h, Mathf.Clamp01((d - 10f) / 10f));
    }

    private static void Terrain(Transform root, Func<float, float, float> height, Material m)
    {
        const int res = 100;
        float size = WorldHalf * 2f;
        Vector3[] v = new Vector3[(res + 1) * (res + 1)];
        for (int z = 0; z <= res; z++)
        {
            for (int x = 0; x <= res; x++)
            {
                float px = x * size / res - WorldHalf, pz = z * size / res - WorldHalf;
                v[z * (res + 1) + x] = new Vector3(px, height(px, pz), pz);
            }
        }
        int[] t = new int[res * res * 6];
        int k = 0;
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                int i = z * (res + 1) + x;
                t[k++] = i; t[k++] = i + res + 1; t[k++] = i + 1;
                t[k++] = i + 1; t[k++] = i + res + 1; t[k++] = i + res + 2;
            }
        }
        Mesh mesh = new Mesh { name = root.name + "_Ground" };
        mesh.vertices = v;
        mesh.triangles = t;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        GameObject go = new GameObject("Ground");
        go.layer = DreafulKit.WalkLayer();
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static void Walls(Transform root)
    {
        int layer = DreafulKit.WalkLayer();
        for (int s = 0; s < 4; s++)
        {
            Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
            DreafulKit.Wall(root, q * new Vector3(0f, 140f, WorldHalf), new Vector3(WorldHalf * 2f + 4f, 320f, 2f), layer, s * 90f);
        }
        DreafulKit.Wall(root, new Vector3(0f, 300f, 0f), new Vector3(WorldHalf * 2f, 2f, WorldHalf * 2f), layer);
    }

    private static void BuildStars()
    {
        stars = new GameObject("Stars").transform;
        UnityEngine.Object.DontDestroyOnLoad(stars.gameObject);
        System.Random rng = new System.Random(77);
        Material m = DreafulKit.Unlit(Color.white);
        for (int i = 0; i < 450; i++)
        {
            Vector3 d = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1);
            if (d.sqrMagnitude < 0.01f) continue;
            GameObject s = DreafulKit.Box(stars, d.normalized * 380f, Vector3.one * (1.2f + (float)rng.NextDouble() * 2.5f), m, false);
            s.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        stars.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- flying

    private static Vector3 PadOf(Place p)
    {
        return p == Place.Earth ? DreafulSandbox.Origin + PadSpot : p == Place.Moon ? Moon : Mars;
    }

    private static void Launch(Place from, Place to)
    {
        if (Flying) return;
        if (!DreafulSandbox.InSandbox)
        {
            DreafulSandbox.Say("JOIN THE SANDBOX LOBBY TO FLY");
            return;
        }
        if (DreafulSandbox.Seated) return;
        flying = runner.StartCoroutine(Fly(from, to));
    }

    public static void Abort()
    {
        if (!Flying) return;
        if (flying != null) runner.StopCoroutine(flying);
        flying = null;
        Land(null);
    }

    private static IEnumerator Fly(Place from, Place to)
    {
        Flying = true;
        DreafulKit.Hold(true);
        GameObject home;
        if (rockets.TryGetValue(from, out home) && home != null) home.SetActive(false);
        Vector3 start = PadOf(from) + Vector3.up * 0.3f;
        flight = MakeRocket(null, start);
        GameObject fire = DreafulKit.Shape(flight.transform, DreafulKit.Cylinder, new Vector3(0f, -0.6f, 0f), new Vector3(1.8f, 1.6f, 1.8f), DreafulKit.Unlit(new Color(1f, 0.55f, 0.1f)), Quaternion.identity, false);
        fire.SetActive(false);
        AudioSource roar = flight.AddComponent<AudioSource>();
        roar.clip = DreafulKit.Noise("RocketRoar", 2f, 60f, 60f, 0.2f, 1f, 21);
        roar.loop = true;
        roar.volume = 0.8f;

        // countdown
        for (int n = 3; n > 0; n--)
        {
            DreafulSandbox.Say(n.ToString(), 1f);
            DreafulKit.Play(DreafulKit.Click, start, 0.8f);
            float until = Time.time + 1f;
            while (Time.time < until) { Seat(start); yield return null; }
        }
        DreafulSandbox.Say("LIFT OFF!", 2f);
        fire.SetActive(true);
        roar.Play();
        DreafulGoreFx.Explode(start + Vector3.up * 0.5f, 1.6f, false);

        // up into the dark
        float t = 0f;
        while (t < 6.5f)
        {
            t += Time.deltaTime;
            float h = 0.5f * 14f * t * t;
            Vector3 p = start + Vector3.up * h;
            fire.transform.localScale = new Vector3(1.8f, 1.6f + Mathf.PerlinNoise(t * 20f, 0f) * 1.2f, 1.8f);
            if (Mathf.Repeat(t, 0.15f) < Time.deltaTime) DreafulGoreFx.Burst(p, new Color(0.7f, 0.7f, 0.7f), 2, 2f, 2f, 0.6f);
            Seat(p);
            DreafulKit.Buzz(UnityEngine.XR.XRNode.LeftHand, 0.2f, 0.03f);
            DreafulKit.Buzz(UnityEngine.XR.XRNode.RightHand, 0.2f, 0.03f);
            yield return null;
        }

        // and down onto the other world
        Vector3 land = PadOf(to) + Vector3.up * 0.3f;
        DreafulSandbox.Say(to == Place.Earth ? "HOME SWEET HOME" : to == Place.Moon ? "THE MOON" : "MARS", 3f);
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 6f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            Vector3 p = land + Vector3.up * Mathf.Lerp(320f, 0f, e);
            Seat(p);
            yield return null;
        }
        fire.SetActive(false);
        roar.Stop();
        DreafulGoreFx.Burst(land, to == Place.Mars ? new Color(0.7f, 0.4f, 0.25f) : new Color(0.6f, 0.6f, 0.6f), 20, 5f, 2f, 0.3f);
        float wait = Time.time + 1f;
        while (Time.time < wait) { Seat(land); yield return null; }
        flying = null;
        Land(to);
    }

    private static void Seat(Vector3 rocketAt)
    {
        if (flight != null) flight.transform.position = rocketAt;
        seat = rocketAt + Vector3.up * 8.2f;
        DreafulKit.PutEyes(seat);
    }

    private static void Land(Place? at)
    {
        bool was = Flying;
        Flying = false;
        if (flight != null) UnityEngine.Object.Destroy(flight);
        flight = null;
        foreach (GameObject r in rockets.Values) if (r != null) r.SetActive(true);
        if (was) DreafulKit.Hold(false);
        if (at.HasValue)
        {
            Vector3 feet = PadOf(at.Value) + new Vector3(0f, 0.35f, -5f);
            DreafulTeleport.To(feet, Vector3.back);
        }
    }

    public static void HoldSeat()
    {
        if (Flying && flight != null) DreafulKit.PutEyes(seat);
    }

    // ---------------------------------------------------------------- what it's like where you are

    private static Place current = Place.Earth;
    private static bool saved;
    private static Vector3 earthGravity;
    private static bool earthFog;
    private static Color earthFogColour;
    private static float earthFogDensity;
    private static FogMode earthFogMode;
    private static Color earthAmbient;
    private static Camera camSeen;
    private static CameraClearFlags earthClear;
    private static Color earthBackground;

    public static void Weather()
    {
        Transform head = DreafulKit.Head;
        if (head == null) return;
        Vector3 e = head.position;
        Place now = Place.Earth;
        if (Near(e, Moon)) now = Place.Moon;
        else if (Near(e, Mars)) now = Place.Mars;
        Camera cam = Camera.main;
        if (!saved)
        {
            saved = true;
            earthGravity = Physics.gravity;
            earthFog = RenderSettings.fog;
            earthFogColour = RenderSettings.fogColor;
            earthFogDensity = RenderSettings.fogDensity;
            earthFogMode = RenderSettings.fogMode;
            earthAmbient = RenderSettings.ambientLight;
        }
        if (cam != camSeen && cam != null)
        {
            camSeen = cam;
            earthClear = cam.clearFlags;
            earthBackground = cam.backgroundColor;
            current = Place.Earth;
            Apply(Place.Earth, cam);
        }
        bool high = Flying && flight != null && flight.transform.position.y - PadOf(Place.Earth).y > 90f;
        if (stars != null)
        {
            stars.gameObject.SetActive(now == Place.Moon || high);
            stars.position = e;
        }
        if (now != current)
        {
            current = now;
            Apply(now, cam);
        }
        if (cam != null && current == Place.Earth && Flying)
        {
            // the sky goes black on the way up
            float k = flight != null ? Mathf.Clamp01((flight.transform.position.y - PadOf(Place.Earth).y - 40f) / 150f) : 0f;
            cam.clearFlags = k > 0.01f ? CameraClearFlags.SolidColor : earthClear;
            cam.backgroundColor = Color.Lerp(new Color(0.45f, 0.65f, 0.9f), Color.black, k);
            RenderSettings.fogColor = Color.Lerp(earthFogColour, Color.black, k);
        }
    }

    private static bool Near(Vector3 e, Vector3 centre)
    {
        return Mathf.Abs(e.x - centre.x) < WorldHalf + 60f && Mathf.Abs(e.z - centre.z) < WorldHalf + 60f;
    }

    private static void Apply(Place p, Camera cam)
    {
        switch (p)
        {
            case Place.Moon:
                Physics.gravity = new Vector3(0f, -MoonGravity, 0f);
                RenderSettings.fog = false;
                RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.4f);
                if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
                break;
            case Place.Mars:
                Physics.gravity = new Vector3(0f, -MarsGravity, 0f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogColor = new Color(0.78f, 0.5f, 0.32f);
                RenderSettings.fogDensity = 0.012f;
                RenderSettings.ambientLight = new Color(0.6f, 0.42f, 0.32f);
                if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.55f, 0.38f); }
                break;
            default:
                Physics.gravity = earthGravity;
                RenderSettings.fog = earthFog;
                RenderSettings.fogColor = earthFogColour;
                RenderSettings.fogDensity = earthFogDensity;
                RenderSettings.fogMode = earthFogMode;
                RenderSettings.ambientLight = earthAmbient;
                if (cam != null) { cam.clearFlags = earthClear; cam.backgroundColor = earthBackground; }
                break;
        }
    }
}

public class SpaceRunner : MonoBehaviour
{
    private void Update() { DreafulSpace.Weather(); }
    private void FixedUpdate() { DreafulSpace.HoldSeat(); }
    private void LateUpdate() { DreafulSpace.HoldSeat(); }
}
