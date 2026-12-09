# VRSH Project – Nuclear Blast VR

> This project was made as coursework for the course **VR Systems and Humans 2026** at the University of Oulu.

A mobile VR experience for Google Cardboard, built with Unity. The player stands near a military base, reads a
gaze-controlled info panel and presses a button. A civil-defense siren sounds, and after a short silence a nuclear
explosion goes off on the horizon, followed by a shockwave that bends the vegetation. After the blast the info panel
returns with a page on the history of nuclear weapons, and the player can restart the sequence.

## Requirements

- Unity **6000.2.9f1** (Unity 6)
- Universal Render Pipeline (mobile asset in `Assets/settings/rendering`)
- Android build target, Google Cardboard (or compatible) viewer
- Main scene: `Assets/Samples/Cardboard XR Plugin (DPI Calibration Fork)/1.32.0-dpi.1/Hello Cardboard/Scenes/HelloCardboard.unity`

## Controls

The game is controlled with gaze only. Look at a button and tilt your head (Twist interaction mode) to press it.
The info panel has a language button (English / Finnish).

## Project structure (made for this project)

| Path | Contents |
|------|----------|
| `Assets/scripts/` | Gameplay scripts: button (`InteractionScript`), siren (`SirenController`), explosion (`NuclearExplosionController`), shockwave (`ShockwaveBendable`, `ShockwaveTriggerRelay`), info panel (`InfoPanelController`, `UIGazeButton`), wind ambience (`WindAmbienceController`), `Hemisphere` |
| `Assets/Tower/Materials/rust.mat` | Tower material, made from the ambientCG Metal062C textures |
| `Assets/ember-nuke-2.png` | Explosion sprite sheet, rendered by me in JangaFX EmberGen (the simulation itself is not mine, see below) |
| `Assets/New Material.mat`, `Assets/Smoke.mat`, `Assets/smoke_particle.png`, `Assets/New Terrain.asset`, `Assets/Materials/` | Explosion / smoke / scene materials and the terrain |

The click sound, siren fallback and wind fallback can also be generated procedurally in code, so the scripts work
even without the audio files listed below.

## Third-party assets and packages

All assets below were **not made for this project**. They are used under the licenses of their respective authors.

### 3D models, textures and skyboxes

| Asset / package | Author / source | Location in project | License |
|-----------------|-----------------|---------------------|---------|
| Military Base Pack | Tiny Teacup Studio | `Assets/Tiny Teacup Studio/Military Base Pack/` | Tiny Teacup Studio license (see `LICENSE.txt` in the folder) |
| [ZIL 130 Military Truck](https://assetstore.unity.com/packages/3d/vehicles/land/zil-130-military-truck-208991) | Unity Asset Store | `Assets/ZIL130_MilitaryTruck/` | Unity Asset Store EULA |
| [Stylized Rocks & Cactus – Free Environment Props](https://assetstore.unity.com/packages/3d/environments/stylized-rocks-cactus-free-environment-props-355372) | GameReady3D, Unity Asset Store | `Assets/GameReady3D/` | Unity Asset Store EULA |
| [Handpainted Grass & Ground Textures](https://assetstore.unity.com/packages/2d/textures-materials/handpainted-grass-ground-textures-187634) | Unity Asset Store | `Assets/Handpainted_Grass_and_Ground_Textures/` | Unity Asset Store EULA |
| AllSky Free – 10 Sky / Skybox Set | rpgwhitelock, Unity Asset Store | `Assets/AllSkyFree/` | Unity Asset Store EULA |
| [Tower "The Last"](https://assetstore.unity.com/packages/3d/props/industrial/tower-the-last-70663) | Unity Asset Store | `Assets/Tower/` | Unity Asset Store EULA |
| Metal062C textures | [ambientCG](https://ambientcg.com/view?id=Metal062C) | `Assets/Tower/Materials/Metal062C_1K-JPG/` (used in my own `rust.mat`) | CC0 |

### Sound effects (Pixabay)

| File | Author | License |
|------|--------|---------|
| `soundreality-civil-defense-siren-128262.mp3` | SoundReality | Pixabay Content License |
| `kalsstockmedia-explosion-3-274684.mp3` | KALSSTOCKMEDIA | Pixabay Content License |
| `tanweraman-desert-wind-2-350417.mp3` | tanweraman | Pixabay Content License |
| `freesound_community-tape-machine-button-press-metal-84484.mp3` | freesound_community | Pixabay Content License |

Source: <https://pixabay.com/sound-effects/>

### Code, VR framework and Unity packages

| Package | Author / source | Notes |
|---------|-----------------|-------|
| [Cardboard Calibration Tool](https://github.com/epyyny/Cardboard-Calibration-Tool) (`com.vrsystems.cardboard-calibration`) | epyyny | Includes the Cardboard XR Plugin (DPI Calibration Fork) and the *Hello Cardboard* sample scene in `Assets/Samples/` |
| Google Cardboard XR Plugin for Unity | Google (Apache 2.0) | Base of the fork above |
| CardboardInteract (`Assets/CardboardInteract/`) | Course material (VR Systems and Humans 2026, University of Oulu) | Gaze interaction: `CameraInteract`, `Interactive`, `TeleportSurface`, trigger scripts, crosshair. Lightly extended (Press/Hold modes) |
| TextMesh Pro (`Assets/TextMesh Pro/`) | Unity Technologies | UI text, includes the LiberationSans font (SIL OFL) |
| Unity Input System `1.14.2` | Unity Technologies | |
| Unity UI (uGUI) `2.0.0` | Unity Technologies | |
| Unity Timeline `1.8.9` | Unity Technologies | |
| Visual Scripting `1.9.8` | Unity Technologies | |
| XR Plugin Management `4.5.2`, XR Core Utilities `2.5.3`, XR Legacy Input Helpers `2.1.12` | Unity Technologies | Dependencies of the Cardboard package |
| Universal Render Pipeline | Unity Technologies | |
| Unity Development feature set, Collab Proxy, Multiplayer Center | Unity Technologies | Default packages of the project template |

### Tools

- [JangaFX EmberGen](https://jangafx.com/software/embergen) – used to render the explosion sprite sheet (`ember-nuke-2.png`).
  The explosion simulation was not made by me; I only rendered it into a sprite sheet. *TODO: the original simulation
  file is lost, so its exact source is unknown.*
- Unity 6000.2.9f1.

## Building

1. Open the project in Unity 6000.2.9f1.
2. Open the *HelloCardboard* scene (path above).
3. *File → Build Profiles → Android*, then build and install the APK on a phone.
