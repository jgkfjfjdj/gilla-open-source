// DreafulApes server script (PlayFab legacy CloudScript).
//
// Upload it in PlayFab Game Manager: your title > Automation > Cloud Script (Revisions, Legacy) >
// Upload new revision > choose this file > Save and Deploy. The game calls these functions with
// ExecuteCloudScript (see Assets/Scripts/Assembly-CSharp/DreafulCloud.cs).
//
// The server holds each player's account (coins, bolts, XP, what they own, quests) in their
// UserInternalData, which the game can read through these functions but never write. Every bolt the
// casino, the quarry and the free-bolts button take or give is decided here: the server rolls the
// slots, the coin and the wheel, checks the balance and the timers, and answers with the new balance.
//
// Every function answers with the same shape (DreafulCloud.Reply):
//   { player, refused, coins, bolts, xp, day, dailyGiven, nextDaily, owned[], claimed[],
//     reels[], win, slot, side, wait }
// 'refused' is empty when the call did what it asked; otherwise it says why nothing changed.
//
// If your title already has its own script, keep it and copy the "BANK" part below into it: it only
// needs load(), save() and answer() (or your own versions of them).

var STATE_KEY = "Dreaful";
var START_COINS = 500;
var OWNER_TAG = "ModMenu";                       // owners have this in 'owned'

// ---------------------------------------------------------------- account

function today() {
    // the same day number as DreafulQuests.Day: whole days since 1 January 2026 (UTC)
    return Math.max(1, Math.floor((Date.now() - Date.UTC(2026, 0, 1)) / 86400000));
}

function nowSeconds() {
    return Math.floor(Date.now() / 1000);
}

function load() {
    var got = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [STATE_KEY] });
    var s = null;
    if (got.Data && got.Data[STATE_KEY]) {
        try { s = JSON.parse(got.Data[STATE_KEY].Value); } catch (e) { s = null; }
    }
    if (!s) s = {};
    if (typeof s.coins !== "number") s.coins = START_COINS;
    if (typeof s.bolts !== "number") s.bolts = 0;
    if (typeof s.xp !== "number") s.xp = 0;
    if (!s.owned) s.owned = [];
    if (!s.quests || s.quests.day !== today()) s.quests = { day: today(), claimed: [] };
    if (!s.limits) s.limits = {};
    return s;
}

function save(s) {
    var data = {};
    data[STATE_KEY] = JSON.stringify(s);
    server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: data });
}

function answer(s, refused, extra) {
    var r = {
        player: currentPlayerId,
        refused: refused || "",
        coins: s.coins,
        bolts: s.bolts,
        xp: s.xp,
        day: today(),
        dailyGiven: 0,
        nextDaily: 0,
        owned: s.owned,
        claimed: s.quests.claimed,
        reels: [],
        win: 0,
        slot: -1,
        side: -1,
        wait: 0
    };
    if (extra) for (var k in extra) r[k] = extra[k];
    return r;
}

function isOwner(s) {
    return s.owned.indexOf(OWNER_TAG) >= 0;
}

// how much of 'limit' a player may still use in the current 'seconds' window
function allowance(s, name, limit, seconds) {
    var l = s.limits[name];
    var now = nowSeconds();
    if (!l || now - l.from >= seconds) { l = { from: now, used: 0 }; s.limits[name] = l; }
    return Math.max(0, limit - l.used);
}

function use(s, name, amount) {
    s.limits[name].used += amount;
}

function whole(n, lo, hi) {
    n = Math.floor(Number(n));
    if (!isFinite(n)) return lo;
    return Math.min(hi, Math.max(lo, n));
}

handlers.GetState = function (args, context) { return answer(load()); };
handlers.Sync = function (args, context) { return answer(load()); };

handlers.Ping = function (args, context) {
    var s = load();
    s.seen = nowSeconds();
    if (args) { s.name = String(args.name || "").substring(0, 24); s.room = String(args.room || "").substring(0, 32); }
    save(s);
    return answer(s);
};

// Bolts earned in play that the server can't see happen (recycling, APE ROYALE...). Capped.
var EARN_PER_HOUR = 1500;
handlers.Earn = function (args, context) {
    var s = load();
    var want = whole(args && args.amount, 0, 100000);
    var give = Math.min(want, allowance(s, "earn", EARN_PER_HOUR, 3600));
    use(s, "earn", give);
    s.bolts += give;
    save(s);
    return answer(s, give < want ? "earn cap: " + (want - give) + " bolts not counted this hour" : "");
};

// the bolt shop's things (DreafulBoltShop.Catalog)
var BOLT_PRICES = { Dynamite: 50, BearTrap: 35, Egg: 5 };
handlers.SpendBolts = function (args, context) {
    var s = load();
    var item = String(args && args.item || "");
    var price = BOLT_PRICES[item];
    if (price === undefined) return answer(s, "no such thing in the bolt shop: " + item);
    if (s.bolts < price) return answer(s, "not enough bolts");
    s.bolts -= price;
    save(s);
    return answer(s);
};

// Cosmetics. Coins are unlimited in this build, so a buy just records what's now owned.
function addOwned(s, names) {
    if (!names) return;
    for (var i = 0; i < names.length && i < 200; i++) {
        var n = String(names[i]);
        if (n.length > 0 && n.length < 64 && n !== OWNER_TAG && s.owned.indexOf(n) < 0) s.owned.push(n);
    }
}

handlers.Buy = function (args, context) {
    var s = load();
    addOwned(s, args && args.names);
    save(s);
    return answer(s);
};

handlers.BuyBundle = function (args, context) {
    var s = load();
    addOwned(s, args && args.names);
    save(s);
    return answer(s);
};

// XP for each quest in DreafulQuests.Pool, in order; each claim also pays 50 coins
var QUEST_XP = [200, 150, 300, 200, 125, 125, 150, 125, 175, 200, 100, 100];
handlers.ClaimQuest = function (args, context) {
    var s = load();
    var quest = whole(args && args.quest, -1, QUEST_XP.length - 1);
    if (whole(args && args.day, 0, 1e6) !== today()) return answer(s, "that quest was for another day");
    if (quest < 0) return answer(s, "no such quest");
    if (s.quests.claimed.indexOf(quest) >= 0) return answer(s, "already claimed");
    if (s.quests.claimed.length >= 3) return answer(s, "three quests a day");
    s.quests.claimed.push(quest);
    s.xp += QUEST_XP[quest];
    s.coins += 50;
    save(s);
    return answer(s);
};

handlers.OwnerGive = function (args, context) {
    var s = load();
    if (!isOwner(s)) return answer(s, "owners only");
    s.coins = Math.max(0, s.coins + whole(args.coins, -1e7, 1e7));
    s.bolts = Math.max(0, s.bolts + whole(args.bolts, -1e7, 1e7));
    s.xp = Math.max(0, s.xp + whole(args.xp, -1e7, 1e7));
    save(s);
    return answer(s);
};

// Real-money add-ons and store receipts need checking against the stores, which this script
// doesn't do, so they're refused rather than given away.
handlers.BuyAddon = function (args, context) { return answer(load(), "add-ons aren't sold by this server"); };
handlers.RedeemPurchases = function (args, context) { return answer(load(), "store purchases aren't checked by this server"); };
handlers.Admin = function (args, context) {
    var s = load();
    return answer(s, isOwner(s) ? "admin actions aren't in this script" : "owners only");
};

// ---------------------------------------------------------------- BANK
// The APE CASINO, the quarry and free bolts. Change the numbers here, not in the game: the game only
// shows what the server says.

var FREE_BOLTS = 50;
var FREE_EVERY_SECONDS = 600;

var SLOT_BETS = [10, 50, 100];
var SLOT_SEVEN_CHANCE = 12;           // percent per reel; the other four symbols share the rest
var SLOT_SEVENS_PAY = 40;             // three 7s: 40x the bet
var SLOT_TRIPLE_PAY = 8;              // any other three of a kind: 8x
                                      // a pair gives the bet back (about 90% back over time)
var FLIP_BET = 25, FLIP_PAY = 50;
var WHEEL_BET = 20;
var WHEEL_PAYS = [0, 10, 0, 20, 0, 40, 0, 80];   // the wheel's eight segments, in order
var MOST_PLAYS_PER_MINUTE = 40;

// ore tiers: stone, copper, gold, moon rock, mars crystal (DreafulSandbox.OrePay)
var ORE_PAY = [3, 8, 20, 30, 40];
var MOST_ORES_PER_MINUTE = 30;        // a rock takes several hits, so a real player stays well under

function roll(n) {
    return Math.floor(Math.random() * n);
}

function slotSymbol() {
    var r = roll(100);
    return r < SLOT_SEVEN_CHANCE ? 0 : 1 + Math.floor((r - SLOT_SEVEN_CHANCE) * 4 / (100 - SLOT_SEVEN_CHANCE));
}

handlers.Casino = function (args, context) {
    var s = load();
    var game = String(args && args.game || "");
    var bet = whole(args && args.bet, 0, 1e6);
    var pick = whole(args && args.pick, 0, 1);

    if (game === "free") {
        var wait = (s.freeAt || 0) - nowSeconds();
        if (wait > 0) return answer(s, "free bolts again in " + wait + " seconds", { wait: wait });
        s.freeAt = nowSeconds() + FREE_EVERY_SECONDS;
        s.bolts += FREE_BOLTS;
        save(s);
        return answer(s, "", { win: FREE_BOLTS, wait: FREE_EVERY_SECONDS });
    }

    if (allowance(s, "casino", MOST_PLAYS_PER_MINUTE, 60) < 1) return answer(s, "slow down");
    var extra = { win: 0 };
    if (game === "slots") {
        if (SLOT_BETS.indexOf(bet) < 0) return answer(s, "that's not a bet on this machine");
    } else if (game === "flip") {
        bet = FLIP_BET;
    } else if (game === "wheel") {
        bet = WHEEL_BET;
    } else {
        return answer(s, "no such game: " + game);
    }
    if (s.bolts < bet) return answer(s, "not enough bolts");
    use(s, "casino", 1);
    s.bolts -= bet;

    if (game === "slots") {
        var a = slotSymbol(), b = slotSymbol(), c = slotSymbol();
        extra.reels = [a, b, c];
        if (a === b && b === c) extra.win = bet * (a === 0 ? SLOT_SEVENS_PAY : SLOT_TRIPLE_PAY);
        else if (a === b || b === c || a === c) extra.win = bet;
    } else if (game === "flip") {
        extra.side = roll(2);
        if (extra.side === pick) extra.win = FLIP_PAY;
    } else {
        extra.slot = roll(WHEEL_PAYS.length);
        extra.win = WHEEL_PAYS[extra.slot];
    }
    s.bolts += extra.win;
    s.casinoPlayed = (s.casinoPlayed || 0) + bet;
    s.casinoWon = (s.casinoWon || 0) + extra.win;
    save(s);
    return answer(s, "", extra);
};

// Ore mined in the quarry, on the Moon or on Mars: 'tiers' lists each rock's tier.
handlers.Mine = function (args, context) {
    var s = load();
    var tiers = (args && args.tiers) || [];
    var room = allowance(s, "mine", MOST_ORES_PER_MINUTE, 60);
    var pay = 0, counted = 0;
    for (var i = 0; i < tiers.length && counted < room; i++) {
        var t = whole(tiers[i], -1, ORE_PAY.length - 1);
        if (t < 0) continue;
        pay += ORE_PAY[t];
        counted++;
    }
    use(s, "mine", counted);
    s.bolts += pay;
    save(s);
    return answer(s, counted < tiers.length ? (tiers.length - counted) + " rocks not counted (too fast)" : "", { win: pay });
};
