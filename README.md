# GHURI – Rooftop Run

A 3D endless runner for the browser, set on the rooftops of Old Dhaka at sunset. A kid chases a runaway kite across the rooftops: running, vaulting walls, climbing ledges, wall-running across wide gaps and riding the Kite Wind.

Built with **Unity 6 (6000.3.28f1) + URP**, for **WebGL** on iPhone, Android, Windows and Mac, targeting 60 FPS.

**Play it:** https://zahinegit.github.io/ghuri-rooftop-run/

Images and models are stored with **Git LFS**: install it (`git lfs install`) before cloning, or use GitHub Desktop, which includes it.

## Controls

| Action | Touch | Keyboard |
|---|---|---|
| Change lane | Swipe left / right, or the arrow buttons | A / D or ← / → |
| Jump (also vault, climb, wall run) | Swipe up, or the jump button | W, ↑ or Space |
| Slide / fast-fall | Swipe down, or the slide button | S or ↓ |
| Glide (during Kite Wind, in the air) | Hold jump | Hold Space |
| Pause | Pause button | Esc or P |

## Gameplay

- **Parkour moves:** jump, slide, a one-hand vault over low walls, a pull-up onto higher roofs, a wall run along building walls across gaps too wide to jump, and a forward roll after big drops. A late jump at a ledge still climbs (a short brace window), and roofs after a climb or wall run always start clear.
- **Kite Wind:** a power-up that lets the kid glide, shown with spiralling ribbons, wind wisps, sparks and a burst when it starts.
- **Endless, never the same:** 20 m rooftop sections are picked by rules from 12 roof types in 3 districts (residential terrazzo, old-town brick and terracotta, market with iron railings). The district changes every 8–14 roofs, the same roof type never repeats within 4, and each roof gets its own prop groups (water corner, storage, sitting area, utility, garden), weathering layout, laundry and graffiti.
- **Fair difficulty:** gap widths follow the running speed, obstacles stay visible far enough ahead at top speed, and on-screen hints introduce each parkour move.

## Art pipeline

- **Concept and textures:** style frame, prop concepts, skyline backdrop and surface textures made with Gemini and Tripo's image tool. `tools/make-textures.ps1` and `tools/TexTool.cs` make them tile seamlessly and generate normal maps and the grime atlas.
- **3D models:** the kid and all props (water tanks, satellite dish, drums, plants, stairs, crates, bench, buckets, TV antenna) were generated in Tripo from those concepts.
- **Animation:** the kid was rigged in Mixamo, with 11 Mixamo animations (run, jump, slide, vault, climb, wall run, roll, fall, stumble, crash, idle). Each move plays only the part of its clip that fits, timed to the move.
- **Rendering:** custom URP shaders with normal maps, a low sunset sun with soft shadows, sheen, corner darkening, large-scale floor variation and a transparent grime layer (moss, damp stains, dirt, algae). Bloom, warm colour grading and a vignette on top.

## Restoring the kid

The rigged kid and its animations are **not in this repository**: Mixamo's terms don't allow sharing the raw files. The kid's Tripo texture (`kid_basecolor.png`) is included. To restore it:

1. Upload the Tripo kid model to [Mixamo](https://www.mixamo.com) and let it auto-rig. Download it as FBX (with skin) and save it as `GHURI-Rooftop-Run/Assets/_Project/Art/Kid/ghuri-kid.fbx`.
2. On that character, download these animations as FBX **without skin**, In Place where offered, into the same folder:

   | File | Mixamo animation |
   |---|---|
   | `kid@run.fbx` | Sprint |
   | `kid@jump.fbx` | Unarmed Jump Running |
   | `kid@slide.fbx` | Running Slide |
   | `kid@crash.fbx` | Fall Flat |
   | `kid@stumble.fbx` | Hit To Side Of Body |
   | `kid@fall.fbx` | Falling Idle |
   | `kid@land-roll.fbx` | Falling To Roll |
   | `kid@vault.fbx` | Jumping |
   | `kid@idle.fbx` | Happy Idle |
   | `kid@climb.fbx` | Climbing |
   | `kid@wallrun.fbx` | Wall Run |

3. Run **GHURI → Setup Project**.

## Building

1. Unity 6000.3.28f1 with the **Web Build Support** module.
2. Open `GHURI-Rooftop-Run/` and run **GHURI → Setup Project** once. It imports the art, creates the materials and the kid's animator, builds the Main scene and sets the player settings.
3. Run **GHURI → Build Web (release)**. The output goes to `builds/web/`.

Command-line build:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe" -batchmode -projectPath D:\ghuri\GHURI-Rooftop-Run -buildTarget WebGL -executeMethod Ghuri.EditorTools.GhuriSetup.SetupAndBuildWeb -quit -logFile D:\ghuri\logs\web.log
```

The build uses Gzip with decompression fallback, so it runs from any static host (GitHub Pages, itch.io, Netlify). To test it locally, serve `builds/web/` over HTTP:

```powershell
python -m http.server 8080 --directory D:\ghuri\builds\web
```

The Main scene holds a single `GHURI` object on purpose: the rooftops, kid, props, camera and HUD are all built from code when the game starts.

## Architecture

| Folder | What it does |
|---|---|
| `Core/` | `GameBootstrap` (state machine: Title → Run → Pause → Crashing → GameOver, floating origin every 200 m), `GameAssets`, `PerfGovernor` (adaptive quality) |
| `Config/` | `RunnerConfig` and `DifficultyProfile` ScriptableObjects for all tuning values |
| `World/` | `TrackGenerator` (roof sections, lanes, gaps, ledges, wall-run gaps, district rules), `ChunkLibrary`, `Kit` and `PropFactory` (modular roofs, walls, building fronts, prop groups), `GrimeMesh` (weathering layer), `PoolService`, `DayCycle`, `Environment` (sky, skyline, runaway kite) |
| `Player/` | `PlayerController` (lanes, jump with coyote time and buffering, slide, vault, climb, wall run, roll, glide, lane-based collision), `KidRig` (Mixamo animator driver) |
| `Input/` | `InputRouter` (swipes, taps, holds, touch buttons, keyboard, buffered commands) |
| `Fx/` | `CameraRig` (chase camera with climb, wall-run and drop framing), `FxService` (Kite Wind, particles), `PostFx` |
| `Audio/` | `SynthClips` (sound effects and an original music loop synthesised at runtime), `AudioService` |
| `UI/` | uGUI built in code: title, HUD panels, Kite Wind timer ring, touch buttons, pause and game over; safe-area aware, works in portrait and landscape |
| `Shaders/` | Custom URP shaders: lit world with normal maps and shadows, decals, sky, skyline backdrop, silhouettes, additive FX |

## Performance

| Measure | Approach |
|---|---|
| Draw calls | Few shared materials, SRP batcher, one grime mesh per roof, pooled prop meshes |
| Models | About 2,500–5,000 triangles per prop, 512–1024 px textures |
| Allocations | Object pooling, no `Instantiate` during a run, zero-allocation HUD digits |
| Collision | Custom lane and box checks, no physics engine |
| Adaptive quality | `PerfGovernor` drops shadows and glow, then render scale, only after a full second of slow frames; the Low quality setting turns them off from the start |
| Precision | Floating origin shift every 200 m |

The release browser build is about 18 MB (Gzip). It was played in a desktop Chromium browser (title, run, pause, game over, restart) with no script errors. Windows builds and the Unity editor were tested with an autopilot at 1366×768 landscape and 540×960 portrait: 60 FPS with occasional single-frame dips, no errors. Real phones have **not** been tested yet.

## How AI was used

- **Code:** all code, shaders, the build tooling and the test harness were written with Claude (Anthropic) in Claude Code, working from the GHURI game design document and environment design guide.
- **Art:** concept images and textures came from Gemini and Tripo's image tool; 3D models from Tripo; rigging and animations from Mixamo.
- **Testing:** gameplay was checked with an autopilot that drives test builds and records screenshots and frame-by-frame films of each move. It only runs when the test switches are given and never in a normal build or a normal press of Play.

## Credits

Design: Zahine Abdullah. 3D models: generated with Tripo. Animations: Mixamo (Adobe). Concept art and textures: generated with Gemini and Tripo. Music and sound effects are synthesised at runtime. Font: Unity's built-in LegacyRuntime font.
