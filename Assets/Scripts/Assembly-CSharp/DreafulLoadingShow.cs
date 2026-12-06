// DreafulApes: a little action movie behind the loading screen. While the game loads, apes run past
// on a battlefield in front of you, explosions go off among them and blow them to bits, and every
// few seconds a huge blast takes out everyone on screen. It's built in code when the Loading scene
// opens (around DreafulLoading's camera) and goes away with that scene.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DreafulLoadingShow : MonoBehaviour
{
    private class Runner
    {
        public Transform root;
        public Transform armL, armR, legL, legR, body;
        public float speed;
        public float phase;
        public Color fur;
    }

    private static readonly Color[] Furs =
    {
        new Color(0.45f, 0.25f, 0.65f), new Color(0.3f, 0.2f, 0.15f), new Color(0.2f, 0.45f, 0.6f),
        new Color(0.6f, 0.3f, 0.2f), new Color(0.25f, 0.25f, 0.28f), new Color(0.75f, 0.6f, 0.3f),
    };

    private Vector3 centre;
    private Vector3 right;
    private Vector3 forward;
    private readonly List<Runner> runners = new List<Runner>();
    private float nextRunner;
    private float nextBlast;
    private float nextBig;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Try();
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        Try();
    }

    private static void Try()
    {
        if (PlayerPrefs.GetInt(DreafulFeatures.LoadingShowKey, 1) == 0) return;
        DreafulLoading loading = FindAnyObjectByType<DreafulLoading>();
        if (loading == null || FindAnyObjectByType<DreafulLoadingShow>() != null) return;
        GameObject go = new GameObject("DreafulLoadingShow");
        SceneManager.MoveGameObjectToScene(go, loading.gameObject.scene);
        go.AddComponent<DreafulLoadingShow>().Set(loading.head != null ? loading.head : (Camera.main != null ? Camera.main.transform : loading.transform));
    }

    private void Set(Transform head)
    {
        Vector3 f = head.forward;
        f.y = 0f;
        forward = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        right = Vector3.Cross(Vector3.up, forward);
        centre = head.position + forward * 12f - Vector3.up * 2.4f;
        transform.position = centre;
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        // the battlefield: scorched ground, sandbags, burnt-out walls, a red sky glow behind
        DreafulKit.Box(transform, new Vector3(0f, -0.1f, 2f), new Vector3(44f, 0.2f, 16f), DreafulKit.Unlit(new Color(0.16f, 0.12f, 0.1f)));
        DreafulKit.Box(transform, new Vector3(0f, 6f, 10f), new Vector3(60f, 14f, 0.2f), DreafulKit.Unlit(new Color(0.22f, 0.06f, 0.05f)), false);
        DreafulKit.Box(transform, new Vector3(0f, 1.5f, 9.8f), new Vector3(60f, 3f, 0.2f), DreafulKit.Unlit(new Color(0.45f, 0.14f, 0.05f)), false);
        System.Random rng = new System.Random(5);
        for (int i = 0; i < 14; i++)
        {
            float x = (float)rng.NextDouble() * 40f - 20f;
            float z = 4f + (float)rng.NextDouble() * 5f;
            float h = 0.5f + (float)rng.NextDouble() * 3.5f;
            DreafulKit.Box(transform, new Vector3(x, h * 0.5f, z), new Vector3(0.8f + (float)rng.NextDouble() * 2f, h, 0.6f),
                DreafulKit.Unlit(new Color(0.12f, 0.11f, 0.12f)), true, (float)rng.NextDouble() * 30f - 15f);
        }
        for (int i = 0; i < 10; i++)
        {
            DreafulKit.Box(transform, new Vector3(-20f + i * 4.4f, 0.25f, -3.5f), new Vector3(1.4f, 0.5f, 0.6f), DreafulKit.Unlit(new Color(0.42f, 0.36f, 0.24f)), true);
        }
        nextRunner = Time.time;
        nextBlast = Time.time + 1.2f;
        nextBig = Time.time + 5f;
    }

    private void Update()
    {
        float now = Time.time;
        if (now >= nextRunner)
        {
            nextRunner = now + Random.Range(0.25f, 0.6f);
            Spawn();
        }
        for (int i = runners.Count - 1; i >= 0; i--)
        {
            Runner r = runners[i];
            if (r.root == null) { runners.RemoveAt(i); continue; }
            r.phase += Time.deltaTime * r.speed * 3.2f;
            float s = Mathf.Sin(r.phase);
            r.root.localPosition += Vector3.right * r.speed * Time.deltaTime;
            r.body.localPosition = new Vector3(0f, 0.95f + Mathf.Abs(Mathf.Cos(r.phase)) * 0.12f, 0f);
            r.armL.localRotation = Quaternion.Euler(s * 70f, 0f, 0f);
            r.armR.localRotation = Quaternion.Euler(-s * 70f, 0f, 0f);
            r.legL.localRotation = Quaternion.Euler(-s * 55f, 0f, 0f);
            r.legR.localRotation = Quaternion.Euler(s * 55f, 0f, 0f);
            if (r.root.localPosition.x > 24f)
            {
                Destroy(r.root.gameObject);
                runners.RemoveAt(i);
            }
        }
        if (now >= nextBlast)
        {
            nextBlast = now + Random.Range(0.9f, 1.8f);
            Vector3 at = new Vector3(Random.Range(-16f, 16f), 0.3f, Random.Range(-2f, 3f));
            if (runners.Count > 0 && Random.value < 0.7f)
            {
                Runner target = runners[Random.Range(0, runners.Count)];
                if (target.root != null) at = target.root.localPosition + Vector3.right * Random.Range(-0.5f, 1.5f);
            }
            Blast(at, 1.3f, 3f);
        }
        if (now >= nextBig)
        {
            // the big one: everyone goes
            nextBig = now + Random.Range(5f, 7f);
            for (int k = 0; k < 5; k++) Blast(new Vector3(-16f + k * 8f + Random.Range(-1f, 1f), 0.3f, Random.Range(-1f, 2f)), 2.2f, 30f);
        }
    }

    private void Spawn()
    {
        Runner r = new Runner();
        r.fur = Furs[Random.Range(0, Furs.Length)];
        r.speed = Random.Range(3f, 5.5f);
        r.phase = Random.value * 6f;
        r.root = new GameObject("Runner").transform;
        r.root.SetParent(transform, false);
        r.root.localPosition = new Vector3(-24f, 0f, Random.Range(-2.5f, 3.5f));
        r.root.localRotation = Quaternion.Euler(0f, 90f + Random.Range(-10f, 10f), 0f);
        float size = Random.Range(0.85f, 1.15f);
        r.root.localScale = Vector3.one * size;
        Material fur = DreafulKit.Unlit(r.fur);
        Material dark = DreafulKit.Unlit(r.fur * 0.55f + new Color(0f, 0f, 0f, 1f));
        Material face = DreafulKit.Unlit(new Color(0.85f, 0.72f, 0.6f));
        r.body = new GameObject("Body").transform;
        r.body.SetParent(r.root, false);
        DreafulKit.Box(r.body, new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.65f, 0.42f), fur, false).transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
        Transform head = DreafulKit.Box(r.body, new Vector3(0f, 0.65f, 0.2f), new Vector3(0.42f, 0.4f, 0.4f), fur, false).transform;
        DreafulKit.Box(head, new Vector3(0f, -0.12f, 0.45f), new Vector3(0.7f, 0.45f, 0.2f), face, false);
        DreafulKit.Box(head, new Vector3(-0.2f, 0.12f, 0.52f), new Vector3(0.14f, 0.14f, 0.05f), DreafulKit.Unlit(Color.black), false);
        DreafulKit.Box(head, new Vector3(0.2f, 0.12f, 0.52f), new Vector3(0.14f, 0.14f, 0.05f), DreafulKit.Unlit(Color.black), false);
        r.armL = Limb(r.body, new Vector3(-0.38f, 0.38f, 0.1f), new Vector3(0.16f, 0.95f, 0.16f), dark);
        r.armR = Limb(r.body, new Vector3(0.38f, 0.38f, 0.1f), new Vector3(0.16f, 0.95f, 0.16f), dark);
        r.legL = Limb(r.body, new Vector3(-0.17f, -0.15f, -0.05f), new Vector3(0.2f, 0.7f, 0.2f), dark);
        r.legR = Limb(r.body, new Vector3(0.17f, -0.15f, -0.05f), new Vector3(0.2f, 0.7f, 0.2f), dark);
        runners.Add(r);
    }

    private static Transform Limb(Transform body, Vector3 at, Vector3 size, Material m)
    {
        Transform pivot = new GameObject("Pivot").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = at;
        DreafulKit.Box(pivot, new Vector3(0f, -size.y * 0.5f, 0f), size, m, false);
        return pivot;
    }

    private void Blast(Vector3 local, float power, float reach)
    {
        Vector3 at = transform.TransformPoint(local);
        DreafulGoreFx.Explode(at, power, false);
        for (int i = runners.Count - 1; i >= 0; i--)
        {
            Runner r = runners[i];
            if (r.root == null) continue;
            Vector3 p = r.root.position + Vector3.up;
            if ((p - at).magnitude > reach) continue;
            BlowUp(r, at, power);
            runners.RemoveAt(i);
        }
    }

    // every piece of the ape flies off, tumbling, with a splash of red
    private static void BlowUp(Runner r, Vector3 from, float power)
    {
        Vector3 centre = r.root.position + Vector3.up;
        List<Transform> parts = new List<Transform>();
        foreach (MeshRenderer mr in r.root.GetComponentsInChildren<MeshRenderer>()) parts.Add(mr.transform);
        foreach (Transform part in parts)
        {
            part.SetParent(null, true);
            if (part.GetComponent<Collider>() == null) part.gameObject.AddComponent<BoxCollider>();
            Rigidbody rb = part.gameObject.AddComponent<Rigidbody>();
            rb.mass = 0.3f;
            Vector3 away = (part.position - from).normalized + Vector3.up * 1.2f + Random.insideUnitSphere * 0.5f;
            rb.linearVelocity = away * Random.Range(5f, 9f) * power * 0.7f;
            rb.angularVelocity = Random.insideUnitSphere * 20f;
            part.gameObject.AddComponent<FxFade>().Begin(Random.Range(2.5f, 4f), true);
        }
        DreafulGoreFx.Burst(centre, DreafulGoreFx.BloodRed, 14, 6f, 1.8f, 0.07f);
        DreafulGoreFx.Burst(centre, r.fur, 10, 5f, 2.5f, 0.1f);
        Destroy(r.root.gameObject);
    }
}
