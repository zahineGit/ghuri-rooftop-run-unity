# GHURI – Rooftop Run

**A 3D parkour endless runner across the rooftops of Old Dhaka at sunset.** A kid chases a runaway kite (*ghuri* in Bangla) from roof to roof: vaulting walls, climbing ledges, wall-running across gaps and riding the Kite Wind.

**▶ [Play it in your browser](https://zahinegit.github.io/ghuri-rooftop-run/)** (phone or desktop, no install), or on **[itch.io](https://zahine.itch.io/ghuri-rooftop-run)**

**▶ [Try the playable ad](https://zahinegit.github.io/ghuri-rooftop-run/playable/)**: 25 seconds, built with three.js ([source](playable))

![Kite Wind over the rooftops](docs/media/hero-kite-wind.jpg)

| | |
|---|---|
| **Engine** | Unity 6 (6000.3.28f1), Universal Render Pipeline |
| **Platform** | WebGL: iPhone, Android, Windows, Mac browsers, portrait and landscape |
| **Target** | 60 FPS, 13 MB download |
| **Code** | 31 C# scripts, 5 editor scripts and 8 custom shaders, about 7,700 lines |
| **Role** | Solo project: game design, art direction, programming |

## Highlights

- **Six moves** on top of lane running: jump, slide, a one-hand vault over low walls, a pull-up onto higher roofs, a wall run along building walls across gaps too wide to jump, and a landing roll after big drops.
- **An endless city that doesn't repeat:** 12 rooftop types in 3 districts, picked by rules, each dressed with its own prop groups, weathering, laundry and graffiti.
- **Curved world:** a vertex bend in every world shader makes the rooftops ahead dip away and curve, and the curve slowly swings left and right as you run. It's purely visual, so the gameplay stays on a straight track.
- **A living skyline:** one continuous painted skyline that slides as the curved road turns, tied to how far you run, so the city drifts past like a real distant skyline when you round a bend. The sun hangs over the far end of the road, each district's skyline slides in from the edges, and flocks of pigeons circle overhead.
- **Feel first:** coyote time, input buffering, a brace window for late jumps at ledges, a camera that frames each move, and a first run tuned so every new player gets past the first 20 seconds.
- **Built for phones:** custom lightweight shaders, pooling with no allocations during a run, and a governor that trades shadows, glow and resolution for frame rate only when the device keeps struggling.

## Screenshots

![Running through the residential district](docs/media/gameplay.jpg)

| Wall run, left and right walls · Vault · Landing roll |
|---|
| ![Parkour moves](docs/media/parkour.jpg) |

| Three districts: residential, old town, market |
|---|
| ![Districts](docs/media/districts.jpg) |

| Portrait on phones | Title screen |
|---|---|
| ![Portrait](docs/media/mobile.jpg) | ![Title](docs/media/title.jpg) |

## Controls

| Action | Touch | Keyboard |
|---|---|---|
| Change lane | Swipe left / right | A / D or ← / → |
| Jump (also vault, climb, wall run) | Swipe up | W, ↑ or Space |
| Slide / fast-fall | Swipe down | S or ↓ |
| Glide (during Kite Wind, in the air) | Swipe up and keep your finger down | Hold Space |
| Pause | Pause button | Esc or P |

A "How to play" card shows these at the start of every run, in swipes on a phone or tablet and in keys on a computer. It switches if the player changes device mid-session, e.g. a touch-screen laptop.

## How it works

For a file-by-file map of the game and the ad, and what to edit to change each part, see the **[Technical Guide (PDF)](docs/GHURI-Technical-Guide.pdf)**.

### The endless track
The track is built from 20 m rooftop sections. `TrackGenerator` picks each one from 12 roof types in 3 districts: residential terrazzo, old-town brick and terracotta, and a market with iron railings.

- **Rules keep it fresh.** The district changes every 8–14 roofs, sometimes borrowing a roof from the next district so the change feels gradual. The same roof type never comes back within 4 roofs.
- **Rules keep it fair.** Gap widths follow the running speed, so a gap is never impossible early or trivial late. Obstacles stay visible far enough ahead at top speed. The roof after a climb or a wall run always starts clear.
- **Dressing is layered.** Each roof gets prop groups (water corner, storage, sitting area, utility, garden) placed where they frame the screen edges, a transparent weathering layer (moss, damp stains, dirt, algae) in one of 8 layouts, laundry lines and graffiti.

### Parkour
`PlayerController` runs its own lane-and-box collision with no physics engine, which keeps it exact and cheap. Every move is a small state with its own timing:

- **Vault:** the kid takes off early, plants a hand on the wall top at the highest point and swings over.
- **Climb:** reaching a ledge without jumping gives a 0.14 s brace, so a slightly late tap still climbs. The pull-up gets quicker at speed.
- **Wall run:** each frame the body is placed so the foot nearest the wall touches the wall face. The run ends with a kick-off into the next roof.
- **Animation:** `KidRig` plays only the part of each Mixamo clip that fits the move, stretched to the move's real duration.

### Rendering
- **Custom URP shaders:** normal-mapped surfaces with a low sunset sun, soft shadows, sheen, corner darkening and large-scale floor variation, plus decals, sky, skyline backdrop and additive effects.
- **Post-processing:** bloom, warm colour grading and a vignette.
- **Web-safe:** a build step swaps out three URP shaders that WebGL can't compile, so the browser console stays clean.

### Code layout

| Folder | What it does |
|---|---|
| `Core/` | `GameBootstrap` (state machine: Title → Run → Pause → Crashing → GameOver, floating origin every 200 m), `GameAssets`, `PerfGovernor` (adaptive quality) |
| `Config/` | `RunnerConfig` and `DifficultyProfile` ScriptableObjects for the tuning values |
| `World/` | `TrackGenerator`, `ChunkLibrary`, `Kit` and `PropFactory` (modular roofs, walls, building fronts, prop groups), `GrimeMesh`, `SkyBirds`, `Environment`, `DayCycle`, `PoolService` |
| `Player/` | `PlayerController` (movement, parkour, collision), `KidRig` (animation driver) |
| `Input/` | `InputRouter` (swipes, taps, holds, keyboard, buffered commands; tracks whether the player is on touch or keys) |
| `Fx/` | `CameraRig` (chase camera with framing per move), `FxService` (Kite Wind, particles), `PostFx` |
| `Audio/` | `SynthClips` (sound effects and an original music loop, synthesised at runtime), `AudioService` |
| `UI/` | uGUI built in code: title, HUD, Kite Wind timer ring, how-to-play card, pause and game over; safe-area aware |
| `Shaders/` | The custom URP shaders |
| `Editor/` | One-click project setup, builds, and test tooling |

The Main scene holds a single `GHURI` object on purpose: the rooftops, kid, props, camera and HUD are all built from code when the game starts.

### Performance

| Area | Approach |
|---|---|
| Draw calls | Few shared materials, SRP batcher, one weathering mesh per roof, pooled prop meshes |
| Models | About 2,500–5,000 triangles per prop, 512–1024 px textures |
| Allocations | Object pooling, no `Instantiate` during a run, zero-allocation HUD digits |
| Adaptive quality | "Auto" by default: shadows off on phones; `PerfGovernor` drops glow, then render scale, only after a full second of slow frames |
| Precision | Floating origin shift every 200 m |
| Download | 13 MB, Gzip with decompression fallback, crunched textures |

Windows builds hold 60 FPS at 1366×768 in landscape and portrait, and the browser build plays in desktop Chromium with no console errors.

## Art pipeline

| Step | Tool | Result |
|---|---|---|
| Concepts and textures | Gemini, Tripo image tool | Style frames, prop concepts, skyline paintings, surface textures ([`art/concepts`](art/concepts)) |
| 3D models | Tripo | The kid and 9 props, kept light for phones |
| Rig and animation | Mixamo | Humanoid rig and 11 animations |
| Texture tooling | [`tools/`](tools) | Makes textures tile, builds normal maps, the graffiti decal, the weathering atlas, and cleans the skyline paintings (birds and painted sun removed) and makes each loop end to end |

## Running the project

1. Install **Unity 6000.3.28f1** with **Web Build Support**, and **Git LFS** (images and models are stored with LFS; GitHub Desktop includes it).
2. Clone the repository and open the `GHURI-Rooftop-Run/` folder in Unity Hub.
3. **Add the kid.** Mixamo's terms don't allow sharing its raw files, so the rigged kid and its animations aren't in this repository. Follow **[docs/MIXAMO_SETUP.md](docs/MIXAMO_SETUP.md)** to recreate them (about 15 minutes, free). Without them everything else works, but the kid is invisible.
4. Click **GHURI → Setup Project**. It imports the art, creates the materials and the kid's animator, builds the Main scene and sets the player settings.
5. Press **Play**, or build with **GHURI → Build Web (release)**. The output goes to `builds/web/`.

The web build runs from any static host (GitHub Pages, itch.io, Netlify). To try it locally, serve `builds/web/` over HTTP, for example with `python -m http.server 8080 --directory builds/web`.

## Playable ad

[`playable/`](playable) holds a 25-second playable ad built with three.js from the same art. It ships as one self-contained HTML file of about 1.4 MB for each ad network: MRAID (AppLovin, Unity Ads, ironSource and others), Google Ads, Meta, Mintegral and TikTok. See [playable/README.md](playable/README.md).

## How AI was used

- **Code:** written with Claude (Anthropic) in Claude Code, working from my game design document and environment design guide. I directed the design, reviewed every build and steered the look, feel and tuning.
- **Art:** concept images and textures from Gemini and Tripo's image tool, 3D models from Tripo, rigging and animations from Mixamo.
- **Testing:** an autopilot drives test builds to record screenshots and frame-by-frame films of each move. It only runs with the test switches and never in a normal build.

## Credits

Design and direction: Zahine Abdullah. 3D models generated with Tripo. Animations: Mixamo (Adobe). Concept art and textures generated with Gemini and Tripo. Music and sound effects are synthesised at runtime. Font: Unity's built-in LegacyRuntime font.
