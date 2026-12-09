# Soap Studio (working title)

A relaxing, one finger, portrait 3D soap cutting game for Android and iOS.
Unity 6 LTS, C#, Universal Render Pipeline. Everything you see and hear is built in code:
there are no imported models, textures or sound files, and no prefabs. One scene, one object, one script starts it all.

**This is Phase 1:** Shave mode and Cube mode, 5 soaps, 3 tools, 20 levels, full sound, haptics and effects,
prize reveal, coins, mock ads and analytics events. Phases 2 and 3 are not started.

> The game was written without access to a Unity editor. The C# was type checked against the real
> Unity 6000.3 engine assemblies and the game logic tests were run outside Unity, but nothing has been
> played yet. If the Console shows errors on first open, the pull request description lists where to look first.

---

## 1. Step one: open the project and run "Soap > Setup Project"

You need **Unity 6.3 LTS (6000.3.x)** installed through Unity Hub, with the
**Android Build Support** module (including OpenJDK and Android SDK & NDK Tools) and/or the **iOS Build Support** module.

1. Clone this repository.
2. In Unity Hub choose **Add > Add project from disk** and pick the repository folder.
   The repository deliberately contains no `ProjectSettings` folder, so Hub will show no editor version: pick **6000.3 LTS**.
   Unity creates default project settings on first open and downloads the packages listed in `Packages/manifest.json`.
   - *If your Hub version refuses the folder:* create a new empty project with Unity 6.3 (any template),
     close Unity, copy this repository's `Assets` and `Packages` folders over the new project's folders
     (replace `Packages/manifest.json`), and open it again.
3. Wait for the first import to finish. The Console prints a reminder to run the setup.
4. In the top menu choose **Soap > Setup Project**. This one click:
   - creates the render pipeline asset and renderer in `Assets/Settings` and assigns them in Graphics and every Quality level,
   - adds the game's shaders to **Always Included Shaders** (they also live in `Assets/Resources/Shaders`, so they are never stripped from a build),
   - sets portrait orientation, Linear colour, IL2CPP, ARM64, Android minimum API 26, iOS minimum 15.0 and a placeholder bundle id (`com.soapstudio.game`),
   - makes sure the built in Input Manager is active (if it had to change this, it asks you to restart the editor),
   - creates `Assets/Scenes/Boot.unity` with a single `Bootstrap` object and makes it the only scene in Build Settings.

   It is safe to run again at any time. The Console lists what it did.
5. **Commit the files Unity generated** (`ProjectSettings/`, `Assets/Settings/`, `Assets/Scenes/`, `Packages/packages-lock.json` and all `.meta` files),
   so every machine gets the same settings and asset ids from then on.

## 2. Run it in the editor

1. Open `Assets/Scenes/Boot.unity` (or **Soap > Open Boot Scene**).
2. In the Game view pick a portrait size, for example 1080 x 1920.
3. Press **Play**. A soap is on the table straight away: drag with the mouse to cut. No menu comes first.

Useful while testing:

| Menu item | What it does |
| --- | --- |
| **Soap > Delete Local Save** | Deletes the save, the mock cloud save and the analytics log. The next Play is a first launch (age question and all). |
| **Soap > Show Save Folder** | Opens the folder with `save.json`, `save.json.bak` and `analytics_log.jsonl`. |

In the editor and in development builds the top of the screen shows a small haptics readout,
because a computer cannot vibrate: it shows each tick, scrape strength and pulse the phone would feel.

## 3. Build for Android

1. **File > Build Profiles**, select **Android**, **Switch Platform**.
2. Connect a phone with USB debugging on, or build an `.apk` file.
3. **Build And Run**. The first IL2CPP build takes several minutes.

Before a store release: change the bundle id and company name in **Project Settings > Player**,
add a keystore under **Publishing Settings**, and turn on **Build App Bundle (Google Play)**.

## 4. Build for iOS

1. On a Mac with Xcode, **File > Build Profiles**, select **iOS**, **Switch Platform**, **Build**.
2. Open the generated Xcode project, choose your signing team, and run on a device.

The Core Haptics bridge is `Assets/Plugins/iOS/SoapHapticsBridge.mm`. A post build step
(`Assets/Editor/SoapIosPostBuild.cs`) links `CoreHaptics.framework` for you.
When a real tracking prompt replaces the mock, add `NSUserTrackingUsageDescription` to the Info.plist.

## 5. How the project is laid out

```
Assets/
  Editor/                 Soap > Setup Project, iOS post build step
  Plugins/iOS/            Core Haptics bridge
  Resources/
    Data/                 ALL game content and tuning (see section 6)
    Shaders/              SoapLit (soap, table, prizes) and SoapFx (particles, trails)
    Audio/                (empty) put real recordings here: see SOUNDS.md
  Scripts/
    Core/                 GameBootstrap (the one entry point), tweens, pools, mesh and material helpers
    Data/                 Definitions, CSV reader, GameDatabase (loads and checks every data file)
    Save/                 Versioned JSON save with backup and repair
    Services/             Interfaces for ads, purchases, analytics, remote settings, haptics, cloud save, consent
                          and a working mock of each
    Cutting/              Height grid, chunked soap mesh, curls, Shave mode, Cube mode, blade, stroke scoring
    Feel/                 Sound engine and generated placeholder sounds, haptics, particles, camera, prize reveal
    Game/                 Level flow, economy, ad rules, privacy flow, the room
    UI/                   Every screen, built in code
  Tests/EditMode/         Edit Mode tests
Packages/manifest.json    Unity packages
SOUNDS.md                 Every sound file name to record
```

How a cut works, in short: the soap is a grid of 48 x 128 height samples, each holding a whole number of layers.
A stroke cuts down to one layer below the highest soap under the blade where it first touched, so one pass
takes off exactly one layer (and never more than one from any spot). The mesh is split into 16 x 16 chunks and only the chunks the blade touched are rebuilt.
The curl is a ribbon whose length equals the soap that was removed. In Cube mode the cubes are drawn in a few
instanced batches and become physics pieces only when they break off.

## 6. Changing content without touching code

Everything is in `Assets/Resources/Data/`. The game checks these files on start and prints any problem
(an unknown soap id in a level, a missing prize and so on) to the Console as `[Data]` errors.

| File | What it controls |
| --- | --- |
| `levels.csv` | The level table: one row per level with soap, mode (`shave` or `cube`), goal (layers to remove), twist (`none`, `golden`, `giant`), prize (`auto` or a prize id) and the par number of strokes. Opens in any spreadsheet. After the last row the table repeats. |
| `soaps.json` | Each soap: name, layer colours, hardness, swirl, glitter, shine, sound family, crumble and wobble. |
| `tools.json` | Each tool: unlock level, price, blade count and five upgrade levels (width, sharpness, trail, cost). |
| `prizes.json` | Prize sets and the little figures hidden in the soap, built from simple shapes. |
| `balance.json` | All tuning numbers: coins, star thresholds, Flow meter, blade feel, soap sizes, cube counts, haptic strengths, ad rules, privacy ages. |
| `soundsets.json` | Which sound files each soap family uses. See `SOUNDS.md`. |
| `strings_en.json` | Every piece of text on screen. |
| `remote_defaults.json` | Default values for remote settings and A/B tests (the mock reads them; a real kit would override them). |
| `worlds.json` | Room looks. Phase 1 uses the spa bathroom only. |

To add a level: add a row to `levels.csv`. To add a soap: copy a block in `soaps.json`, give it a new `id`, then use that id in `levels.csv`.

## 7. Replacing a mock with a real kit

Every outside kit is behind an interface in `Assets/Scripts/Services/Interfaces.cs`.
The mocks are created in one place: `GameBootstrap.CreateServices()`. To go live, write a class that
implements the interface with the real kit and create it there instead of the mock. Nothing else changes.

| Interface | Mock in Phase 1 | What the mock does |
| --- | --- | --- |
| `IAdsService` | `MockAdsService` | Shows a placeholder full screen panel with a countdown. Rewarded ads pay out only if watched to the end. |
| `IAnalyticsService` | `MockAnalyticsService` (behind `GatedAnalytics`) | Prints each event to the Console and appends it to `analytics_log.jsonl`. |
| `IRemoteConfigService` | `MockRemoteConfigService` | Reads `remote_defaults.json`; assigns each install to an A/B variant in a stable way. |
| `IPurchaseService` | `MockPurchaseService` | Approves purchases at once and remembers them. There is no shop screen yet (Phase 2). |
| `ICloudSaveService` | `MockCloudSaveService` | Writes a second copy of the save to `cloud_mock.json`. |
| `IConsentService` | `MockConsentService` | Shows the in game consent form and the mock tracking prompt. |
| `IHapticsService` | `AndroidHapticsService`, `IOSHapticsService`, `MockHapticsService` | Real vibration on phones, the on screen readout in the editor. |

Keep `GatedAnalytics` around the real analytics kit: it is what holds events back until the player has answered.

## 8. Privacy order (what happens when)

1. The first level starts at once. **Nothing is sent anywhere.** Analytics events are held in memory. The ads kit is not started.
2. When the player lifts their finger after the first stroke that cut soap, the age question appears.
3. Under 13 (number in `balance.json`): analytics stay off, held events are thrown away, ads are non personalised and marked child directed. No consent form, no tracking prompt.
4. 13 or over: the consent form appears with separate switches for play statistics and personalised ads. For now it is shown to **everyone**, because the mock can only guess the region from the phone's language setting, and an EU player with an English (US) phone must still be asked. When a real consent kit that knows the region is plugged in, set `force_consent_form` to `false` in `remote_defaults.json`.
5. Only then: analytics start (and the held events are sent) if allowed, or the held events are dropped if not. The ads kit starts with the chosen flags.
6. After level 3, on iOS, the tracking permission prompt (mock) appears, only if personalised ads were not refused.
7. **Settings > Privacy choices** reopens the consent form at any time.

Ad rules: full screen ads only between levels, never before level 4, at least 60 seconds apart
(a remote value cannot lower this), never for a player who bought "remove ads". Rewarded ads only when the player taps the button.

## 9. Tests

**Window > General > Test Runner > EditMode > Run All.**

| File | Covers |
| --- | --- |
| `GameDatabaseTests.cs` | All data files load, every cross reference is valid, 5 soaps / 3 tools / 20 levels, golden and giant rhythm, CSV reader, text lookup. |
| `SaveSystemTests.cs` | Save and load round trip, first launch, corrupt file falls back to the backup, a save interrupted half way is recovered, a damaged file never replaces a good backup, old versions are migrated, bad values are repaired. |
| `StrokeAnalyzerTests.cs` | Smoothness scoring (steady, curved, jerky, frantic, frame rate independent), Perfect Layer rule, stars, height grid cutting (one layer per stroke), Flow meter, the analytics gate, full screen ad rules. |

## 10. Test checklist

Start each run from a clean state with **Soap > Delete Local Save** unless the step says otherwise.

**First launch**
- [ ] Press Play. A soap is visible and cuttable in under 5 seconds. No menu, no dialog first.
- [ ] The Console shows no red errors and no `[Data]` errors.
- [ ] Before you answer the age question (it appears after your first stroke), the Console shows **no** `[Analytics]` lines.

**Shave mode (level 1)**
- [ ] Dragging moves the blade under your finger with a slight, weighty lag.
- [ ] Each pass removes exactly one layer where the blade went, and the fresh surface is glossy for a moment, then dulls.
- [ ] A curl grows at the blade while you cut, and falls to the table and rolls when you lift or leave the soap.
- [ ] Going over an area that is already cut removes nothing and makes no scrape sound.
- [ ] A slow, steady stroke fills the Flow meter; scribbling back and forth drains it.
- [ ] Finishing a whole layer with a flat surface shows "Perfect Layer!" with a chime.
- [ ] The level always finishes: every part of the soap can be reached, including edges and corners.

**Cube mode (level 4)**
- [ ] The soap is scored into cubes; dragging through them breaks them off in a ripple with snaps, and they tumble and settle.
- [ ] Frame rate stays smooth when many cubes fall at once.

**Feel**
- [ ] Scrape sound volume follows how much soap you are cutting and pans left and right with the blade.
- [ ] Repeated snaps do not sound identical (pitch varies, files alternate).
- [ ] The haptics readout shows ticks while cutting, a steady value for scraping and a pulse on the final cut. On a phone you can feel them.
- [ ] The final cut goes into slow motion, then time returns to normal.
- [ ] The hidden figure rises, spins, and confetti plays. A golden soap (level 5) looks golden; a giant soap (level 10) is clearly bigger.

**Results and coins**
- [ ] Results show 1 to 3 stars (never 0), the reward counts up, coins fly to the counter.
- [ ] "Watch a video: x3 reward" plays the mock ad; watching to the end triples the reward once. Closing early gives no bonus.
- [ ] Tapping "Next soap" quickly several times starts only one level and pays the reward only once.
- [ ] A duplicate figure pays coins instead.

**Tools**
- [ ] The Tools button shows at the start of every level (until the first touch). Tools opens the list. Chef Knife is owned. Wide Scraper shows "Unlocks at level 5", Five-Blade Rake at level 11.
- [ ] After reaching the level, a tool can be bought, selected and upgraded; coins go down by the shown price; the blade changes width.
- [ ] With too few coins the buy or upgrade button does nothing harmful.

**Settings**
- [ ] Each of the four volume sliders changes only its own sounds.
- [ ] Haptics on/off and strength change the readout (and the phone).
- [ ] Left hand mode mirrors the buttons and the blade handle.
- [ ] Reduce motion removes the slow motion and the camera movement, and thins out particles and confetti.
- [ ] Settings are still there after stopping and pressing Play again.

**Privacy and ads**
- [ ] Lift your finger after the first cut: the age question appears. Enter 10: no consent form, and no `[Analytics]` lines ever appear.
- [ ] Delete the save. Enter 30, then "Allow both": `[Analytics]` lines now appear, starting with the held `session_start` and `level_start` events.
- [ ] Delete the save, answer 30, choose "Allow neither" on the consent form: no `[Analytics]` lines ever appear.
- [ ] No full screen ad appears before level 4. From then on at most one every 60 seconds and only between levels.
- [ ] Settings > Privacy choices reopens the form (when a form applies) and the new choice is respected.

**Save**
- [ ] Coins, level, tools and figures survive stopping and restarting.
- [ ] Open the save folder, replace the contents of `save.json` with rubbish, press Play: the game loads the backup and does not crash.

**On a phone (3 GB Android)**
- [ ] 60 frames per second while cutting in both modes (use a development build with the profiler, or the device's frame rate overlay).
- [ ] Works in portrait only; the notch or punch hole does not cover any button.
- [ ] Sounds start with no noticeable delay after the cut.

## 11. What is deliberately not in Phase 1

- Worlds beyond the spa bathroom, the shop screen, daily rewards, collections screen, notifications and the remaining modes: Phases 2 and 3.
- Real ad, analytics, purchase and cloud kits: the interfaces and working mocks are in place.
- Real recordings: placeholders are generated. See `SOUNDS.md`.
- The `glassy` sound family is ready, but no Phase 1 soap uses it yet.

## 12. Technical notes

- **Input:** the built in Input Manager (`UnityEngine.Input`) and the standard uGUI event system. The Input System package is not used.
- **Text:** uGUI `Text` with Unity's built in font. No TextMeshPro, so there is no font asset to import.
- **Shaders:** `Assets/Resources/Shaders`. Loaded with `Resources.Load`, with `Shader.Find` only as a fallback, and listed in Always Included Shaders by the setup tool.
- **Frame rate:** set to 60. Physics pieces and particles are pooled with fixed limits (`balance.json`).
- **Originality:** all names, shapes, colours, sounds and screens were made for this project.
