// DreafulApes: a floating word in the scene (like the APE ROYALE and SANDBOX buttons' names), drawn
// with the built-in font. It shows in the editor as well as in the game, reads from the object's
// front (+Z), and you can change the words, colour and size in the Inspector.
using UnityEngine;

[ExecuteAlways]
public class DreafulSceneLabel : MonoBehaviour
{
    public string text = "LABEL";
    public Color colour = Color.white;
    [Tooltip("Height of a capital letter, in metres.")]
    public float height = 0.075f;

    private TextMesh shown;

    private void OnEnable()
    {
        Make();
    }

    private void OnDisable()
    {
        if (shown == null) return;
        if (Application.isPlaying) Destroy(shown.gameObject);
        else DestroyImmediate(shown.gameObject);
        shown = null;
    }

    private void OnValidate()
    {
        if (shown != null) Fill();
    }

    private void Make()
    {
        if (shown != null) return;
        GameObject go = new GameObject("Words");
        // made fresh each time, never saved into the scene
        go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
        go.transform.SetParent(transform, false);
        // a TextMesh reads from behind its own +Z, so turn it to face out of this object's front
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        shown = go.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        shown.font = font;
        shown.fontSize = 64;
        shown.anchor = TextAnchor.MiddleCenter;
        shown.alignment = TextAlignment.Center;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font != null ? font.material : null;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Fill();
    }

    private void Fill()
    {
        shown.text = text;
        shown.color = colour;
        shown.characterSize = height / 6.4f;
    }
}
