# FruitSlasha

A free, portrait-mode 3D arcade game for Android. Swipe across flying fruit, dodge bombs, and slice three or more fruits in one swipe for combo bonuses. It plays offline, needs no account, and is supported by AdMob ads (banner on menus, occasional interstitial between runs). All four modes are free.

**Publishing:** see [PLAY_STORE.md](PLAY_STORE.md) for signing, the store listing, data safety answers and the release checklist. Privacy policy: [PRIVACY.md](PRIVACY.md).

![Brand preview](docs/brand_preview.png)

| | |
|---|---|
| Engine | **Unity 6.3 LTS — editor `6000.3.13f1`** (any later 6000.3.x patch should also work) |
| Language | C# (built-in render pipeline, uGUI, legacy Input Manager) |
| Platform | Android, portrait only, ARM64 + ARMv7, IL2CPP |
| Package name | `com.robertlangat.fruitslasha` |
| Network | Gameplay works offline; internet is used only for ads. No account. |
| Ads | Google Mobile Ads 11.7.0 (OpenUPM) with UMP consent. Debug builds use Google test ads; release builds use the real units in `AdsManager.cs`. |

> **Status:** builds cleanly in GitHub Actions (Unity 6000.3.13f1). All EditMode tests pass. The latest debug APK is always at https://github.com/robertlangat/fruitslasha/releases/download/debug-latest/FruitSlasha-debug.apk. On-device testing is still to be done (see the [checklist](#test-checklist-and-results)).

---

## Game rules

**Everywhere**
- Swipe (drag) across fruit to slice it. Each fruit is worth **10 points** and only counts once. It splits into two halves with a juice burst, a splat and a slice sound.
- Hits are checked along the **whole path** between touch samples. Each frame's swipe segment is tested against each object's movement that frame, so a fast flick still cuts everything it crosses.
- **Combo:** slicing **3 or more fruits in one continuous swipe** (finger never lifted) earns a bonus of **10 × fruits** and a "N FRUIT COMBO" popup.
- **Bombs** are black and spiky, with a pulsing red ring and a glowing fuse. They make a rising whistle when launched and hiss while flying. Slicing one triggers an explosion, flash, screen shake and vibration, plus the current mode's penalty.
- Difficulty rises over time through higher launch gravity (faster arcs), shorter gaps between waves, more fruit per wave and more bombs.

| Mode | Rules (defaults) |
|---|---|
| **Classic** | 3 lives. Every fruit that falls off-screen unsliced costs a life, and so does every bomb hit. The run ends when all lives are gone. |
| **Time** | 60 seconds to score as much as you can. Missed fruit costs nothing. A bomb removes 5 seconds. The last 10 seconds tick down in red. |
| **Pipeline** | Fruit shoots straight up the left, centre and right lanes in an L-C-R-C pattern, and each wave is faster. Every 5 slices in a row raises the score multiplier by ×0.5, up to ×4. A missed fruit or a bomb costs 1 of 3 lives and resets the streak. |
| **One Shot** | Each wave allows **one swipe**. All of a wave's fruit peaks at the same moment along one line, so a well-timed swipe can reach every piece. Slice them all to clear the wave (+20 per fruit). Leaving any fruit, letting one fall, or hitting a decoy bomb (from wave 3) ends the run. A swipe only counts once wave fruit is on screen, so a stray touch before it appears doesn't use up the wave. |

**First-run tutorial:** the first time any mode is started, a three-step practice runs first: slice a fruit, let a bomb fall, then make a 3-fruit combo. A failed step repeats, and the tutorial can be skipped. You can replay it from *How to Play* or *Settings*.

### Tuning
All timers, scores, lives, penalties, wave sizes and difficulty curves are in one ScriptableObject: **`Assets/Resources/FruitSlashaConfig.asset`**. *FruitSlasha → Setup Project* creates it, and you edit it in the Inspector. The defaults live in [`GameConfig.cs`](Assets/Scripts/Runtime/Config/GameConfig.cs).

---

## Screens and features
- **Home:** logo, Play, High Scores, How to Play, Settings.
- **Mode selector:** four cards showing each mode's rules and your personal best.
- **HUD:** score with a pop animation, best score, lives, timer (Time mode), streak or wave status (Pipeline and One Shot), and a pause button.
- **Pause menu:** Resume, Restart, Home. The game also pauses automatically when you switch apps, lock the screen or press Android Back.
- **Results:** title and reason, score, a NEW PERSONAL BEST badge, best combo, personal best, fruit sliced, plus longest streak or waves cleared. Big **RETRY** button, plus Modes and Home.
- **High scores:** best score and top combo, **saved separately for each mode** in PlayerPrefs.
- **Settings:** music, sound effects and vibration toggles (saved across app restarts), replay tutorial, and reset high scores (asks for confirmation).
- **Android safe areas:** the game draws edge to edge, and all UI sits inside `Screen.safeArea`. Fruit spawns inside the safe horizontal bounds.
- **Performance:** fruit, bombs, halves, splats and score popups come from object pools. Juice and spark bursts all go through two shared `ParticleSystem.Emit` calls. Meshes and textures are built once at startup. Shadows are off and the frame rate targets 60 fps.

---

## Project layout

```
Assets/
  Resources/
    Art/            logo, icon, backgrounds, UI + FX sprites (generated)
    Audio/          all sound effects and two music loops (generated)
    Fonts/          Archivo Black + Montserrat (SIL OFL 1.1, licence files included)
  Scripts/
    Runtime/
      Config/       GameConfig (every tunable value)
      Core/         GameManager (boot + app flow), save data, audio, haptics, shared types
      Gameplay/     Arena (shared slicing system), SwipeInput, Effects, pooled views
      Modes/        Classic, Time, Pipeline, One Shot, Tutorial
      Visuals/      FruitCatalog + procedural meshes/textures for 9 fruits and the bomb
      UI/           UIManager (all screens) + helpers
    Editor/         ProjectSetup (scene, settings, icon, shaders), BuildScript, import rules
  Tests/EditMode/   NUnit tests for slicing geometry, scoring and every mode's rules
tools/generate_assets.py   regenerates every art and audio file
.github/workflows/android.yml   cloud tests + APK/AAB builds (GameCI)
```

The game builds itself at runtime. `GameManager` boots through `[RuntimeInitializeOnLoadMethod]` and creates the camera, lights, UI and systems in code. The only scene, `Assets/Scenes/Main.unity`, is empty, and *FruitSlasha → Setup Project* generates it. That means there are no hand-edited scene or prefab files to break in merges.

Fruit roster: orange, lemon, apple, mango, banana, pineapple, coconut, watermelon and kiwi. Each one has its own shape, skin pattern, cut-face pattern (segments, seeds, core, pit and so on), juice colour and slice pitch.

---

## Build instructions

### Requirements
- Unity Hub with **Unity 6000.3.13f1** (or a newer 6000.3.x LTS patch) and the **Android Build Support** module, including *OpenJDK* and *Android SDK & NDK Tools*.
- A free Unity Personal licence.
- Roughly 10 GB of free disk space for the first Android IL2CPP build.

### Open the project
1. In Unity Hub, choose *Add → Add project from disk* and select this folder. If Hub asks about the version, pick your installed 6000.3.x.
2. On first open, Unity creates `Packages/manifest.json`, `ProjectSettings/` and the `.meta` files, and *FruitSlasha → Setup Project* runs automatically. It:
   - creates `Assets/Scenes/Main.unity` and adds it to Build Settings
   - creates `Assets/Resources/FruitSlashaConfig.asset`
   - sets the package name, version 1.0.0, portrait orientation, IL2CPP, ARM64/ARMv7, the icon, edge-to-edge drawing and the legacy Input Manager
   - adds the shaders the game uses at runtime to *Always Included Shaders*
3. If Unity asks to restart because the input handling changed, accept. Then commit the generated `Packages/`, `ProjectSettings/` and `*.meta` files.
4. Press **Play** to try it in the editor. Use the mouse as your finger, and set the Game view to a portrait resolution such as 1080×2400.

### Debug APK, locally
- In the editor, choose **FruitSlasha → Build Debug APK**. The output is `Builds/Android/FruitSlasha-debug.apk`.
- From the command line:
  ```bash
  <Unity> -batchmode -quit -projectPath . -buildTarget Android \
    -executeMethod FruitSlasha.EditorTools.BuildScript.BuildDebugApk -logFile build.log
  ```
- To install: `adb install -r Builds/Android/FruitSlasha-debug.apk`

### Debug APK, in the cloud (GitHub Actions)
1. Activate a Personal licence in Unity Hub (*Preferences → Licenses → Add*). Copy the contents of `Unity_lic.ulf`:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
2. Add three repository secrets: `UNITY_LICENSE` (the file contents), `UNITY_EMAIL` and `UNITY_PASSWORD`.
3. Push to `main` or any `feature/**` branch, or run the workflow by hand. The workflow runs the EditMode tests, then uploads **`FruitSlasha-debug-apk`** as a workflow artifact. Download it from the run page and sideload it.

### Signed Android App Bundle (.aab) for Google Play
1. **Create an upload key once, and keep it outside the repo.** `.gitignore` already blocks `*.keystore` and `*.jks`.
   ```bash
   keytool -genkeypair -v -keystore ~/keys/fruitslasha-upload.keystore \
     -alias fruitslasha -keyalg RSA -keysize 2048 -validity 10000
   ```
2. **Build locally.** Pass the key through environment variables. The build script reads them, and nothing is written into the project.
   ```bash
   export FS_KEYSTORE_PATH=~/keys/fruitslasha-upload.keystore
   export FS_KEYSTORE_PASS='…'  FS_KEY_ALIAS=fruitslasha  FS_KEY_PASS='…'
   <Unity> -batchmode -quit -projectPath . -buildTarget Android \
     -executeMethod FruitSlasha.EditorTools.BuildScript.BuildReleaseAab -logFile build.log
   ```
   The output is `Builds/Android/FruitSlasha-release.aab`. You can also use *FruitSlasha → Build Release AAB (signed)* after setting the same variables, or set the keystore under *Project Settings → Player → Publishing Settings*. Don't commit that.
3. **Or build in CI.** Add the secrets `ANDROID_KEYSTORE_BASE64` (`base64 -w0 fruitslasha-upload.keystore`), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME` and `ANDROID_KEYALIAS_PASS`. Then run the workflow manually with **release** ticked. The signed bundle is uploaded as `FruitSlasha-release-aab`.
4. In the Play Console, enrol in **Play App Signing** and upload the `.aab`. Before each new upload, raise `ProjectSetup.Version` and `ProjectSetup.VersionCode` in `Assets/Scripts/Editor/ProjectSetup.cs`, or change them under Player Settings.
5. Before you publish, check that the target API level meets Google Play's current requirement. The project uses *Automatic (highest installed)*.

---

## Asset credits

Everything except the two fonts was made for this project, either from code in this repository or by `tools/generate_assets.py`. There are no third-party samples, stock images or models.

| Asset | Source | Licence |
|---|---|---|
| Logo, app icon, menu and game backgrounds, splat, glow and UI sprites (`Assets/Resources/Art`) | Generated by `tools/generate_assets.py` (Pillow + NumPy) | Original work, same licence as this project |
| All sound effects: slices, swipe, combo, bomb whistle, fuse, explosion, launch, miss, life lost, tick, wave clear, start, game over, click (`Assets/Resources/Audio`) | Synthesized by `tools/generate_assets.py` | Original work |
| Music loops `music_menu`, `music_game` | Composed procedurally by `tools/generate_assets.py` | Original work |
| 3D fruit, fruit halves, bomb; skin and flesh textures | Built at runtime by `ProceduralMeshes.cs` / `ProceduralTextures.cs` | Original work |
| **Archivo Black** font | © 2017 The Archivo Black Project Authors (Omnibus-Type) | SIL Open Font License 1.1 (`Assets/Resources/Fonts/ArchivoBlack-OFL.txt`) |
| **Montserrat** font | © 2024 The Montserrat.Git Project Authors (github.com/JulietaUla/Montserrat) | SIL Open Font License 1.1 (`Assets/Resources/Fonts/Montserrat-OFL.txt`) |

To regenerate the art and audio, run `python3 tools/generate_assets.py`. It needs `numpy` and `Pillow`.

---

## Test checklist and results

### Automated (EditMode, NUnit). Passing in CI (24/24)
These run in CI (`editmode-tests` job) or in *Window → General → Test Runner → EditMode*:

| Area | Tests |
|---|---|
| Fast swipes | Swipe whose endpoints are far from the fruit but whose path crosses it hits; a path beside the fruit misses; a fruit that moves across the blade within one frame is hit |
| Scoring | Each fruit counts once; combo needs 3+ in one swipe; bonus applied at swipe end; 2-fruit swipe gets none |
| Classic | Three misses end the run; a bomb costs one life; the optional *bomb ends run* setting; waves keep spawning |
| Time | Ends at 60 s; misses are free; a bomb removes 5 s |
| Pipeline | Lanes alternate L-C-R-C; the streak raises the multiplier; a miss or bomb resets the streak and costs a life |
| One Shot | Wave fruit all peak together on screen; slicing all in one swipe clears the wave and that swipe can't be reused; a partial swipe, a fallen fruit or a bomb ends the run; fruit count grows with waves |
| Tutorial | Completes after the three steps |
| Saves | Personal bests are stored per mode and only improve |
| Launch maths | Projectiles peak exactly at the requested point; launch delays are respected |

### On-device checklist. Not yet run
Fill this in after installing the debug APK on an Android phone or emulator:

| # | Check | Result |
|---|---|---|
| 1 | App installs, launches in portrait, logo and menu music play | ☐ |
| 2 | First Play runs the tutorial; Skip works; it doesn't show again | ☐ |
| 3 | **Classic:** missed fruit shows a red X and removes a life; a bomb removes a life; the run ends at 0 lives | ☐ |
| 4 | **Fast swipes:** a quick flick across several fruit slices all of them | ☐ |
| 5 | **Combo:** 3+ fruits in one swipe shows "N FRUIT COMBO" with the bonus; lifting the finger between fruits does not | ☐ |
| 6 | **Bomb collision:** explosion, flash, shake, vibration and penalty | ☐ |
| 7 | **Time:** the timer counts down, turns red at 10 s, a bomb removes 5 s, the run ends at 0 | ☐ |
| 8 | **Pipeline:** lane guides show, fruit alternates lanes, the streak multiplier rises, a miss resets it | ☐ |
| 9 | **One Shot:** one swipe clears the wave; a second swipe isn't allowed; a partial swipe ends the run | ☐ |
| 10 | Pause button, Android Back, switching apps and locking the screen all pause; Resume continues | ☐ |
| 11 | Results show score, best combo and personal best; Retry restarts the same mode in one tap | ☐ |
| 12 | Personal bests per mode and the settings survive closing the app | ☐ |
| 13 | Music, effects and vibration toggles each work | ☐ |
| 14 | UI clears notches and rounded corners (test a cut-out device or emulator) | ☐ |
| 15 | Holds about 60 fps on a mid-range phone during busy late-game waves | ☐ |

**Devices tested:** none yet.

---

## Known gaps and next steps
- **Not yet tested on a phone.** Gameplay feel, ad placement and performance need a pass on real devices.
- The music and sound effects are simple synthesized placeholders with a consistent style. A sound designer could replace them file by file under the same names.
- Fruit models are deformed procedural spheres. Hand-modelled meshes could replace the generated ones in `VisualLibrary.Build` without touching gameplay.
- Haptics use Android's `VibrationEffect` through JNI, with a fallback to `Handheld.Vibrate`. Check the feel on real hardware.
