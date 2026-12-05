// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;

public class DreafulStainKept : MonoBehaviour
{
	public DreafulStains.Sheet sheet;

	private void OnDestroy()
	{
		if (sheet != null)
		{
			sheet.users--;
		}
	}
}
