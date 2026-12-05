// DreafulApes test helper: in a batch-mode Play, searches a song, plays the first result and logs
// whether audio arrived and the boombox was set up for carrying.
//   Unity.exe -batchmode -projectPath ... -executeMethod DreafulMusicTest.Run -logFile music.log
// Entering Play reloads scripts, so the test keeps its state in SessionState and re-hooks itself.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class DreafulMusicTest
{
    private const string On = "DreafulMusicTest.On";
    private const string Step = "DreafulMusicTest.Step";
    private static float playStart = -1f;

    static DreafulMusicTest()
    {
        if (SessionState.GetBool(On, false))
        {
            EditorApplication.update += Tick;
        }
    }

    public static void Run()
    {
        SessionState.SetBool(On, true);
        SessionState.SetInt(Step, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Loading.unity");
        EditorApplication.EnterPlaymode();
    }

    private static void Log(string s) { Debug.Log("[DreafulMusicTest] " + s); }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (playStart < 0f) playStart = Time.realtimeSinceStartup;
        float t = Time.realtimeSinceStartup - playStart;
        int step = SessionState.GetInt(Step, 0);
        if (step == 0 && DreafulBoombox.Instance != null && t > 55f)
        {
            step = 1;
            Log("boombox found, grab attached: " + (DreafulBoomboxGrab.Instance != null) + "; glass shader: " + (Shader.Find("Dreaful/Glass") != null));
            DreafulMusic.Search("blinding lights");
        }
        else if (step == 1 && !DreafulMusic.Searching && DreafulMusic.Results.Count > 0)
        {
            step = 2;
            foreach (DreafulMusic.Result r in DreafulMusic.Results) Log("result: " + r.Label + (r.full ? " (full)" : " (30s)"));
            DreafulMusic.Pick(0);
        }
        else if (step == 2 || step == 4)
        {
            DreafulMusic m = Object.FindAnyObjectByType<DreafulMusic>();
            AudioSource s = m != null ? m.GetComponent<AudioSource>() : null;
            if (s != null && s.isPlaying && s.clip != null && s.time > 0.5f)
            {
                Log("PLAYING " + DreafulMusic.NowPlaying + " (" + s.clip.length.ToString("F0") + " s clip, at " + s.time.ToString("F1") + " s)");
                int full = DreafulMusic.Results.FindIndex(r => r.full);
                if (step == 2 && full >= 0) { DreafulMusic.Pick(full); step = 4; }
                else step = 5;
            }
        }
        SessionState.SetInt(Step, step);
        if (step == 5 || t > 200f)
        {
            Log("done at step " + step + " after " + t.ToString("F0") + " s, status '" + DreafulMusic.Status + "'");
            SessionState.SetBool(On, false);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }
}
