// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public class DreafulGoreAssets : ScriptableObject
{
    [Serializable]
    public class Piece
    {
        [Tooltip("The bone it goes on.")]
        public string bone;
        public GoreSection section;
        public Mesh mesh;
        public Material material;
        [Tooltip("How much of a wound's radius it's gone from, in the middle of it. Past that, it's left standing in the hole.")]
        public float gone;
    }

    [Tooltip("Dreaful/ApeWounded, with its flesh and noise photos: a wounded body's fur is a copy of this.")]
    public Material wound;
    [Tooltip("Dreaful/GoreInside, its bone photo: what the bones are drawn with, on each wounded body a copy of it.")]
    public Material bone;
    public Piece[] pieces;
    [Tooltip("The bits that fly out of a punch.")]
    public Mesh chunk;
    public Material chunkMaterial;
    [Tooltip("The chips of bone that fly out with them.")]
    public Material chipMaterial;
    [Tooltip("Dreaful/GoreCrater, the flesh photo: a wound's walls.")]
    public Material lump;
    [Tooltip("Dreaful/GoreSpray: the droplets of a punch's blood.")]
    public Material spray;
    [Tooltip("Dreaful/GoreStrand: the strands still joining what's come apart (DreafulStrands).")]
    public Material strand;
    [Tooltip("Dreaful/BloodSplat: blood on the floors and walls (DreafulSplatter).")]
    public Material splat;
    [Tooltip("Dreaful/BloodSplat, lit by its own probes: blood on someone's fur (DreafulBloodied).")]
    public Material stain;
    [Tooltip("The sound of a punch landing, one at random (Tools/dreaful_punch_sounds.py).")]
    public AudioClip[] punchSounds;
}
