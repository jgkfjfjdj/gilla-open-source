// DreafulApes: faster Play in the editor. Skips the script (domain) reload on entering Play mode; the
// game's code already resets its static state for this ([RuntimeInitializeOnLoadMethod] Forget()
// methods). Turn it off with Dreaful > Fast Play if something carries over between plays.
using UnityEditor;

[InitializeOnLoad]
public static class DreafulFastPlay
{
    // Off by default: skipping the reload froze Play on the map (state left over from the last
    // play). Opt in with Dreaful > Fast Play.
    private const string Key = "DreafulFastPlay.On";

    static DreafulFastPlay()
    {
        EditorApplication.delayCall += Apply;
    }

    private static void Apply()
    {
        bool on = EditorPrefs.GetBool(Key, false);
        EditorSettings.enterPlayModeOptionsEnabled = on;
        EditorSettings.enterPlayModeOptions = on ? EnterPlayModeOptions.DisableDomainReload : EnterPlayModeOptions.None;
    }

    [MenuItem("Dreaful/Fast Play")]
    private static void Toggle()
    {
        EditorPrefs.SetBool(Key, !EditorPrefs.GetBool(Key, false));
        Apply();
    }

    [MenuItem("Dreaful/Fast Play", true)]
    private static bool ToggleCheck()
    {
        Menu.SetChecked("Dreaful/Fast Play", EditorPrefs.GetBool(Key, false));
        return true;
    }
}
