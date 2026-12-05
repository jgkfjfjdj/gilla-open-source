// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public class DreafulSpawnables : ScriptableObject
{
	public GameObject dynamite;
	public GameObject dummy;
	public GameObject egg;
	public GameObject bearTrap;
	public GameObject pickaxe;
	private static DreafulSpawnables loaded;

	public static DreafulSpawnables Get()
	{
		if (loaded == null)
		{
			loaded = Resources.Load<DreafulSpawnables>("DreafulSpawnables");
		}
		return loaded;
	}
}
