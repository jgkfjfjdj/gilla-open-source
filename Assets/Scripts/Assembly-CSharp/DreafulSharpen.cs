// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public static class DreafulSharpen
{
	public const float Strength = 0.75f;
	private static readonly int Id = Shader.PropertyToID("_DreafulSharpen");

	public static void Set(float strength)
	{
		Shader.SetGlobalFloat(Id, strength);
	}

	[RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)1)]
	private static void Boot()
	{
		Shader.SetGlobalFloat(Id, 0.75f);
	}
}
