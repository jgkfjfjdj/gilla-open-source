// DreafulApes: flying bits, blood and explosions, made in code. Used by APE ROYALE (hits and
// knockouts), mining, the rocket and the loading show. Everything here cleans itself up, and there's
// a cap on how much is alive at once so a big fight can't bog the game down.
using System.Collections.Generic;
using UnityEngine;

public static class DreafulGoreFx
{
    public static bool Gore = true;
    public static int MostBits = 260;
    public static int MostSplats = 70;
    private const int IgnoreRaycast = 2;

    private static readonly Queue<GameObject> bits = new Queue<GameObject>();
    private static readonly Queue<GameObject> splats = new Queue<GameObject>();

    public static readonly Color BloodRed = new Color(0.55f, 0.02f, 0.03f);
    private static readonly Color BloodDark = new Color(0.3f, 0.01f, 0.02f);

    // A spray of little blocks that tumble, bounce and shrink away.
    public static void Burst(Vector3 at, Color colour, int count, float force, float life = 2.5f, float size = 0.07f, bool glow = false)
    {
        Material m = glow ? DreafulKit.Unlit(colour) : DreafulKit.Lit(colour);
        for (int i = 0; i < count; i++)
        {
            GameObject go = DreafulKit.Shape(null, DreafulKit.Cube, at + Random.insideUnitSphere * 0.1f,
                Vector3.one * size * Random.Range(0.6f, 1.4f), m, Random.rotation, true, IgnoreRaycast);
            go.name = "Bit";
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.linearVelocity = (Random.insideUnitSphere + Vector3.up * 0.6f) * force;
            rb.angularVelocity = Random.insideUnitSphere * 15f;
            go.AddComponent<FxFade>().Begin(life * Random.Range(0.7f, 1.2f), true);
            Track(bits, go, MostBits);
        }
    }

    // Blood: a red spray along 'way', drops, and splats where it lands.
    public static void Blood(Vector3 at, Vector3 way, int amount)
    {
        if (!Gore) { Burst(at, new Color(1f, 0.85f, 0.4f), Mathf.Max(2, amount / 3), 3f, 0.5f, 0.04f, true); return; }
        Burst(at, BloodRed, amount, 3.5f, 1.6f, 0.05f);
        Vector3 dir = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.up;
        for (int i = 0; i < amount / 2; i++)
        {
            GameObject drop = DreafulKit.Shape(null, DreafulKit.Sphere, at, Vector3.one * Random.Range(0.03f, 0.06f), DreafulKit.Lit(BloodRed), Quaternion.identity, true, IgnoreRaycast);
            drop.name = "Drop";
            Rigidbody rb = drop.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.linearVelocity = (dir * Random.Range(2f, 5f) + Random.insideUnitSphere * 1.5f + Vector3.up);
            drop.AddComponent<FxFade>().Begin(1.2f, true);
            Track(bits, drop, MostBits);
        }
        int pools = Mathf.Clamp(amount / 6, 1, 4);
        for (int i = 0; i < pools; i++)
        {
            Splat(at + dir * Random.Range(0.2f, 1.6f) + Random.insideUnitSphere * 0.4f, Random.Range(0.25f, 0.6f));
        }
    }

    // A flat stain on whatever is under 'above'.
    public static void Splat(Vector3 above, float size)
    {
        if (!Gore) return;
        RaycastHit hit;
        if (!Physics.Raycast(above + Vector3.up * 0.5f, Vector3.down, out hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        GameObject s = DreafulKit.Shape(null, DreafulKit.Cylinder, hit.point + hit.normal * 0.012f,
            new Vector3(size, 0.004f, size * Random.Range(0.6f, 1f)), DreafulKit.Lit(Random.value < 0.5f ? BloodRed : BloodDark),
            Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), false);
        s.name = "Splat";
        s.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        s.AddComponent<FxFade>().Begin(30f, false);
        Track(splats, s, MostSplats);
    }

    // An ape bursting: chunks of fur, a skull-coloured head chunk, and a lot of blood.
    public static void Gib(Vector3 head, Color fur)
    {
        if (!Gore) { Burst(head, new Color(1f, 0.85f, 0.4f), 12, 4f, 0.8f, 0.05f, true); return; }
        Vector3 chest = head - Vector3.up * 0.5f;
        Burst(chest, fur, 22, 5.5f, 3.5f, 0.13f);
        Burst(head, new Color(0.92f, 0.88f, 0.8f), 4, 4f, 3f, 0.08f);
        Burst(chest, BloodRed, 18, 6f, 2.5f, 0.08f);
        Blood(chest, Vector3.up, 24);
        DreafulKit.Play(DreafulKit.Chunk, chest, 1f);
    }

    // A fireball: a flash, fire and smoke, a boom, and a push on anything loose nearby.
    public static void Explode(Vector3 at, float power, bool push = true)
    {
        GameObject flash = new GameObject("Flash");
        flash.transform.position = at;
        Light l = flash.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.2f);
        l.range = 6f * power;
        l.intensity = 8f;
        flash.AddComponent<FxFade>().Begin(0.35f, false);
        Track(bits, flash, MostBits);

        GameObject ball = DreafulKit.Shape(null, DreafulKit.Sphere, at, Vector3.one * power, DreafulKit.Unlit(new Color(1f, 0.75f, 0.25f)), Quaternion.identity, false);
        ball.name = "Fireball";
        ball.AddComponent<FxFade>().Begin(0.4f, true, 2.2f);
        Track(bits, ball, MostBits);

        Burst(at, new Color(1f, 0.45f, 0.08f), Mathf.RoundToInt(14 * power), 7f * power, 1.2f, 0.12f, true);
        Burst(at, new Color(1f, 0.9f, 0.3f), Mathf.RoundToInt(8 * power), 9f * power, 0.8f, 0.08f, true);
        for (int i = 0; i < 6 * power; i++)
        {
            GameObject smoke = DreafulKit.Shape(null, DreafulKit.Sphere, at + Random.insideUnitSphere * power * 0.6f,
                Vector3.one * Random.Range(0.5f, 1f) * power, DreafulKit.Lit(new Color(0.18f, 0.17f, 0.17f)), Quaternion.identity, false);
            smoke.name = "Smoke";
            smoke.AddComponent<FxFade>().Begin(Random.Range(1.5f, 2.6f), true, 1.8f, Vector3.up * Random.Range(1f, 2.5f));
            Track(bits, smoke, MostBits);
        }
        DreafulKit.Play(DreafulKit.Boom, at, Mathf.Clamp01(0.5f + power * 0.3f));
        if (!push) return;
        foreach (Collider c in Physics.OverlapSphere(at, 4f * power, ~0, QueryTriggerInteraction.Ignore))
        {
            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb != DreafulKit.Body) rb.AddExplosionForce(500f * power, at, 4f * power, 0.5f);
        }
    }

    private static void Track(Queue<GameObject> list, GameObject go, int most)
    {
        list.Enqueue(go);
        while (list.Count > most)
        {
            GameObject old = list.Dequeue();
            if (old != null) Object.Destroy(old);
        }
    }
}

// Shrinks (or just waits), then removes the object. 'grow' scales it up instead over its life.
public class FxFade : MonoBehaviour
{
    private float born;
    private float life;
    private bool shrink;
    private float grow = 1f;
    private Vector3 drift;
    private Vector3 start;

    public void Begin(float seconds, bool shrinkAway, float growTo = 1f, Vector3 driftSpeed = default(Vector3))
    {
        born = Time.time;
        life = Mathf.Max(0.05f, seconds);
        shrink = shrinkAway;
        grow = growTo;
        drift = driftSpeed;
        start = transform.localScale;
    }

    private void Update()
    {
        float t = (Time.time - born) / life;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        float k = Mathf.Lerp(1f, grow, t);
        if (shrink) k *= 1f - t * t;
        transform.localScale = start * k;
        if (drift != Vector3.zero) transform.position += drift * Time.deltaTime;
        Light l = GetComponent<Light>();
        if (l != null) l.intensity = 8f * (1f - t);
    }
}
