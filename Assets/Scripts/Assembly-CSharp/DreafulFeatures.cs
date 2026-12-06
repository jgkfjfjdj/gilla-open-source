// DreafulApes: one object in the Main scene ("DreafulApes Features") with a switch and the main
// settings for every feature that's built in code (APE ROYALE, SANDBOX, space, the casino, moves,
// gore, the loading show). Change them in the Inspector; with no such object in the scene the
// defaults below are used. The loading show's switch takes effect from the next launch (the Loading
// scene comes before this one), so it's remembered in PlayerPrefs.
using UnityEngine;

[DisallowMultipleComponent]
public class DreafulFeatures : MonoBehaviour
{
    public const string LoadingShowKey = "Dreaful.Features.LoadingShow";

    [Header("Modes")]
    [Tooltip("The APE ROYALE gun battle royale (its lobby, button and arena).")]
    public bool apeRoyale = true;
    [Tooltip("The SANDBOX lobby: building, cars, mining, the casino and the rocket to space.")]
    public bool sandbox = true;

    [Header("Moves")]
    public bool flips = true;
    [Tooltip("Only ever in the SANDBOX lobby (and in space).")]
    public bool jetpack = true;
    [Range(0.3f, 1.5f)] public float flipSeconds = 0.62f;
    [Range(2f, 10f)] public float flipJump = 5.4f;
    [Range(0.5f, 15f)] public float jetpackFuelSeconds = 3.5f;
    [Range(1f, 30f)] public float jetpackLift = 9f;
    [Range(2f, 30f)] public float jetpackTopSpeed = 10f;

    [Header("APE ROYALE")]
    [Range(1, 24)] public int royaleLeastPlayers = 2;
    public float royaleCountdownSeconds = 10f;
    public float royaleFightSeconds = 210f;
    [Tooltip("How long the storm waits before it starts closing in.")]
    public float royaleCalmSeconds = 25f;
    public float royaleShrinkSeconds = 150f;
    public float royaleStartRadius = 52f;
    public float royaleEndRadius = 4f;
    [Tooltip("Health lost per second outside the storm ring.")]
    public float royaleStormDamage = 7f;

    [Header("SANDBOX")]
    [Range(10, 1000)] public int mostPiecesEach = 250;
    [Tooltip("Gravity on the Moon and on Mars (Earth is the project's own setting).")]
    public float moonGravity = 1.62f;
    public float marsGravity = 3.71f;

    [Header("APE CASINO")]
    public int freeBolts = 50;
    public int freeBoltsEveryMinutes = 10;

    [Header("Gore and effects")]
    [Tooltip("Blood, splats and bursting apes. Off: hits and knockouts only show sparks.")]
    public bool gore = true;
    [Range(20, 1000)] public int mostFlyingBits = 260;
    [Range(0, 300)] public int mostBloodSplats = 70;

    [Header("Loading screen")]
    [Tooltip("Apes running through explosions behind the loading panel (from the next launch).")]
    public bool loadingShow = true;

    public static DreafulFeatures Current { get; private set; }

    private void Awake()
    {
        Current = this;
        Apply();
    }

    private void OnValidate()
    {
        if (Application.isPlaying) Apply();
    }

    private void Start()
    {
        // a switched-off mode's button goes too
        foreach (DreafulModeButton b in FindObjectsByType<DreafulModeButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if ((b.room == "ROYALE" && !apeRoyale) || (b.room == "SANDBOX" && !sandbox))
            {
                Transform root = b.transform.parent != null ? b.transform.parent : b.transform;
                root.gameObject.SetActive(false);
            }
        }
    }

    public void Apply()
    {
        DreafulRoyale.Enabled = apeRoyale;
        DreafulSandbox.Enabled = sandbox;

        DreafulMoves.FlipsOn = flips;
        DreafulMoves.JetpackOn = jetpack;
        DreafulMoves.FlipSeconds = flipSeconds;
        DreafulMoves.FlipUp = flipJump;
        DreafulMoves.FuelSeconds = jetpackFuelSeconds;
        DreafulMoves.JetLift = jetpackLift;
        DreafulMoves.JetTopSpeed = jetpackTopSpeed;

        DreafulRoyale.LeastPlayers = royaleLeastPlayers;
        DreafulRoyale.CountdownSeconds = royaleCountdownSeconds;
        DreafulRoyale.FightSeconds = Mathf.Max(30f, royaleFightSeconds);
        DreafulRoyale.CalmSeconds = royaleCalmSeconds;
        DreafulRoyale.ShrinkSeconds = Mathf.Max(1f, royaleShrinkSeconds);
        DreafulRoyale.StartRadius = royaleStartRadius;
        DreafulRoyale.EndRadius = royaleEndRadius;
        DreafulRoyale.StormPerSecond = royaleStormDamage;

        DreafulSandbox.MostPiecesEach = mostPiecesEach;
        DreafulSpace.MoonGravity = moonGravity;
        DreafulSpace.MarsGravity = marsGravity;

        DreafulCasino.FreeBolts = Mathf.Max(0, freeBolts);
        DreafulCasino.FreeEverySeconds = Mathf.Max(0, freeBoltsEveryMinutes) * 60;

        DreafulGoreFx.Gore = gore;
        DreafulGoreFx.MostBits = mostFlyingBits;
        DreafulGoreFx.MostSplats = mostBloodSplats;

        if (PlayerPrefs.GetInt(LoadingShowKey, 1) != (loadingShow ? 1 : 0))
        {
            PlayerPrefs.SetInt(LoadingShowKey, loadingShow ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
