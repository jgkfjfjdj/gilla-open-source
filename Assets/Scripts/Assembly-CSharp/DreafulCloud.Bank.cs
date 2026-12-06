// DreafulApes: the bank. The APE CASINO's games and free bolts go straight to the server
// (CloudScript/dreaful-cloudscript.js, function "Casino"), which rolls, takes the bet and pays out,
// and answers with the new balance. Mined rocks go through the send queue ("Mine") like other
// earnings, so they're kept even if you're offline for a moment. With no PlayFab title set at all
// (a test build), there's no bank and the casino plays locally with local bolts.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class DreafulCloud
{
    private int bankCalls;
    private float holdCoinsUntil;

    // a PlayFab title is set, so bolts live on the server
    public static bool HasBank
    {
        get { return !string.IsNullOrEmpty(TitleId); }
    }

    // signed in, with nothing waiting to go to the server, so the balance here is the server's
    public static bool BankReady
    {
        get { return instance != null && SignedIn && !Banned && instance.queue.Count == 0 && instance.sendingCount == 0; }
    }

    // why the bank can't take a bet right now ("" when it can)
    public static string BankWait
    {
        get
        {
            if (instance == null || !SignedIn) return "CONNECTING TO THE BANK...";
            if (Banned) return "YOUR ACCOUNT IS BANNED";
            if (instance.queue.Count > 0 || instance.sendingCount > 0) return "SAVING YOUR BOLTS - ONE SEC";
            return "";
        }
    }

    // a casino answer is newer than any account read that was already on its way, so don't let
    // one of those put the old balance back
    private static bool BankHolding
    {
        get { return instance != null && (instance.bankCalls > 0 || Time.unscaledTime < instance.holdCoinsUntil); }
    }

    public static void Mined(int tier)
    {
        Enqueue("M:" + tier.ToString());
    }

    // game: "slots" (bet 10/50/100), "flip" (pick 0 BANANA or 1 BOLT), "wheel" or "free"
    public static void Casino(string game, int bet, int pick, Action<Reply> done, Action<string> failed)
    {
        if (!BankReady)
        {
            failed(BankWait);
            return;
        }
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["game"] = game;
        args["bet"] = bet;
        args["pick"] = pick;
        instance.bankCalls++;
        instance.Call("Casino", args,
            reply =>
            {
                instance.bankCalls--;
                instance.holdCoinsUntil = Time.unscaledTime + 3f;
                // a refusal still carries the balance the server has
                if (reply.day != 0) Coins.SetBolts(reply.bolts);
                done(reply);
            },
            why =>
            {
                instance.bankCalls--;
                failed(why);
            });
    }
}
