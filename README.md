<p align="center">
  <img src=".github/stripes-banner-v2.png" alt="Claudes Plan" width="100%">
</p>

<p align="center">
  <a href="https://github.com/stripesvr/Gilla-Open-Source/stargazers"><img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/repo/Gilla-Open-Source/stars.svg" alt="Stars" height="68"></a>
  <a href="https://github.com/stripesvr/Gilla-Open-Source/forks"><img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/repo/Gilla-Open-Source/forks.svg" alt="Forks" height="68"></a>
  <img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/repo/Gilla-Open-Source/views.svg" alt="Views" height="68">
</p>

# DreafulApes

DreafulApes is a VR monster-horror ape game for Quest and PC, built on the Gilla open-source project and rebranded with its own player character.

## $\color{#FF6A1C}{\textsf{Project Summary}}$

- $\color{#FF6A1C}{\textsf{The DreafulApe}}$, a violet ape with curled bone horns and a spiked back ridge
- $\color{#FF6A1C}{\textsf{Monsters}}$ that hunt, grab and tear players apart, and you can play as one
- $\color{#FF6A1C}{\textsf{Game modes}}$, including Be The Monster and Don't Splash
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

## $\color{#FF6A1C}{\textsf{Online setup}}$

The private keys and backend aren't included. To play online, add your own free IDs:

| Setting | File |
|---------|------|
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdFusion`) |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdVoice`) |
| PlayFab title ID | `Assets/Resources/PlayFabSharedSettings.asset` (`TitleId`) |

## $\color{#FF6A1C}{\textsf{Notes}}$

This is a hobby project, so it's not perfect. Some textures and shaders are approximations of the original, and some systems are still rough. Bug reports, fixes and ideas are welcome.
