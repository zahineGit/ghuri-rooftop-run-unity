# Setting up the kid (Mixamo)

The playable kid is rigged and animated with [Mixamo](https://www.mixamo.com) (free, needs an Adobe account). Mixamo's terms let you use its characters and animations in your own games, but not share the raw files. So the rigged kid and its 11 animations are **not in this repository**. This page shows how to recreate them in about 15 minutes.

Without these files the project still opens and compiles, and **GHURI → Setup Project** sets up everything else. The game runs, but the kid is invisible.

## What you need

- A free Adobe account to sign in to Mixamo.
- The unrigged kid model from this repository: [`art/kid-source/ghuri-kid-tripo.fbx`](../art/kid-source/ghuri-kid-tripo.fbx). It was generated in Tripo. Its texture is already in the project at `GHURI-Rooftop-Run/Assets/_Project/Art/Kid/kid_basecolor.png`.

## 1. Rig the kid

1. Sign in at [mixamo.com](https://www.mixamo.com) and click **Upload Character**.
2. Pick `art/kid-source/ghuri-kid-tripo.fbx`.
3. In the Auto-Rigger, place the markers on the chin, wrists, elbows, knees and groin. Leave **Use Symmetry** on and choose **Standard Skeleton (65)**.
4. Check the preview, then click **Next** until the character is loaded.
5. Click **Download** with these settings, and save the file as `ghuri-kid.fbx`:

   | Setting | Value |
   |---|---|
   | Format | FBX Binary (.fbx) |
   | Skin | With Skin |
   | Pose | T-pose |

## 2. Download the animations

Search for each animation below while the kid is your current character. Keep each one's default settings, except: if the animation shows an **In Place** checkbox, tick it.

Download each with these settings, and rename the file as in the table:

| Setting | Value |
|---|---|
| Format | FBX Binary (.fbx) |
| Skin | **Without Skin** |
| Frames per second | 30 |
| Keyframe reduction | none |

| Save as | Mixamo animation | Used for |
|---|---|---|
| `kid@run.fbx` | Sprint | running |
| `kid@jump.fbx` | Unarmed Jump Running | jumps and the climb pull-up |
| `kid@slide.fbx` | Running Slide | sliding under laundry |
| `kid@vault.fbx` | Jumping | vaulting low walls |
| `kid@climb.fbx` | Climbing | imported for the climb state |
| `kid@wallrun.fbx` | Wall Run | wall runs (mirrored for the other side) |
| `kid@land-roll.fbx` | Falling To Roll | landing roll after big drops |
| `kid@fall.fbx` | Falling Idle | long falls |
| `kid@stumble.fbx` | Hit To Side Of Body | stumbles |
| `kid@crash.fbx` | Fall Flat | crashing |
| `kid@idle.fbx` | Happy Idle | title screen |

The names must match exactly, including the `@` and the hyphen in `land-roll`. The setup step looks the clips up by file name.

## 3. Put the files in the project

Copy `ghuri-kid.fbx` and the 11 `kid@*.fbx` files into:

```
GHURI-Rooftop-Run/Assets/_Project/Art/Kid/
```

That folder already holds `kid_basecolor.png`. The `.gitignore` keeps these FBX files out of git, so they can't be pushed by accident.

## 4. Run the setup

In Unity, click **GHURI → Setup Project**. It:

- builds a Humanoid avatar from `ghuri-kid.fbx`,
- retargets all 11 clips onto it, with looping and root settings per clip,
- creates the kid's Animator controller, including a mirrored wall-run state,
- links the kid into `Config/GameAssets.asset`.

The Console should show a line like `[GHURI] clip Run length=…` for each of the 11 clips, and no `missing clip` errors. Press **Play**: the kid should run.

## Troubleshooting

| Problem | Fix |
|---|---|
| `kid avatar is not humanoid` | The rig failed. Re-rig in Mixamo with Standard Skeleton (65) and download **With Skin**. |
| `missing clip <name>` | A file is missing or misnamed. Compare against the table above. |
| The kid slides forward or drifts | That animation was downloaded without **In Place**. Download it again with the box ticked. |
| The kid is invisible | `ghuri-kid.fbx` isn't in `Art/Kid/`, or Setup Project hasn't been run since you added it. |
| The kid is white or untextured | `kid_basecolor.png` is missing from `Art/Kid/`. Restore it from git. |

The animations are timed in code: each move plays only the part of its clip that fits, so different Mixamo animations of similar length also work, though their timing may need tuning in `Scripts/Player/KidRig.cs`.
