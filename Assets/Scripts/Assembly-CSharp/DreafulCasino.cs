// DreafulApes: the APE CASINO on the sandbox island. You gamble the game's own bolts (Coins), never
// real money, and the house has a small edge, like any casino:
//   SLOTS      bet 10, 50 or 100. Three reels: three 7s pays 40x, any other three of a kind 8x, a
//              pair gives your bet back. (Returns about 90% over time.)
//   COIN FLIP  call BANANA or BOLT for 25: right doubles it, wrong loses it.
//   WHEEL      20 a spin, eight slots: 0, 0, 0, 0, 10, 20, 40, 80 (about 94% back).
//   FREE BOLTS 50 bolts every ten minutes, so you can always play.
// The bank decides: with a PlayFab title set, every bet goes to the server's script
// (CloudScript/dreaful-cloudscript.js, "Casino"), which takes the bet, rolls, pays and answers with
// your new balance; the numbers above are the script's, so change them there. Only a test build with
// no PlayFab title plays here, with local bolts (DreafulFeatures' free-bolts settings are for that).
// Big wins are told to everyone in the room over Fusion (NetworkApe.RPC_SbJackpot).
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

    // What a game came out as: from the server (the bank) or, with no PlayFab title, rolled here.
    private class Result
    {
        public bool done;
        public string why = "";
        public int[] reels;
        public int win;
        public int slot = -1;
        public int side = -1;
        public int wait;
    }

    // Can a bet of this size go in right now? Says why not on the HUD.
    private static bool Ready(int bet)
    {
        if (DreafulCloud.HasBank && !DreafulCloud.BankReady)
        {
            DreafulSandbox.Say(DreafulCloud.BankWait);
            return false;
        }
        if (Coins.Bolts < bet)
        {
            DreafulSandbox.Say("NOT ENOUGH BOLTS - MINE SOME IN THE QUARRY");
            return false;
        }
        return true;
    }

    // Plays a game. With the bank, the server takes the bet, rolls and pays, and sets the balance;
    // the answer arrives a moment later (the result's 'done'). Without one it's settled here at once.
    private static Result Ask(string game, int bet, int pick)
    {
        Result r = new Result();
        if (DreafulCloud.HasBank)
        {
            DreafulCloud.Casino(game, bet, pick,
                reply =>
                {
                    r.why = reply.refused ?? "";
                    r.reels = reply.reels;
                    r.win = reply.win;
                    r.slot = reply.slot;
                    r.side = reply.side;
                    r.wait = reply.wait;
                    if (game == "free" && reply.wait > 0) RememberFree(reply.wait);
                    r.done = true;
                },
                why =>
                {
                    r.why = string.IsNullOrEmpty(why) ? "the bank didn't answer" : why;
                    r.done = true;
                });
            return r;
        }
        LocalRoll(game, bet, pick, r);
        r.done = true;
        return r;
    }

    // the same odds as the server's script, for test builds with no PlayFab title
    private static void LocalRoll(string game, int bet, int pick, Result r)
    {
        if (game == "free")
        {
            int wait = FreeWait();
            if (wait > 0) { r.why = "wait"; r.wait = wait; return; }
            RememberFree(FreeEverySeconds);
            r.win = FreeBolts;
            Coins.AddBoltsHere(r.win);
            return;
        }
        Coins.AddBoltsHere(-bet);
        if (game == "slots")
        {
            r.reels = new int[] { Roll(), Roll(), Roll() };
            if (r.reels[0] == r.reels[1] && r.reels[1] == r.reels[2]) r.win = bet * (r.reels[0] == 0 ? 40 : 8);
            else if (r.reels[0] == r.reels[1] || r.reels[1] == r.reels[2] || r.reels[0] == r.reels[2]) r.win = bet;
        }
        else if (game == "flip")
        {
            r.side = Random.Range(0, 2);
            if (r.side == pick) r.win = 50;
        }
        else
        {
            r.slot = Random.Range(0, WheelPays.Length);
            r.win = WheelPays[r.slot];
        }
        Coins.AddBoltsHere(r.win);
    }

    // 7 is rarer than the rest
    private static int Roll()
    {
        int r = Random.Range(0, 100);
        return r < 12 ? 0 : 1 + (r - 12) * 4 / 88;
    }

    // waits for the bank's answer while the animation runs (at most 15 seconds)
    private static bool Waiting(Result r, float started)
    {
        return !r.done && Time.time < started + 15f;
    }

    private static bool Failed(Result r, TextMesh shown)
    {
        if (r.done && string.IsNullOrEmpty(r.why)) return false;
        string why = r.done ? r.why : "the bank didn't answer";
        shown.text = "TRY AGAIN";
        shown.color = Color.white;
        DreafulSandbox.Say("NO BET: " + why.ToUpperInvariant());
        Debug.LogWarning("[DreafulCasino] no bet: " + why);
        return true;
    }

    private static void Won(int amount, int bet, Vector3 at, byte game)
    {
        if (amount <= 0) return;
        DreafulKit.Play(DreafulKit.Ding, at, 0.8f);
        DreafulGoreFx.Burst(at, new Color(1f, 0.85f, 0.25f), Mathf.Clamp(amount / 5, 4, 30), 4f, 1.5f, 0.06f, true);
        // a big win is told to everyone in the room, over Fusion
        if (amount >= bet * 8 && amount >= 200)
        {
            NetworkApe me = NetworkApe.Local;
            if (me != null && me.RoyReady) me.RPC_SbJackpot(game, amount);
        }
    }

    // someone in the room (maybe you) won big
    public static void JackpotHere(NetworkApe who, byte game, int amount)
    {
        string name = who != null && !string.IsNullOrEmpty(who.PlayerName) ? who.PlayerName.ToUpperInvariant() : "SOMEONE";
        string where = game == 0 ? "THE SLOTS" : game == 1 ? "THE COIN FLIP" : "THE WHEEL";
        DreafulSandbox.Say(name + " WON " + amount.ToString("N0") + " BOLTS ON " + where + "!", 4f);
        Vector3 sign = DreafulSandbox.Origin + Spot + new Vector3(0f, 6.2f, -6.4f);
        DreafulGoreFx.Burst(sign, new Color(1f, 0.85f, 0.25f), 30, 6f, 2f, 0.08f, true);
        DreafulKit.Play(DreafulKit.Ding, sign, 1f);
    }

    private static void Slots(int bet)
    {
        if (slotBusy || !Ready(bet)) return;
        runner.StartCoroutine(SlotSpin(bet));
    }

    private static IEnumerator SlotSpin(int bet)
    {
        slotBusy = true;
        float started = Time.time;
        Result r = Ask("slots", bet, 0);
        slotText.color = Color.white;
        while (Time.time < started + 1.4f || Waiting(r, started))
        {
            slotText.text = Symbols[Random.Range(0, 5)] + "  " + Symbols[Random.Range(0, 5)] + "  " + Symbols[Random.Range(0, 5)];
            DreafulKit.Play(DreafulKit.Click, slotText.transform.position, 0.2f);
            yield return new WaitForSeconds(0.08f);
        }
        if (Failed(r, slotText) || r.reels == null || r.reels.Length < 3)
        {
            slotBusy = false;
            yield break;
        }
        int[] reel = r.reels;
        slotText.text = Sym(reel[0]) + "  " + Sym(reel[1]) + "  " + Sym(reel[2]);
        int pay = r.win;
        slotText.color = pay > bet ? new Color(1f, 0.85f, 0.3f) : Color.white;
        Won(pay, bet, slotText.transform.position, 0);
        DreafulSandbox.Say(pay > bet ? "JACKPOT! +" + pay + " BOLTS" : pay > 0 ? "A PAIR: YOUR " + pay + " BACK" : "NO LUCK");
        slotBusy = false;
    }

    private static string Sym(int i)
    {
        return Symbols[Mathf.Clamp(i, 0, Symbols.Length - 1)];
    }

    private static void Flip(int call)
    {
        if (flipBusy || !Ready(25)) return;
        runner.StartCoroutine(FlipSpin(call));
    }

    private static IEnumerator FlipSpin(int call)
    {
        flipBusy = true;
        float started = Time.time;
        Result r = Ask("flip", 25, call);
        int i = 0;
        while (i < 10 || Waiting(r, started))
        {
            flipText.text = i % 2 == 0 ? "BANANA" : "BOLT";
            i++;
            yield return new WaitForSeconds(0.09f);
        }
        if (Failed(r, flipText) || r.side < 0)
        {
            flipBusy = false;
            yield break;
        }
        flipText.text = r.side == 0 ? "BANANA" : "BOLT";
        bool won = r.win > 0;
        Won(r.win, 25, flipText.transform.position, 1);
        DreafulSandbox.Say(won ? "YOU CALLED IT! +" + r.win : "WRONG CALL");
        flipBusy = false;
    }

    private static void Wheel()
    {
        if (wheelBusy || !Ready(20)) return;
        runner.StartCoroutine(WheelSpin());
    }

    private static IEnumerator WheelSpin()
    {
        wheelBusy = true;
        float started = Time.time;
        Result r = Ask("wheel", 20, 0);
        wheelText.text = "";
        // spin freely until the answer is in
        float angle = wheel.localEulerAngles.z;
        while (Time.time < started + 0.6f || Waiting(r, started))
        {
            angle -= 540f * Time.deltaTime;
            wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
            yield return null;
        }
        if (Failed(r, wheelText) || r.slot < 0)
        {
            wheelBusy = false;
            yield break;
        }
        // then slow down onto the segment it landed on: the one at -slot*45 degrees sits under
        // the pointer at the top. At least one more full turn, always going the same way.
        float target = -r.slot * 45f;
        float to = angle - 360f - Mathf.Repeat(angle - target, 360f);
        float from = angle;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 2.4f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            wheel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, e));
            yield return null;
        }
        int pay = r.win;
        wheelText.text = pay > 0 ? "WON " + pay + "!" : "NOTHING";
        Won(pay, 20, wheel.position, 2);
        wheelBusy = false;
    }

    private static int FreeWait()
    {
        long at;
        long.TryParse(PlayerPrefs.GetString(FreeKey, "0"), out at);
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return (int)Mathf.Max(0, at - now);
    }

    // when free bolts come round again (the server's word, with a bank; shown on the board)
    private static void RememberFree(int seconds)
    {
        PlayerPrefs.SetString(FreeKey, (System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + seconds).ToString());
        PlayerPrefs.Save();
    }

    private static bool freeBusy;

    private static void Free()
    {
        if (freeBusy) return;
        int wait = FreeWait();
        if (wait > 0)
        {
            DreafulSandbox.Say(string.Format("FREE BOLTS AGAIN IN {0}:{1:00}", wait / 60, wait % 60));
            return;
        }
        if (!Ready(0)) return;
        runner.StartCoroutine(FreeAsk());
    }

    private static IEnumerator FreeAsk()
    {
        freeBusy = true;
        float started = Time.time;
        Result r = Ask("free", 0, 0);
        while (Waiting(r, started)) yield return null;
        freeBusy = false;
        if (r.done && r.wait > 0 && r.win <= 0)
        {
            DreafulSandbox.Say(string.Format("FREE BOLTS AGAIN IN {0}:{1:00}", r.wait / 60, r.wait % 60));
            yield break;
        }
        if (!r.done || !string.IsNullOrEmpty(r.why))
        {
            DreafulSandbox.Say("NO FREE BOLTS: " + (r.done ? r.why : "the bank didn't answer").ToUpperInvariant());
            yield break;
        }
        Won(r.win, r.win, freeText.transform.position, 3);
        DreafulSandbox.Say("+" + r.win + " FREE BOLTS");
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
