// DreafulApes: the shop's big glowing word used to spell the old name in 3D letters (ShopWordDreaful,
// baked into the scene's static batch). When a scene loads this hides that word and puts the new
// name in its place, in the same glowing letter material and on the same steel rail, made of the
// game's own 5x7 pixel letters (PixelFont) pushed out into blocks, on two lines so it fits the
// space the old word had. The old word's collider gives way to a box round the new letters, so the
// sign can still be climbed and stood on.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DreafulApesSign
{
    private const string OldWord = "ShopWordDreaful";
    private const string NewName = "DreafulApes_ShopWord";
    private static readonly string[] Lines = { "DREAFUL", "APES" };

    // where the old letters stood, in the word's own space: front is +z (its "Front" marker),
    // so to someone reading it the line runs from +x to -x
    private static readonly Vector3 LetterMin = new Vector3(-0.604f, -0.004f, 0.05f);
    private static readonly Vector3 LetterMax = new Vector3(0.593f, 0.386f, 0.12f);
    private static readonly Vector3 RailCentre = new Vector3(0.0623f, 0.11f, 0.027f);
    private static readonly Vector3 RailExtent = new Vector3(0.521f, 0.011f, 0.027f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Replace(SceneManager.GetSceneAt(i));
        }
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Replace(scene);
    }

    private static void Replace(Scene scene)
    {
        if (!scene.isLoaded) return;
        MeshCollider[] all = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            MeshCollider old = all[i];
            if (old == null || old.gameObject.scene != scene || old.name != OldWord) continue;
            if (old.transform.Find(NewName) != null) continue;
            MeshRenderer renderer = old.GetComponent<MeshRenderer>();
            Material[] mats = renderer != null ? renderer.sharedMaterials : new Material[0];
            Material rail = mats.Length > 0 ? mats[0] : null;
            Material glow = mats.Length > 1 ? mats[1] : rail;
            if (renderer != null) renderer.enabled = false;
            old.enabled = false;
            Build(old.transform, rail, glow, old.gameObject.layer);
        }
    }

    private static void Build(Transform parent, Material rail, Material glow, int layer)
    {
        int cols = 0;
        foreach (string line in Lines) cols = Mathf.Max(cols, PixelFont.Measure(line));
        int rows = Lines.Length * PixelFont.H + (Lines.Length - 1);
        Vector3 size = LetterMax - LetterMin;
        float px = Mathf.Min(size.x / cols, size.y / rows);
        float midX = (LetterMin.x + LetterMax.x) * 0.5f;
        float midY = (LetterMin.y + LetterMax.y) * 0.5f;
        float top = midY + rows * px * 0.5f;

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<int> letterTris = new List<int>();
        List<int> railTris = new List<int>();
        for (int l = 0; l < Lines.Length; l++)
        {
            string text = Lines[l];
            int width = PixelFont.Measure(text);
            // each line centred; column 0 is the reader's left, which is +x
            float left = midX + width * px * 0.5f;
            float lineTop = top - l * (PixelFont.H + 1) * px;
            for (int ch = 0; ch < text.Length; ch++)
            {
                for (int row = 0; row < PixelFont.H; row++)
                {
                    for (int col = 0; col < PixelFont.W; col++)
                    {
                        if (!PixelFont.Lit(text[ch], col, row)) continue;
                        int c = ch * 6 + col;
                        float x1 = left - c * px;
                        float x0 = x1 - px;
                        float y1 = lineTop - row * px;
                        float y0 = y1 - px;
                        bool l1 = col > 0 && PixelFont.Lit(text[ch], col - 1, row);           // reader's left: +x
                        bool r1 = col < PixelFont.W - 1 && PixelFont.Lit(text[ch], col + 1, row);
                        bool u1 = row > 0 && PixelFont.Lit(text[ch], col, row - 1);
                        bool d1 = row < PixelFont.H - 1 && PixelFont.Lit(text[ch], col, row + 1);
                        Box(verts, norms, letterTris, new Vector3(x0, y0, LetterMin.z), new Vector3(x1, y1, LetterMax.z), r1, l1, d1, u1);
                    }
                }
            }
        }
        // the steel rail the letters hang on, stretched to the new width
        float railHalf = Mathf.Max(RailExtent.x, cols * px * 0.5f);
        Vector3 rc = new Vector3(midX, RailCentre.y, RailCentre.z);
        Box(verts, norms, railTris, rc - new Vector3(railHalf, RailExtent.y, RailExtent.z), rc + new Vector3(railHalf, RailExtent.y, RailExtent.z), false, false, false, false);

        Mesh mesh = new Mesh();
        mesh.name = NewName;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(railTris, 0);
        mesh.SetTriangles(letterTris, 1);
        mesh.RecalculateBounds();

        GameObject go = new GameObject(NewName);
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { rail, glow };
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;
    }

    // A block from a to b, skipping the faces that a lit neighbour covers (-x, +x, -y, +y).
    private static void Box(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, bool skipMinX, bool skipMaxX, bool skipMinY, bool skipMaxY)
    {
        Vector3 p000 = new Vector3(a.x, a.y, a.z), p100 = new Vector3(b.x, a.y, a.z);
        Vector3 p010 = new Vector3(a.x, b.y, a.z), p110 = new Vector3(b.x, b.y, a.z);
        Vector3 p001 = new Vector3(a.x, a.y, b.z), p101 = new Vector3(b.x, a.y, b.z);
        Vector3 p011 = new Vector3(a.x, b.y, b.z), p111 = new Vector3(b.x, b.y, b.z);
        Quad(v, n, t, p001, p101, p111, p011, Vector3.forward);   // front (+z)
        Quad(v, n, t, p000, p010, p110, p100, Vector3.back);
        if (!skipMinX) Quad(v, n, t, p000, p001, p011, p010, Vector3.left);
        if (!skipMaxX) Quad(v, n, t, p100, p110, p111, p101, Vector3.right);
        if (!skipMinY) Quad(v, n, t, p000, p100, p101, p001, Vector3.down);
        if (!skipMaxY) Quad(v, n, t, p010, p011, p111, p110, Vector3.up);
    }

    private static void Quad(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
        // Unity draws a triangle's front where Cross(b - a, c - a) points: make that outward
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f)
        {
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        else
        {
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
            t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }
    }
}
