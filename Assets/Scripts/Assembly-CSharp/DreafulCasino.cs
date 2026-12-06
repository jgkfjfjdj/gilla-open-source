// DreafulApes: the APE CASINO on the sandbox island. You gamble the game's own bolts (Coins), never
// real money, and the house has a small edge, like any casino:
//   SLOTS      bet 10, 50 or 100. Three reels: three 7s pays 40x, any other three of a kind 8x, a
//              pair gives your bet back. (Returns about 90% over time.)
//   COIN FLIP  call BANANA or BOLT for 25: right doubles it, wrong loses it.
//   WHEEL      20 a spin, eight slots: 0, 0, 0, 0, 10, 20, 40, 80 (about 94% back).
//   FREE BOLTS 50 bolts every ten minutes, so you can always play (DreafulFeatures sets both).
using System.Collections;
using UnityEngine;

public static class DreafulCasino
{
    // where it stands on the island (relative to DreafulSandbox.Origin)
    public static readonly Vector3 Spot = new Vector3(-35f, 0f, 20f);

    private static readonly string[] Symbols = { "7", "BANANA", "BOLT", "ROCKET", "SKULL" };
    private static readonly Color[] SymbolColours =
    {
        new Color(1f, 0.25f, 0.25f), new Color(1f, 0.9f, 0.2f), new Color(0.4f, 0.9f, 1f),
        new Color(0.9f, 0.5f, 1f), new Color(0.9f, 0.9f, 0.9f),
    };
    private static readonly int[] WheelPays = { 0, 10, 0, 20, 0, 40, 0, 80 };
    private const string FreeKey = "Dreaful.Casino.FreeAt";
    public static int FreeBolts = 50;
    public static int FreeEverySeconds = 600;

    private static CasinoRunner runner;
    private static TextMesh balance, slotText, flipText, wheelText, freeText;
    private static Transform wheel;
    private static bool slotBusy, flipBusy, wheelBusy;

    public static void Build(Transform world)
    {
        int layer = DreafulKit.WalkLayer();
        Vector3 o = DreafulSandbox.Origin + Spot;
        Transform root = new GameObject("ApeCasino").transform;
        root.SetParent(world, true);
        root.position = o;
        runner = root.gameObject.AddComponent<CasinoRunner>();

        Material wall = DreafulKit.Lit(new Color(0.16f, 0.08f, 0.2f));
        Material floor = DreafulKit.Lit(new Color(0.5f, 0.08f, 0.12f));
        Material gold = DreafulKit.Unlit(new Color(1f, 0.8f, 0.25f));
        Material neon = DreafulKit.Unlit(new Color(1f, 0.3f, 0.85f));
        Material cabinet = DreafulKit.Lit(new Color(0.25f, 0.25f, 0.32f));

        // the building: open at the front (toward -z, facing the plaza)
        DreafulKit.Box(root, new Vector3(0f, 0.1f, 0f), new Vector3(18f, 0.2f, 12f), floor, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(0f, 2.5f, 6f), new Vector3(18f, 5f, 0.3f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(9f, 2.5f, 0f), new Vector3(0.3f, 5f, 12f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(-9f, 2.5f, 0f), new Vector3(0.3f, 5f, 12f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(0f, 5.1f, 0f), new Vector3(18.4f, 0.3f, 12.4f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(-6.5f, 2.5f, -6f), new Vector3(5f, 5f, 0.3f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(6.5f, 2.5f, -6f), new Vector3(5f, 5f, 0.3f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(0f, 6.2f, -6.2f), new Vector3(12f, 1.8f, 0.3f), wall, true, 0f, layer);
        DreafulKit.Box(root, new Vector3(0f, 5.35f, -6.38f), new Vector3(12.2f, 0.08f, 0.05f), neon, false);
        DreafulKit.Box(root, new Vector3(0f, 7.05f, -6.38f), new Vector3(12.2f, 0.08f, 0.05f), neon, false);
        DreafulKit.Text(root, o + new Vector3(0f, 6.2f, -6.4f), Vector3.back, "APE CASINO", 1.2f, new Color(1f, 0.85f, 0.3f));
        balance = DreafulKit.Text(root, o + new Vector3(0f, 4.3f, 5.8f), Vector3.back, "", 0.45f, new Color(0.5f, 1f, 0.6f));

        // SLOTS
        Vector3 s = o + new Vector3(-5.5f, 0f, 4.6f);
        DreafulKit.Box(root, s - o + new Vector3(0f, 1.3f, 0f), new Vector3(3f, 2.6f, 1f), cabinet, true, 0f, layer);
        DreafulKit.Box(root, s - o + new Vector3(0f, 1.9f, -0.51f), new Vector3(2.6f, 0.8f, 0.02f), DreafulKit.Unlit(new Color(0.05f, 0.05f, 0.08f)), false);
        DreafulKit.Text(root, s + new Vector3(0f, 2.85f, -0.52f), Vector3.back, "SLOTS", 0.35f, gold.color);
        slotText = DreafulKit.Text(root, s + new Vector3(0f, 1.9f, -0.54f), Vector3.back, "7  7  7", 0.32f, Color.white);
        KitButton.Make(root, s + new Vector3(-0.9f, 1.05f, -0.6f), Vector3.back, new Vector3(0.7f, 0.35f, 0.15f), "SPIN 10", new Color(0.4f, 1f, 0.5f), () => Slots(10));
        KitButton.Make(root, s + new Vector3(0f, 1.05f, -0.6f), Vector3.back, new Vector3(0.7f, 0.35f, 0.15f), "SPIN 50", new Color(1f, 0.85f, 0.3f), () => Slots(50));
        KitButton.Make(root, s + new Vector3(0.9f, 1.05f, -0.6f), Vector3.back, new Vector3(0.7f, 0.35f, 0.15f), "SPIN 100", new Color(1f, 0.4f, 0.4f), () => Slots(100));

        // COIN FLIP
        Vector3 c = o + new Vector3(0f, 0f, 4.6f);
        DreafulKit.Box(root, c - o + new Vector3(0f, 0.5f, 0f), new Vector3(3f, 1f, 1.4f), cabinet, true, 0f, layer);
        DreafulKit.Text(root, c + new Vector3(0f, 2.85f, 0.2f), Vector3.back, "COIN FLIP - 25", 0.35f, gold.color);
        flipText = DreafulKit.Text(root, c + new Vector3(0f, 2.2f, 0.2f), Vector3.back, "CALL IT!", 0.3f, Color.white);
        KitButton.Make(root, c + new Vector3(-0.7f, 1.2f, -0.2f), Vector3.back, new Vector3(1f, 0.35f, 0.15f), "BANANA", SymbolColours[1], () => Flip(0));
        KitButton.Make(root, c + new Vector3(0.7f, 1.2f, -0.2f), Vector3.back, new Vector3(1f, 0.35f, 0.15f), "BOLT", SymbolColours[2], () => Flip(1));

        // WHEEL
        Vector3 w = o + new Vector3(5.5f, 0f, 5.2f);
        wheel = new GameObject("Wheel").transform;
        wheel.SetParent(root, true);
        wheel.position = w + new Vector3(0f, 2.3f, 0f);
        wheel.rotation = Quaternion.identity;
        DreafulKit.Shape(wheel, DreafulKit.Cylinder, Vector3.zero, new Vector3(3f, 0.05f, 3f), cabinet, Quaternion.Euler(90f, 0f, 0f), false);
        for (int i = 0; i < 8; i++)
        {
            Quaternion q = Quaternion.Euler(0f, 0f, i * 45f);
            Color seg = WheelPays[i] == 0 ? new Color(0.3f, 0.3f, 0.35f) : Color.Lerp(new Color(0.4f, 1f, 0.5f), new Color(1f, 0.3f, 0.3f), WheelPays[i] / 80f);
            GameObject spoke = DreafulKit.Box(wheel, q * new Vector3(0f, 0.85f, -0.07f), new Vector3(0.45f, 1.1f, 0.04f), DreafulKit.Unlit(seg), false);
            spoke.transform.localRotation = q;
            TextMesh t = DreafulKit.Text(wheel, wheel.position + q * new Vector3(0f, 1.05f, -0.1f), Vector3.back, WheelPays[i].ToString(), 0.22f, Color.black);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
        }
        DreafulKit.Box(root, w - o + new Vector3(0f, 3.95f, -0.12f), new Vector3(0.15f, 0.35f, 0.05f), gold, false);
        DreafulKit.Text(root, w + new Vector3(0f, 4.45f, -0.15f), Vector3.back, "WHEEL - 20", 0.35f, gold.color);
        wheelText = DreafulKit.Text(root, w + new Vector3(0f, 0.55f, -0.6f), Vector3.back, "", 0.25f, Color.white);
        KitButton.Make(root, w + new Vector3(0f, 1.05f, -0.7f), Vector3.back, new Vector3(1f, 0.35f, 0.15f), "SPIN", new Color(1f, 0.6f, 0.2f), Wheel);

        // FREE BOLTS, by the door
        Vector3 f = o + new Vector3(-6.5f, 0f, -5.4f);
        freeText = DreafulKit.Text(root, f + new Vector3(0f, 2.1f, -0.2f), Vector3.back, "", 0.22f, Color.white);
        KitButton.Make(root, f + new Vector3(0f, 1.4f, -0.3f), Vector3.back, new Vector3(1.4f, 0.4f, 0.15f), "FREE " + FreeBolts + " BOLTS", new Color(0.4f, 1f, 0.5f), Free);
    }

    public static void Tick()
    {
        if (balance != null) balance.text = "YOUR BOLTS: " + Coins.BoltsText;
        if (freeText != null)
        {
            int wait = FreeWait();
            freeText.text = wait <= 0 ? "READY!" : string.Format("NEXT IN {0}:{1:00}", wait / 60, wait % 60);
        }
    }

    private static bool Pay(int amount, string what)
    {
        if (Coins.Bolts < amount)
        {
            DreafulSandbox.Say("NOT ENOUGH BOLTS - MINE SOME IN THE QUARRY");
            return false;
        }
        Coins.SpendBolts(amount, what);
        return true;
    }

    private static void Win(int amount, Vector3 at)
    {
        if (amount <= 0) return;
        Coins.AddBolts(amount);
        DreafulKit.Play(DreafulKit.Ding, at, 0.8f);
        DreafulGoreFx.Burst(at, new Color(1f, 0.85f, 0.25f), Mathf.Clamp(amount / 5, 4, 30), 4f, 1.5f, 0.06f, true);
    }

    private static void Slots(int bet)
    {
        if (slotBusy || !Pay(bet, "casino_slots")) return;
        runner.StartCoroutine(SlotSpin(bet));
    }

    private static IEnumerator SlotSpin(int bet)
    {
        slotBusy = true;
        int[] reel = new int[3];
        for (int i = 0; i < 3; i++) reel[i] = Roll();
        float end = Time.time + 1.4f;
        while (Time.time < end)
        {
            slotText.text = Symbols[Random.Range(0, 5)] + "  " + Symbols[Random.Range(0, 5)] + "  " + Symbols[Random.Range(0, 5)];
            DreafulKit.Play(DreafulKit.Click, slotText.transform.position, 0.2f);
            yield return new WaitForSeconds(0.08f);
        }
        slotText.text = Symbols[reel[0]] + "  " + Symbols[reel[1]] + "  " + Symbols[reel[2]];
        int pay = 0;
        if (reel[0] == reel[1] && reel[1] == reel[2]) pay = bet * (reel[0] == 0 ? 40 : 8);
        else if (reel[0] == reel[1] || reel[1] == reel[2] || reel[0] == reel[2]) pay = bet;
        slotText.color = pay > bet ? new Color(1f, 0.85f, 0.3f) : Color.white;
        Win(pay, slotText.transform.position);
        DreafulSandbox.Say(pay > bet ? "JACKPOT! +" + pay + " BOLTS" : pay > 0 ? "A PAIR: YOUR " + pay + " BACK" : "NO LUCK");
        slotBusy = false;
    }

    // 7 is rarer than the rest
    private static int Roll()
    {
        int r = Random.Range(0, 100);
        return r < 12 ? 0 : 1 + (r - 12) * 4 / 88;
    }

    private static void Flip(int call)
    {
        if (flipBusy || !Pay(25, "casino_flip")) return;
        runner.StartCoroutine(FlipSpin(call));
    }

    private static IEnumerator FlipSpin(int call)
    {
        flipBusy = true;
        int side = Random.Range(0, 2);
        for (int i = 0; i < 10; i++)
        {
            flipText.text = i % 2 == 0 ? "BANANA" : "BOLT";
            yield return new WaitForSeconds(0.09f);
        }
        flipText.text = side == 0 ? "BANANA" : "BOLT";
        bool won = side == call;
        if (won) Win(50, flipText.transform.position);
        DreafulSandbox.Say(won ? "YOU CALLED IT! +50" : "WRONG CALL");
        flipBusy = false;
    }

    private static void Wheel()
    {
        if (wheelBusy || !Pay(20, "casino_wheel")) return;
        runner.StartCoroutine(WheelSpin());
    }

    private static IEnumerator WheelSpin()
    {
        wheelBusy = true;
        int slot = Random.Range(0, 8);
        float from = wheel.localEulerAngles.z;
        // the segment under the pointer (at the top) is the one at -slot*45 degrees
        float to = 360f * 4f + (-slot * 45f) - (from % 360f) + from;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 3f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            wheel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, e));
            yield return null;
        }
        int pay = WheelPays[slot];
        wheelText.text = pay > 0 ? "WON " + pay + "!" : "NOTHING";
        Win(pay, wheel.position);
        wheelBusy = false;
    }

    private static int FreeWait()
    {
        long at;
        long.TryParse(PlayerPrefs.GetString(FreeKey, "0"), out at);
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return (int)Mathf.Max(0, at - now);
    }

    private static void Free()
    {
        int wait = FreeWait();
        if (wait > 0)
        {
            DreafulSandbox.Say(string.Format("FREE BOLTS AGAIN IN {0}:{1:00}", wait / 60, wait % 60));
            return;
        }
        PlayerPrefs.SetString(FreeKey, (System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + FreeEverySeconds).ToString());
        PlayerPrefs.Save();
        Win(FreeBolts, freeText.transform.position);
        DreafulSandbox.Say("+" + FreeBolts + " FREE BOLTS");
    }
}

public class CasinoRunner : MonoBehaviour
{
    private float next;

    private void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.5f;
        DreafulCasino.Tick();
    }
}
