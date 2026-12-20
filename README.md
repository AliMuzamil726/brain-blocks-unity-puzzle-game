# Brain Blocks — AI-Assisted Unity Puzzle Game for Windows

![Platform](https://img.shields.io/badge/platform-Windows%20Desktop-blue)
![Engine](https://img.shields.io/badge/engine-Unity%202022.3%20LTS-black)
![Language](https://img.shields.io/badge/language-C%23-purple)
![AI](https://img.shields.io/badge/AI-hint%20assistant%20%2B%20adaptive%20difficulty-green)

**Brain Blocks is a Windows desktop application game** — a native PC game
you install/run on a Windows computer (`.exe` build via Unity), not a web
app or browser game. Built with Unity **2022.3 LTS**, C# and URP, it is a
high-end 3D physics puzzle game with an in-game AI assistant: AI hint
analysis, adaptive difficulty, procedural level generation, a voice
assistant (NOVA) and performance-based difficulty tracking.

> Note: preview images in `screenshots/` are generated design previews, not
> captured Unity screenshots. First real compile/play test happens on a
> Windows PC with Unity 2022.3 (see setup below). Some advanced items
> (true DXR ray tracing, DLSS, online co-op, cloud save, VR) are labelled
> stubs needing external SDKs/services/hardware — see the honest-status
> section further down.

You are inside a colourful block laboratory (deep indigo room, pure vibrant
red/blue/green/yellow/orange/purple/pink/teal blocks — no dull or pastel
colours) with **10 puzzle games in one**: laser
mirrors, number sequences, cube colour patterns, alphabet/word building,
gravity zones, circuit connecting, weight balance, moving-platform timing,
memory patterns and projectile trajectory aiming. Guide a laser into its
target with rotatable mirrors (angle of incidence = angle of reflection),
drag physics crates onto pressure plates, connect circuits, fight gravity
zones and moving platforms.
An AI assistant watches your progress: stuck for 30 seconds and it analyses
your objects against the known solution and gives step-by-step hints. It also
adapts difficulty to your performance and can generate endless procedural levels.

## Features

- **10 puzzle modes** (main menu **PLAY** → choose a puzzle game/mode →
  choose a level → play), 10 levels each with stars saved per mode: 1 Laser Mirrors (50-level campaign), 2 Number Puzzle,
  3 Cube Puzzle, 4 Alphabet Puzzle, 5 Gravity Zones, 6 Circuit Connect,
  7 Weight Balance, 8 Platform Timing, 9 Memory Pattern, 10 Projectile Lab
- **Player profile (first launch)**: before the homepage, the game asks for
  your **name and age** and requires **CONFIRM** — name must be 2-24
  characters (letters/spaces), age a whole number **4-120**; invalid input
  shows an error and stays on the profile screen. The profile is saved in
  the JSON save (v9), your name shows on the homepage (with your level and
  profile frame) and on the **leaderboard**, and it can be edited any time via
  **Settings → EDIT PROFILE**. Resetting the save asks for the profile again
- **Animated profile frames**: as you earn stars across all 10 modes your
  profile frame upgrades **Bronze (0 stars) → Silver (30) → Gold (90) →
  Diamond (180) → Legendary (300)**. Each tier has its own procedurally
  drawn ring with gems (Diamond/Legendary add a crown, Legendary adds
  rainbow wings), a pulsing rotating glow halo and orbiting sparkle
  particles — higher tiers glow stronger, sparkle more and animate faster,
  giving a legendary feel. The animated frame with your initial avatar and
  player level (Lv +1 every 10 stars) shows on the **homepage**, **profile
  screen** (with next-tier progress), **leaderboard** (each entry is tagged
  with its frame tier) and the **level-complete** screen, which celebrates
  **"NEW PROFILE FRAME UNLOCKED"** with voice when you cross a threshold.
  Highest unlocked tier is saved in the JSON save (v9); existing players
  keep the frame their stars already earn
- **Professional mode graphics**: every mode has a procedurally drawn
  **pictogram icon** (laser/mirror, 123, isometric cube, ABC, gravity
  arrows, circuit nodes, balance, platform, memory grid, projectile arc)
  in its pure theme colours on homepage + mode-select cards; in game, tiles
  have dark frames, glossy highlights, press-punch animation and colourful
  particle bursts (correct/wrong/solved confetti), mode-coloured key
  lighting, glowing board/room trims and floor borders, framed mirrors,
  trimmed crates, a ringed projectile target, and a polished HUD (glass
  cards, mode-colour top strip, bold timer, coloured Hint/Reset/Pause)
- **50 campaign levels** (Easy → Expert) + **AI procedural level generator**
- **Real physics**: Rigidbody crates with mass, spring-carry dragging, gravity
  zones (heavy / anti-gravity), kinematic moving platforms, weight plates
- **Laser system**: raycast beam, mirror reflection maths, impact particles
- **Math puzzles**: reflection angles, mass/balance (torque), trajectory maths
- **AI Assistant**: 30s stuck detection, solution-error analysis, staged hints
- **Adaptive Difficulty**: frustration index → hint timing, rotation snapping, stars
- **Modes**: Relax (no timer) and Time Attack (countdown)
- **Progression**: 1–3 stars per level, coins, 6 unlockable skins, lab rooms,
  local leaderboard, JSON auto-save. **Levels unlock sequentially**: only
  Level 1 is open at first in the 50-level campaign and in every puzzle
  mode; completing level N unlocks N+1. Locked levels show **LOCKED**,
  cannot be selected directly, and failing a level does not unlock the next
- **Graphics (pure vibrant colours)**: every puzzle mode has its **own
  distinct pure colour theme** — Laser=red, Number=blue, Cube=orange,
  Alphabet=green, Gravity=purple, Circuit=yellow, Weight Balance=pink,
  Platform Timing=teal, Memory=cyan, Projectile=lime — with a second paired
  colour, multi-colour tiles/blocks/crates (each tile a different pure
  colour), rainbow floor grid and corner blocks, glossy toy-block materials,
  vivid Bloom, +28 saturation / +10 contrast post-processing, blue/pink fill
  lights and soft real-time shadows. No dull, grey or pastel colours
- **Modern homepage / main menu**: left hero panel (title, coins/stars,
  green **PLAY**, **CONTINUE** when an unfinished level is saved,
  Leaderboard, Settings, Relax/Time Attack, Shortcuts, Quit) beside a grid
  of **10 colourful mode preview cards** — each card shows the game's icon,
  name, one-line description, stars earned and its own pure theme colour,
  and clicking a card opens that game. Glass cards, soft shadows, rainbow
  top line, clean typography, no logo/footer/overlap. Keys **1-9, 0** jump
  straight to a game from the menu
- **Professional game shell**: full-screen **startup loading animation**
  (10 bouncing colour blocks, progress bar, status + rotating tips),
  **level loading screen** with progress/tips (timer frozen while loading),
  smooth **fade + settle-in transitions** between every screen, and
  **button animations** (hover grow, press squash) on every button
- **Pause menu + exit confirmation**: Esc opens a pause card with
  **Resume / Restart Level / Settings / Home / Quit Game** (Settings opened
  from pause returns to pause with the game still frozen). Quit always asks
  for confirmation first
- **Auto-save & resume**: while playing, progress auto-saves every 2 seconds
  (and on pause, Home, quit and app pause) — object positions/rotations,
  circuit states, timer and tile-mode progress (number round, cube colours,
  alphabet letters, memory sequence, projectile aim). An unfinished level
  **resumes where you left it** via CONTINUE or by reopening the level;
  completing, failing or explicitly restarting clears the snapshot
- **Display / 4K support**: Settings → Graphics cycles resolution
  **HD 1280x720 → Full HD 1920x1080 → QHD 2560x1440 → 4K 3840x2160**,
  quality **Low / Medium / High / Ultra** (Ultra = 8x MSAA, full-resolution
  textures, anisotropic filtering, very-high shadow resolution, HDR +
  SMAA), and a Fullscreen On/Off toggle. UI scales crisply to 4K
  (1920x1080 reference, dynamic pixels per unit). Choices are saved in the
  JSON save and applied at startup. For best 4K results use a 4K monitor
  and Ultra quality; import any future textures at 2048/4096 with mipmaps
  and anisotropic filtering enabled
- **Audio**: synthesised futuristic background music (loops in the main menu
  and during gameplay) + SFX (no audio files required), 3D spatial sounds.
  **Settings** has clear **Music On/Off** and **SFX On/Off** toggles plus
  **music volume** and **SFX volume sliders** — choices apply immediately
  and are saved in the JSON save file, so they survive restarts
- **Click tunes**: a short pleasant tune plays on **every button click**
  (menu, settings, level select, HUD, pause — wired centrally for all
  buttons) and on **gameplay clicks** (tiles, objects, circuit nodes,
  pickup/drop). **Settings → TUNES ON/OFF** stops/starts these tunes only,
  separate from background music and SFX; the choice is saved in the JSON
  save (older saves default to ON) and survives restarts
- **Female voice assistant**: speaks "Oops, try again" on a wrong move,
  "Hurray, you did it!" when you win, "Time is up. Try again" on a timeout,
  and mode-aware spoken tips with hints ("Rotate the mirror",
  "Move it to this side", next-letter/pattern/angle guidance). On Windows it
  uses System.Speech if available, otherwise the built-in Windows SAPI voice
  (prefers a female voice such as Microsoft Zira); if no TTS engine is
  available it falls back safely to a synthesised tone plus the spoken line
  shown on screen. **Settings → Voice ON/OFF** toggle, persisted in the save
- **Text layout (no overlap)**: every label/button text auto-shrinks to fit
  its own padded box (best-fit + truncate, 1.15 line spacing), HUD/menu/
  settings/mode-card rows are spaced with clear gaps, long status lines are
  split over two lines, and the maths/tips/NOVA overlays sit clear of the
  HUD — text does not merge or overlap at HD, Full HD, QHD or 4K
- **Controls / shortcuts** (press **F2** in game for the full list):
  Esc pause/resume/back, R restart, H hint, M music on/off (Memory mode:
  replay pattern), F fullscreen, V voice, T click tunes, F1 advanced panel,
  F2 shortcuts help, 1-9/0 jump to a game from the menu, mouse drag/click,
  Q/E rotate, right-drag orbit, wheel zoom, WASD pan

## Project structure

```
neon-mind-lab/
├── Assets/
│   ├── Scripts/
│   │   ├── Core/        GameTypes.cs, SaveSystem.cs, GameBootstrap.cs
│   │   ├── Gameplay/    PlayerController.cs, PuzzleManager.cs, PhysicsManager.cs,
│   │   │                LaserSystem.cs, Interactables.cs, LevelGenerator.cs,
│   │   │                PuzzleModes.cs (Number/Cube/Alphabet/Memory/Projectile)
│   │   ├── AI/          AIAssistant.cs
│   │   ├── UI/          UIManager.cs, ModeIconFactory.cs (procedural mode icons)
│   │   └── Audio/       SoundManager.cs, VoiceAssistant.cs
│   ├── Editor/          NeonMindLabEditor.cs (scene / URP / build menus)
│   ├── Scenes/          Main.unity (created by the editor menu)
│   ├── Materials/  Prefabs/  Audio/  Settings/
├── Packages/manifest.json        (URP 14.0.9 for Unity 2022.3)
├── ProjectSettings/ProjectVersion.txt
├── docs/LEVEL_DESIGN.md
├── Builds/              (Windows .exe output)
├── installer/BrainBlocks.iss  (Inno Setup script -> BrainBlocks-Setup.exe)
└── start.bat            (Windows launcher)
```

Everything (room, objects, UI, music) is generated in code, so the project
runs with **zero prefabs or imported assets**. Art/audio can be swapped in later.

## Setup guide (step by step)

1. Install **Unity Hub** and **Unity 2022.3 LTS** (2022.3.20f1 or newer 2022.3.x)
   with the **Windows Build Support (IL2CPP or Mono)** module.
2. Unzip this project, then in Unity Hub choose **Open** and select the
   `neon-mind-lab` folder. First import downloads URP from `Packages/manifest.json`
   (needs internet once).
3. In Unity, use the menu **Brain Blocks → Setup URP Pipeline Asset**
   (creates/assigns the URP asset with HDR + MSAA + shadows).
4. Use **Brain Blocks → Create Main Scene** (creates `Assets/Scenes/Main.unity`
   and adds it to Build Settings).
5. Press **Play**. Main menu → **PLAY** → choose one of the 10 puzzle
   games → choose an unlocked level (Level 1 first; completing it unlocks
   Level 2, and so on). (Even an empty scene works:
   `GameBootstrap` auto-creates the game at runtime.)
6. Build the Windows game: **Brain Blocks → Build Windows EXE**
   → `Builds/Windows/BrainBlocks.exe`. Or File → Build Settings →
   PC, Mac & Linux Standalone → Windows x86_64 → Build.

### Windows installer (Setup.exe)

Brain Blocks is a Windows desktop application, so it can be shipped as a
normal `Setup.exe` installer using the included Inno Setup script
[`installer/BrainBlocks.iss`](installer/BrainBlocks.iss):

1. Build the game first: **Brain Blocks → Build Windows EXE**
   (creates `Builds/Windows/BrainBlocks.exe` + `BrainBlocks_Data/`).
2. Install **Inno Setup 6** (free) from https://jrsoftware.org/isinfo.php
3. Open `installer/BrainBlocks.iss` in Inno Setup and press **Compile**
   (or run `ISCC.exe installer\BrainBlocks.iss` from a terminal).
4. The installer is created at `Builds/Installer/BrainBlocks-Setup.exe`.
   Running it installs Brain Blocks to Program Files (or a chosen folder),
   adds Start Menu shortcuts, optionally a desktop icon, and an uninstaller.

### Windows launcher

Double-click **`start.bat`**: it runs `Builds\Windows\BrainBlocks.exe` if a
build exists; otherwise it looks for Unity Hub / a Unity 2022.3 editor and
opens this project; if neither is found it explains what to install.

## How to play

| Input | Action |
|---|---|
| Left mouse drag | Drag crates / blockers / movable mirrors (spring physics) |
| Left click | Toggle a circuit node |
| Q / E | Rotate selected mirror |
| Shift + mouse wheel | Rotate selected mirror (snaps when AI assist is on) |
| Right mouse drag | Orbit camera |
| Mouse wheel | Zoom |
| W A S D | Pan camera |
| R | Restart level (clears resume snapshot) |
| H | Ask AI assistant for a hint |
| Esc | Pause / resume / back (menu: quit confirmation) |
| M | Music on/off (Memory mode: replay pattern) |
| F | Fullscreen on/off |
| V / T | Voice on/off / click tunes on/off |
| F1 / F2 | Advanced panel / shortcuts help |
| 1-9, 0 | Jump to a game (from menu) |
| Click tiles/pads/cubes | Number, Cube, Alphabet and Memory modes |
| Arrow keys + Space | Projectile mode: aim angle/power, fire |

Win a level by meeting **all** objectives at once: energise the laser target,
load pressure plates with enough mass, and connect every circuit node.
In the other 9 modes the HUD objective shows the goal (missing number, cube
pattern, word, gravity/circuit/weight/platform objective, memory sequence,
or hitting the projectile target). Stars and unlocks are saved **per mode**;
total stars = 150 campaign + 270 mode stars = 420. Unlocks are sequential
in the campaign and in every mode: only Level 1 starts unlocked, completing
level N unlocks N+1, locked levels are labelled LOCKED and cannot be
selected, and a failed (timed-out) run never unlocks the next level.

## Save data

JSON at `%USERPROFILE%\AppData\LocalLow\<Company>\neon-mind-lab\neon_mind_lab_save.json`
(profile + highest profile-frame tier, stars, coins, skins, rooms,
leaderboard with frame tiers, settings — including Music/SFX/
Tunes on-off, volume levels and Voice on/off — AI difficulty).
Menu **Brain Blocks → Open Save Folder** jumps to it. Settings → RESET SAVE wipes it
(and restores music/SFX/tunes/voice defaults: on, 60% / 80%).

## Extending

- **New level types**: add a `PuzzleObjectKind`, build it in
  `PuzzleManager.BuildObject`, place it in `LevelGenerator`.
- **Real audio**: assign clips to `SoundManager` fields in the inspector.
- **Online leaderboard**: replace `SaveSystem` leaderboard list with your API calls.
- Level design for the first 10 levels: see `docs/LEVEL_DESIGN.md`.

## Advanced features (F1 panel / Settings → ADVANCED)

Press **F1** in game for the advanced panel. Honest status:

**Real, working in code (local):**
- Reflection probes (realtime, every frame) + HDR; dynamic GI-style fill
  light intensity; day/night cycle; weather rain + fog
- Water pool (buoyancy/drag/splash) + electric nodes with spark conduction
  effect; destructible glass panes (click → physics shards)
- **NOVA 3D robot assistant**: follows you, bobs, talks (voice + on-screen),
  gives AI hints; adaptive-difficulty tracker (mouse travel / clicks /
  rapid-click mistakes → logistic skill score → difficulty 1-10, customises
  assist); procedural levels from any seed; daily challenge (date seed)
- Gravity direction change (down/left/up), magnets, momentum portals,
  rope + cloth + fluid verlet particle sims, live maths HUD
  (velocity / angle / force mg / estimated range / trajectory maths)
- Local co-op 2P (Player 2 block on I/J/K/L + gamepad), leaderboard,
  level-editor click-place blocks with base64 share-code export/import,
  replay record/playback (ghost blocks), cutscene camera path,
  achievements, store skins/coins (Settings), controller support
  (A=hint, B=reset, stick=Player 2), spatial audio, loading tips,
  particles (sparks / smoke / electricity / explosion), FSR-style
  render-scale upscaling, 4K/120 FPS request, auto graphics detection
  (GPU name/VRAM → quality)

**Stubs / external service or hardware needed (labelled \* in game):**
- True DXR ray tracing: URP has no path-tracing path — needs HDRP + DXR GPU.
  Realtime reflection probes are the real local equivalent provided.
- DLSS: needs the NVIDIA DLSS SDK; falls back to render-scale upscaling.
  120 FPS also needs a 120 Hz display.
- Online co-op: architecture stub (`OnlineCoopStub` loopback queue) — needs
  a server/relay (WebSocket/Photon) to go online. Local 2P is real.
- Cloud save: local sync-file export in the save folder (carry it via
  Drive/OneDrive); no cloud account/API is connected.
- VR: VR-ready FOV toggle only — needs the XR plugin + a headset.
- Voice commands ("Hint" / "Reset"): Windows SAPI recognition is attempted
  where available with H/R keyboard fallback; recognition quality depends
  on the Windows speech setup. Spoken voice output (NOVA) is real.
