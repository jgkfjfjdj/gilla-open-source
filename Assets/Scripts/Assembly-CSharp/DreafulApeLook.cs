// DreafulApes: the player character's own look, so a DreafulApe is never mistaken for the original ape it was built from.
// It keeps the ape's rig, mesh, animation, dismemberment and collision exactly as they were and adds,
// at run time, a pair of curled bone horns on the head and a ridge of spikes down the back, built
// from the body's own skinned meshes (read in the mesh's bind pose, so they fit any ape size) and
// parented to its bones, so they move with every pose the avatar driver, kill camera or monster
// grab puts the body in. CosmeticWearer adds it to every ape it dresses (yours in the mirror,
// everyone else's, the dummies); your first-person body is left bare so nothing blocks your view.
// The horns stand down under a hat (Head slot) and whenever the head is hidden or torn off.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(150)]
public class DreafulApeLook : MonoBehaviour
{
    // The DreafulApe's fur when you haven't picked one on the computer: COLOR 2 1 3, a bruised violet
    // (the old ape's was green). ApeColor, the computer's COLOR page and the network all start from it.
    public const int DefaultCode = 213;
    public static readonly Color DefaultFur = new Color(2f / 9f, 1f / 9f, 3f / 9f, 1f);
    public static readonly Color BoneColour = new Color(0.88f, 0.82f, 0.68f, 1f);

    private const string HornsName = "DreafulApe_Horns";
    private const string SpikeName = "DreafulApe_Spike";
    private const int RidgeSpikes = 5;
    private const int Sides = 8;
    private const int Rings = 9;

    private static Material boneMat;

    private CosmeticWearer wearer;
    private Dismemberment body;
    private SkinnedMeshRenderer head;
    private SkinnedMeshRenderer torso;
    private Renderer horns;
    private readonly List<Renderer> ridge = new List<Renderer>();
    private readonly List<Mesh> made = new List<Mesh>();

    private void Start()
    {
        wearer = GetComponent<CosmeticWearer>();
        body = GetComponent<Dismemberment>();
        if (wearer != null && wearer.skinOnly)
        {
            enabled = false;   // first-person body: keep the view clear
            return;
        }
        FindPieces();
        if (head == null)
        {
            enabled = false;
            return;
        }
        Vector3 up, right, forward;
        if (!HeadFrame(out up, out right, out forward))
        {
            enabled = false;
            return;
        }
        BuildHorns(up, right, forward);
        if (torso != null)
        {
            // the body pieces share one model space; carry the head's frame across through the world
            Vector3 tu = torso.transform.InverseTransformDirection(head.transform.TransformDirection(up)).normalized;
            Vector3 tr = torso.transform.InverseTransformDirection(head.transform.TransformDirection(right)).normalized;
            Vector3 tf = torso.transform.InverseTransformDirection(head.transform.TransformDirection(forward)).normalized;
            BuildRidge(tu, tr, tf);
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (horns != null)
        {
            bool show = Shown(head)
                && (body == null || !body.IsTorn(ApePart.Head))
                && (wearer == null || wearer.In(CosmeticSlot.Head) == 0);
            Match(horns, head, show);
        }
        if (ridge.Count > 0)
        {
            bool show = Shown(torso);
            for (int i = 0; i < ridge.Count; i++)
            {
                if (ridge[i] != null)
                {
                    Match(ridge[i], torso, show);
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (horns != null) Destroy(horns.gameObject);
        for (int i = 0; i < ridge.Count; i++)
        {
            if (ridge[i] != null) Destroy(ridge[i].gameObject);
        }
        for (int i = 0; i < made.Count; i++)
        {
            if (made[i] != null) Destroy(made[i]);
        }
    }

    private static bool Shown(Renderer r)
    {
        return r != null && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy;
    }

    private static void Match(Renderer extra, Renderer under, bool show)
    {
        if (extra.enabled != show) extra.enabled = show;
        if (under != null)
        {
            int layer = under.gameObject.layer;
            if (extra.gameObject.layer != layer) extra.gameObject.layer = layer;
            if (extra.shadowCastingMode != under.shadowCastingMode) extra.shadowCastingMode = under.shadowCastingMode;
        }
    }

    // ---- finding the body -------------------------------------------------------------------

    private void FindPieces()
    {
        SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            SkinnedMeshRenderer smr = all[i];
            Mesh mesh = smr.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            if (smr.GetComponentInParent<CosmeticToy>() != null) continue;
            if (smr.name.Contains("Suit") || mesh.name.Contains("Suit")) continue;
            if (head == null && smr.name.Contains("Head") && Bone(smr, "head") >= 0)
            {
                head = smr;
            }
            else if (torso == null && smr.name.Contains("Torso"))
            {
                torso = smr;
            }
        }
    }

    private static int Bone(SkinnedMeshRenderer smr, string name)
    {
        Transform[] bones = smr.bones;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && bones[i].name == name) return i;
        }
        return -1;
    }

    private static Vector3 BonePoint(Mesh mesh, int bone)
    {
        // where the bone sat when the mesh was bound to it, in the mesh's own space
        return mesh.bindposes[bone].inverse.MultiplyPoint3x4(Vector3.zero);
    }

    private static int Dominant(BoneWeight w)
    {
        int best = w.boneIndex0;
        float most = w.weight0;
        if (w.weight1 > most) { best = w.boneIndex1; most = w.weight1; }
        if (w.weight2 > most) { best = w.boneIndex2; most = w.weight2; }
        if (w.weight3 > most) { best = w.boneIndex3; }
        return best;
    }

    // The spine-line bone (spine, chest, neck) that moves this vertex most, so a spike on the back
    // never rides a shoulder; with none, the plain spine.
    private static int Spinal(BoneWeight w, Transform[] bones)
    {
        int[] ids = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
        float[] ws = { w.weight0, w.weight1, w.weight2, w.weight3 };
        int best = -1;
        float most = 0f;
        for (int i = 0; i < 4; i++)
        {
            if (ws[i] <= most || ids[i] < 0 || ids[i] >= bones.Length || bones[ids[i]] == null) continue;
            if (!OnSpine(bones[ids[i]].name)) continue;
            best = ids[i];
            most = ws[i];
        }
        if (best >= 0) return best;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && bones[i].name == "spine") return i;
        }
        return Dominant(w);
    }

    private static bool OnSpine(string name)
    {
        return name.StartsWith("spine") || name.StartsWith("chest") || name.StartsWith("neck");
    }

    // Up, right and forward of the head in its mesh's space. Up is the ape's own up; right runs from
    // the left eye to the right one, and forward points out of the face.
    private bool HeadFrame(out Vector3 up, out Vector3 right, out Vector3 forward)
    {
        Mesh mesh = head.sharedMesh;
        up = head.transform.InverseTransformDirection(transform.up).normalized;
        right = head.transform.InverseTransformDirection(transform.right).normalized;
        forward = head.transform.InverseTransformDirection(transform.forward).normalized;
        if (mesh.bindposes == null || mesh.bindposes.Length == 0) return false;
        int el = Bone(head, "eye_L");
        int er = Bone(head, "eye_R");
        if (el >= 0 && er >= 0 && el < mesh.bindposes.Length && er < mesh.bindposes.Length)
        {
            Vector3 l = BonePoint(mesh, el);
            Vector3 r = BonePoint(mesh, er);
            Vector3 across = r - l;
            across -= up * Vector3.Dot(across, up);
            if (across.sqrMagnitude > 1e-8f)
            {
                right = across.normalized;
                forward = Vector3.Cross(right, up).normalized;
                Vector3 centre = HeadCentre(mesh, Bone(head, "head"));
                if (Vector3.Dot((l + r) * 0.5f - centre, forward) < 0f)
                {
                    // the eyes are behind the middle of the head: the sides were named the other way
                    right = -right;
                    forward = -forward;
                }
            }
        }
        return true;
    }

    private static Vector3 HeadCentre(Mesh mesh, int bone)
    {
        Vector3[] v = mesh.vertices;
        BoneWeight[] w = mesh.boneWeights;
        Vector3 sum = Vector3.zero;
        int n = 0;
        for (int i = 0; i < v.Length && i < w.Length; i++)
        {
            if (Dominant(w[i]) != bone) continue;
            sum += v[i];
            n++;
        }
        return n > 0 ? sum / n : mesh.bounds.center;
    }

    // ---- horns --------------------------------------------------------------------------------

    private void BuildHorns(Vector3 up, Vector3 right, Vector3 forward)
    {
        Mesh source = head.sharedMesh;
        int hb = Bone(head, "head");
        if (hb < 0 || hb >= source.bindposes.Length) return;
        Transform bone = head.bones[hb];
        Clear(bone, HornsName);

        Vector3[] v = source.vertices;
        BoneWeight[] w = source.boneWeights;
        List<Vector3> skull = new List<Vector3>();
        for (int i = 0; i < v.Length && i < w.Length; i++)
        {
            if (Dominant(w[i]) == hb) skull.Add(v[i]);
        }
        if (skull.Count < 8) return;
        Vector3 c = Vector3.zero;
        foreach (Vector3 p in skull) c += p;
        c /= skull.Count;
        float top = 0f;
        foreach (Vector3 p in skull) top = Mathf.Max(top, Vector3.Dot(p - c, up));
        if (top <= 1e-5f) return;

        float length = top * 1.05f;
        float radius = length * 0.2f;
        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<int> tris = new List<int>();
        for (int s = -1; s <= 1; s += 2)
        {
            // the root sits on the skull, up and out over each eye
            Vector3 aim = (up * 0.85f + right * (0.6f * s) + forward * 0.15f).normalized;
            Vector3 root = c;
            float best = float.MinValue;
            foreach (Vector3 p in skull)
            {
                float d = Vector3.Dot(p - c, aim);
                if (d > best) { best = d; root = p; }
            }
            Vector3 outward = (right * s * 0.75f + up * 0.65f).normalized;
            root -= outward * radius * 0.5f;   // sunk into the skull, not perched on it
            Vector3 a = outward, b = up * 0.55f - forward * 0.45f;
            Tube(verts, norms, tris, t => root + length * (a * t + b * t * t), radius);
        }
        horns = Attach(bone, HornsName, verts, norms, tris, source.bindposes[hb]);
    }

    // ---- back ridge ---------------------------------------------------------------------------

    private void BuildRidge(Vector3 up, Vector3 right, Vector3 forward)
    {
        Mesh source = torso.sharedMesh;
        Matrix4x4[] binds = source.bindposes;
        Transform[] bones = torso.bones;
        if (binds == null || binds.Length == 0) return;
        Vector3[] v = source.vertices;
        BoneWeight[] w = source.boneWeights;
        if (v.Length == 0 || w.Length != v.Length) return;
        Vector3 c = Vector3.zero;
        for (int i = 0; i < v.Length; i++) c += v[i];
        c /= v.Length;
        float low = float.MaxValue, high = float.MinValue, wide = 0f;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = v[i] - c;
            float u = Vector3.Dot(d, up);
            low = Mathf.Min(low, u);
            high = Mathf.Max(high, u);
            wide = Mathf.Max(wide, Mathf.Abs(Vector3.Dot(d, right)));
        }
        float height = high - low;
        if (height <= 1e-5f) return;
        Vector3 back = -forward;
        for (int k = 0; k < RidgeSpikes; k++)
        {
            float f = k / (float)(RidgeSpikes - 1);
            float at = Mathf.Lerp(low, high, Mathf.Lerp(0.38f, 0.86f, f));
            float slab = height * 0.07f;
            int pick = -1;
            float most = float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 d = v[i] - c;
                if (Mathf.Abs(Vector3.Dot(d, up) - at) > slab) continue;
                if (Mathf.Abs(Vector3.Dot(d, right)) > wide * 0.15f) continue;
                float b = Vector3.Dot(d, back);
                if (b > most) { most = b; pick = i; }
            }
            if (pick < 0) continue;
            int bi = Spinal(w[pick], bones);
            if (bi < 0 || bi >= binds.Length || bi >= bones.Length || bones[bi] == null) continue;

            float size = height * (0.09f + 0.05f * Mathf.Sin(Mathf.PI * f));
            float radius = size * 0.38f;
            Vector3 dir = (back * 0.75f + up * 0.55f).normalized;
            Vector3 root = v[pick] - dir * radius * 0.6f;
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> norms = new List<Vector3>();
            List<int> tris = new List<int>();
            Tube(verts, norms, tris, t => root + dir * (size * t) + up * (size * 0.25f * t * t), radius);
            string name = SpikeName + k;
            Clear(bones[bi], name);
            Renderer r = Attach(bones[bi], name, verts, norms, tris, binds[bi]);
            if (r != null) ridge.Add(r);
        }
    }

    // ---- geometry -----------------------------------------------------------------------------

    // A closed horn along path(t), t 0..1, tapering from radius to a point.
    private static void Tube(List<Vector3> verts, List<Vector3> norms, List<int> tris, System.Func<float, Vector3> path, float radius)
    {
        int start = verts.Count;
        Vector3 prevSide = Vector3.zero;
        for (int ring = 0; ring < Rings; ring++)
        {
            float t = ring / (float)(Rings - 1);
            Vector3 p = path(t);
            Vector3 along = (path(Mathf.Min(t + 0.02f, 1f)) - path(Mathf.Max(t - 0.02f, 0f))).normalized;
            Vector3 side = ring == 0 ? Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized
                                     : Vector3.Cross(Vector3.Cross(along, prevSide), along).normalized;
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(along, Vector3.forward).normalized;
            prevSide = side;
            Vector3 other = Vector3.Cross(along, side);
            float r = radius * (1f - t) * (1f - 0.25f * t) + radius * 0.02f;
            for (int s = 0; s < Sides; s++)
            {
                float ang = s * Mathf.PI * 2f / Sides;
                Vector3 n = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
                verts.Add(p + n * r);
                norms.Add(n);
            }
        }
        for (int ring = 0; ring < Rings - 1; ring++)
        {
            for (int s = 0; s < Sides; s++)
            {
                int a = start + ring * Sides + s;
                int b = start + ring * Sides + (s + 1) % Sides;
                int c = a + Sides;
                int d = b + Sides;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        // the tip, and a cap over the root (hidden in the fur, but closes the shadow)
        int tip = verts.Count;
        Vector3 end = path(1f);
        Vector3 endAlong = (end - path(0.97f)).normalized;
        verts.Add(end + endAlong * radius * 0.08f);
        norms.Add(endAlong);
        int last = start + (Rings - 1) * Sides;
        for (int s = 0; s < Sides; s++)
        {
            tris.Add(last + s); tris.Add(last + (s + 1) % Sides); tris.Add(tip);
        }
        int cap = verts.Count;
        Vector3 begin = path(0f);
        verts.Add(begin);
        norms.Add(-(path(0.02f) - begin).normalized);
        for (int s = 0; s < Sides; s++)
        {
            tris.Add(start + s); tris.Add(cap); tris.Add(start + (s + 1) % Sides);
        }
    }

    // Puts a mesh made in the body's model space on a bone: bindpose takes it into the bone's space.
    private Renderer Attach(Transform bone, string name, List<Vector3> verts, List<Vector3> norms, List<int> tris, Matrix4x4 bindpose)
    {
        if (bone == null || verts.Count == 0) return null;
        for (int i = 0; i < verts.Count; i++)
        {
            verts[i] = bindpose.MultiplyPoint3x4(verts[i]);
            norms[i] = bindpose.MultiplyVector(norms[i]).normalized;
        }
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        made.Add(mesh);

        GameObject go = new GameObject(name);
        go.layer = bone.gameObject.layer;
        go.transform.SetParent(bone, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material mat = BoneMaterial(head);
        if (mat != null) mr.sharedMaterial = mat;
        return mr;
    }

    // A copied ape (a corpse, a split-off body) brings our old pieces along: make them anew.
    private static void Clear(Transform bone, string name)
    {
        if (bone == null) return;
        for (int i = bone.childCount - 1; i >= 0; i--)
        {
            Transform child = bone.GetChild(i);
            if (child.name == name) Destroy(child.gameObject);
        }
    }

    private static Material BoneMaterial(Renderer like)
    {
        if (boneMat != null) return boneMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader != null)
        {
            boneMat = new Material(shader);
        }
        else if (like != null && like.sharedMaterial != null)
        {
            boneMat = new Material(like.sharedMaterial);
            if (boneMat.HasProperty("_BaseMap")) boneMat.SetTexture("_BaseMap", null);
            if (boneMat.HasProperty("_MainTex")) boneMat.SetTexture("_MainTex", null);
        }
        else
        {
            return null;
        }
        boneMat.name = "DreafulApe_Bone";
        if (boneMat.HasProperty("_BaseColor")) boneMat.SetColor("_BaseColor", BoneColour);
        if (boneMat.HasProperty("_Color")) boneMat.SetColor("_Color", BoneColour);
        if (boneMat.HasProperty("_Smoothness")) boneMat.SetFloat("_Smoothness", 0.3f);
        if (boneMat.HasProperty("_Metallic")) boneMat.SetFloat("_Metallic", 0f);
        if (boneMat.HasProperty("_Cull")) boneMat.SetFloat("_Cull", 0f);   // both sides: safe under a mirrored bone
        return boneMat;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        boneMat = null;
    }
}
