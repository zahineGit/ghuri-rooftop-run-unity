# GHURI – Rooftop Run: playable ad

A 25-second playable ad for the game, built with three.js from the game's own art: the Tripo kid and props, the Mixamo animations, the textures and the skyline painting. It matches the game's lighting, fog, curved road, camera and HUD.

Each ad network gets **one self-contained HTML file** of about **1.4 MB**, with no outside requests (only Google's required ExitApi script).

## What the player does

1. The title screen asks for a swipe or a key press.
2. The run pauses four times to teach a move: switch lanes, vault a parapet, slide under laundry, leap a gap. Time slows almost to a stop until the player does it, and the three tutorial obstacles can't end the run.
3. Then comes a short stretch with no help: dodge crates and drums, vault, jump a second gap, slide.
4. The end card shows the score and kites with a **PLAY NOW** button. A small PLAY NOW button is also on screen the whole time.

## Ad networks

| File | Networks | Install button calls |
|---|---|---|
| `ghuri-playable-mraid.html` | AppLovin, Unity Ads, ironSource, Liftoff/Vungle, Moloco, Chartboost and other MRAID networks | `mraid.open(url)` |
| `ghuri-playable-google.zip` | Google Ads (HTML5) | `ExitApi.exit()` |
| `ghuri-playable-meta.html` | Meta / Audience Network (2 MB limit) | `FbPlayableAd.onCTAClick()` |
| `ghuri-playable-mintegral.html` | Mintegral | `install()`, plus `gameReady()` and `gameEnd()` |
| `ghuri-playable-tiktok.html` | TikTok / Pangle | `playableSDK.openAppStore()` or `openAppStore()` |
| `ghuri-playable-preview.html` | A plain browser | Opens the store link in a new tab |

The MRAID build waits for `ready` and for the ad to be on screen before it starts. Every build pauses the game and the sound while the ad is hidden.

Store links are set in [`ad.config.json`](ad.config.json). Until the game has App Store and Google Play listings, every button opens the web version.

## Building

Needs Node.js 20 or later.

```
npm install
npm run build        # all networks -> dist/
npm run preview      # preview build, served on http://127.0.0.1:8090
```

The page is small because the whole bundle (three.js, models, textures) is DEFLATE-compressed and unpacked when the ad opens by [`src/inflate.js`](src/inflate.js), a 2 KB decoder. The build checks that the decoder gives back the exact bundle before writing each file.

## Art

- `npm run textures` shrinks the Unity project's textures to WebP in `assets/tex/`.
- `npm run models` converts the Unity project's FBX models to compressed glTF in `assets/models/`.

The kid and its animations come from Mixamo, whose terms don't allow sharing the raw files, so `kid.glb` and `anim-*.glb` aren't in the repository. Restore the kid in the Unity project first ([docs/MIXAMO_SETUP.md](../docs/MIXAMO_SETUP.md)), then run `npm run models`.

## Code

| File | What it does |
|---|---|
| `src/main.js` | The scripted run: level layout, kid controls and animations, tutorial pauses, camera, HUD and end card |
| `src/kit.js` | Builds the rooftops, walls, neighbouring buildings, laundry and kites from code (a port of the game's `Kit.cs`) |
| `src/shaders.js` | The game's look: wrap lighting, fog, rim light, colour grade and the curved-world bend |
| `src/ad.js` | The per-network layer: start, pause and the install button |
| `src/sound.js` | Sound effects synthesised with Web Audio |
| `src/index.html` | The page template, HUD and end card |
