<p align="center">
  <img src=".github/dreafulapes-banner.png" alt="DreafulApes" width="100%">
</p>

# DreafulApes

DreafulApes is a VR monster-horror ape game for Quest and PC.

## $\color{#FF6A1C}{\textsf{Project Summary}}$

- $\color{#FF6A1C}{\textsf{The DreafulApe}}$, a violet ape with curled bone horns and a spiked back ridge
- $\color{#FF6A1C}{\textsf{Monsters}}$ that hunt, grab and tear players apart, and you can play as one
- $\color{#FF6A1C}{\textsf{Game modes}}$, including Be The Monster (in the Bloodworks and the Pale Halls) and Don't Splash (in the blood pools)
- $\color{#FF6A1C}{\textsf{Gold{,} bolts and torn-off body parts}}$ you can grab and throw
- $\color{#FF6A1C}{\textsf{Doors}}$ that crush your arms off
- $\color{#FF6A1C}{\textsf{A shop}}$ with colours, cosmetics and a size menu
- $\color{#FF6A1C}{\textsf{An in-game computer}}$ join codes, change your color, and more!
- $\color{#FF6A1C}{\textsf{A jukebox}}$ you can carry around that plays songs for the whole room

## $\color{#FF6A1C}{\textsf{Getting started}}$

1. Install Unity **6000.3.27f1**, with Android Build Support if you want to build for Quest.
2. Clone this repo and add the folder in Unity Hub. The first import takes a while.
3. Open `Assets/Scenes/Loading.unity` and press Play.

## $\color{#FF6A1C}{\textsf{Controls}}$

**VR (Quest / PC VR):** move by pushing off the ground and walls with your hands (arm-swing locomotion). The right stick turns (snap or smooth; change it on the computer's SETTINGS page). Grips grab.

**Desktop (no headset, for testing):**

| Key | Action |
|-----|--------|
| W A S D, Up / Down arrows | Move |
| Left Shift | Run |
| Space | Jump |
| Right mouse (hold) or Left / Right arrows | Look / turn |
| Left Ctrl | Toggle mouse lock |
| Left mouse, Z, C | Grip (both, left, right) |
| Q / E | Reach the left / right hand forward |

## $\color{#FF6A1C}{\textsf{APE ROYALE (gun battle royale)}}$

A last-ape-standing gun mode, on the game's existing Fusion networking (its own lobby, `ROYALE`).

- **Get in:** press the purple **APE ROYALE** button next to the DON'T SPLASH button, pick **ROYALE LOBBY** in the mod menu, or press **F7** on desktop. You wait on the sky deck above the arena.
- **The match:** at 2+ apes a 10 s countdown starts, then everyone drops in round the edge with a **BLASTER**. Glowing crates give a better gun (SCATTER, LONGSHOT or BUZZER) and +25 HP. A pink storm ring closes in; outside it you lose health. Get knocked out and you go back up to the deck to watch. Last ape standing wins.
- **Shoot:** VR, right trigger. Desktop, left mouse or **F** (aims at the middle of the screen).
- Code: `DreafulRoyale.cs` (arena, match, guns, HUD) and `NetworkApe.Royale.cs` (what's synced). The arena is built in code at runtime, so no scene changes are needed.

## $\color{#FF6A1C}{\textsf{SANDBOX, space and more}}$

- **SANDBOX lobby** (green button by the mode buttons, the mod menu, or **F8**): a big island to mess around on.
  - **Build:** toggle with **Y** (VR) or **Tab**. VR: **A** place, **B** next piece, **X** remove, flick the right stick to turn. Desktop: click to place, **1-9** pick, **X** remove, **R** turn. Pieces: block, wall, floor, roof, glass, pillar, ramp, a whole **house**, and a **car**. Everyone in the room sees what's built, including people who join later.
  - **Cars:** **A** (VR) or **V** to get in or out; drive with the left stick or WASD.
  - **Mining:** punch the glowing ore in the quarry (or click it) for bolts.
  - **APE CASINO:** slots, coin flip and a prize wheel, all for bolts (never real money), plus 50 free bolts every 10 minutes. The PlayFab server rolls every game, takes the bet and pays out (see *Bolts on the server* below). Big wins are announced to the whole room over Fusion.
  - **Rocket:** fly to **the Moon** (very low gravity, black sky) or **Mars** (red, dusty, a third of the gravity). Both have more valuable ore.
- **Jetpack** (in the sandbox and in space): hold the left trigger or **G**.
- **Flips** (anywhere): click the right stick or **B** for a backflip, the left stick or **N** for a front flip.
- **Gore:** APE ROYALE hits spray blood and leave splats, and a knockout bursts the ape apart.
- **Loading screen:** apes charge across a battlefield behind the loading panel and get blown up by explosions.

Code: `DreafulSandbox.cs`, `DreafulCasino.cs`, `DreafulSpace.cs`, `DreafulMoves.cs`, `DreafulGoreFx.cs`, `DreafulLoadingShow.cs`, `DreafulKit.cs` and `NetworkApe.Sandbox.cs`. Everything is built in code at runtime. The Main scene also has real **APE ROYALE** and **SANDBOX** buttons next to SPLASH, plus a **DreafulApes Features** object. Select it in the Hierarchy to switch features on or off and tune them in the Inspector (`DreafulFeatures.cs`).

## $\color{#FF6A1C}{\textsf{Online setup}}$

The private keys and backend aren't included. To play online, add your own free IDs:

| Setting | File |
|---------|------|
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdFusion`) |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdVoice`) |
| PlayFab title ID | `Assets/Resources/PlayFabSharedSettings.asset` (`TitleId`) |

### Bolts on the server

Bolts are kept on PlayFab, not on the player's device. Upload `CloudScript/dreaful-cloudscript.js` in PlayFab Game Manager: **Automation → Cloud Script (Legacy) → Upload new revision → Save and Deploy**. Without it, the game can't save anything to the server.

- **Casino:** the server rolls the slots, coin flip and wheel. It checks your balance, takes the bet, pays any win and sends back the new balance. Free bolts and their 10-minute timer are also tracked on the server.
- **Mining:** the server pays for each rock by its tier (30 rocks a minute at most).
- **Bolt shop:** the server checks the price before taking bolts.
- **Other earnings:** capped at 1,500 an hour.
- **Changing the odds or amounts:** edit the numbers at the top of the script's `BANK` section.
- **If your title already has a script:** copy the `BANK` section into it.
- **No title ID:** the casino plays locally with local bolts, for testing.

## $\color{#FF6A1C}{\textsf{Notes}}$

This is a hobby project, so it's not perfect. Some textures and shaders are approximations of the original, and some systems are still rough. Bug reports, fixes and ideas are welcome.

## $\color{#FF6A1C}{\textsf{Credits}}$

Based on an earlier open-source VR ape game project.
