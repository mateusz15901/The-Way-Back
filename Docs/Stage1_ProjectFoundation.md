# The Way Back: Stage 1, Project Foundation

This stage sets up the project structure, the core systems and a placeholder (greybox) version of all of Chapter 1, so the chapter can be played from the main menu to the end of Jack's first room today. Every later stage replaces placeholders inside this structure rather than rebuilding it.

- **Engine:** Unity 6 (6000.6), **URP**. Everything outside `Settings/Rendering` is pipeline-neutral.
- **Input:** Input System, using the project-wide `Assets/InputSystem_Actions.inputactions` (the template's "Player" map).
- **Nothing existing was changed.** The template `SampleScene`, `Settings/` and `TutorialInfo/` are untouched. Setup adds new scenes to the build list and keeps `SampleScene` there, disabled.

---

## 1. Getting started (first time)

1. Pull the branch and open the project in Unity 6.6. Let it import and compile.
2. Run **Tools > The Way Back > Set Up Project (create missing)**. It takes under a minute and generates:
   - placeholder audio (`Audio/Placeholder/*.wav`, 32 synthesised sounds)
   - placeholder textures and materials (`Art/Placeholder/`)
   - post-processing profiles (`Settings/Rendering/`)
   - characters, draft dialogue, footstep sets, the chapter definition and game catalog (`Data/`)
   - the `Systems` and `Player` prefabs plus greybox prop prefabs (`Prefabs/`, `Resources/`)
   - the 8 scenes of Chapter 1 with their Timelines (`Scenes/`, `Timelines/`)
   - the build scene list
3. Press **Play** in `Scenes/00_MainMenu`, then **New Game**. Or open any scene in `Scenes/Chapter01/` and press Play to test it on its own.
4. **Commit the generated files** (including every `.meta` file Unity creates). After that the generator is only needed for new placeholder content.

Re-running "Set Up Project" never overwrites existing files, so it's safe once you've started replacing placeholders. "Rebuild Placeholder Prefabs and Scenes" deliberately overwrites the scenes, prefabs and timelines (it asks first).

**Controls (placeholder bindings from the template):** WASD/left stick move, mouse/right stick look, Shift sprint, C/B-button crouch, E/Y-button interact, F/D-pad-up torch. Hold Space (or Start) for one second to skip a cinematic.

---

## 2. Folder layout

```
Assets/_Project/
  Art/Placeholder/        generated textures + materials (swap for real ones, keep names or reassign)
  Audio/Placeholder/      generated .wav files (replace in place, same file name)
  Data/
    Chapters/             GameCatalog, Chapter01_TheDisappearance
    Characters/           Character_* profiles (name + subtitle colour)
    Dialogue/Chapter01/   DLG_* draft script, one asset per scene
    Audio/                Footsteps_* sets
  Prefabs/
    Player/Player.prefab
    Placeholder/PH_*      greybox props and people. Replace the contents with real models.
  Resources/TheWayBack/Systems.prefab   persistent systems, spawned automatically
  Scenes/00_MainMenu, Scenes/Chapter01/01..07
  Scripts/                one folder per assembly (below)
  Settings/Rendering/     URP Volume profiles
  Tests/EditMode/         save + story + dialogue unit tests
  Timelines/Chapter01/    TL_* cinematics
Docs/                     this document
```

## 3. Assemblies (code modules)

Each folder under `Scripts/` is its own assembly definition, so modules can only depend on what they declare, and compile times stay short as the project grows.

| Assembly | Depends on | Contents |
|---|---|---|
| `TheWayBack.Core` | UGUI | Services, EventBus, ControlLocks, game flow (chapters/segments/scene loading), save system, story flags, ScreenFader, trigger volumes, checkpoints, LightFlicker, main menu |
| `TheWayBack.Audio` | Core | AudioManager (pooled SFX + crossfading ambience), AmbienceZone, RandomSoundEmitter, FootstepSet, SurfaceIdentifier |
| `TheWayBack.Player` | Core, Audio, Input System | PlayerInputReader, FirstPersonController, HeadBob, FootstepPlayer, Flashlight, PlayerSaveable |
| `TheWayBack.Interaction` | Core, Audio, Player, Input System, UGUI | IInteractable, Interactor, Interactable, Door, PickupItem, ReadableNote, Inventory, NoteView, InteractionHud |
| `TheWayBack.Narrative` | Core, Audio, Input System, Timeline, RP Core, UGUI | Dialogue (assets, runner, speakers, subtitles), CinematicSequence, VisionEffects, CameraShake, custom Timeline tracks |
| `TheWayBack.Chapter01` | Core, Audio, Narrative, UGUI | Chapter-specific pieces: ScrollingRoad, EmergencyLightFlasher, NewsBroadcastView |
| `TheWayBack.Editor` | everything (Editor only) | The setup tool, placeholder generators, scene/prefab/timeline builders |
| `TheWayBack.Tests.EditMode` | Core, Narrative | Unit tests (Window > General > Test Runner) |

Future chapters get their own `TheWayBack.ChapterNN` assembly next to `Chapter01`.

## 4. How the systems fit together

### Game flow
- **GameCatalog** (asset) lists chapters in order. **ChapterDefinition** (asset) lists a chapter's *segments*, one per scene, with fade timings and whether the player has control.
- **GameFlowManager** (on Systems) knows the current chapter/segment. Scenes never load each other: when a segment is over, something calls **SegmentController.Complete()** and the flow manager loads the next one. After the last segment of the last chapter it returns to the main menu.
- **SceneLoader** fades to black, loads the scene, restores saved state while the screen is black, raises `SegmentStarted`, then fades in. A segment can set *Hold Black On Start* to fade in itself (eyes opening).
- **SystemsBootstrapper** spawns the `Systems` prefab before any scene loads. That's why every scene can be played on its own.

### Saving (built for future chapters)
- **SaveableEntity** gives an object a stable id; any component on it implementing **ISaveable** (`CaptureState`/`RestoreState` as JSON) is saved. Doors, pickups, triggers, checkpoints, the player and the torch already do this.
- **World state** is remembered per scene (`scene/id`), so a location revisited in a later chapter is the way the player left it.
- **StoryState** holds global flags/counters (`ch01.jack_read_list`). Inventory items are flags too (`item.flashlight`).
- **SaveSystem** (pure C#) handles slots: slot 0 = autosave, 1-3 manual. Files are JSON in `persistentDataPath/Saves`, written atomically with a `.bak` copy. `SaveData.version` + **SaveMigrator** upgrade old saves when the format changes.
- Autosave happens when a segment starts and at **Checkpoint** volumes. Storage is behind `ISaveStorage`, so Steam Cloud can be added without touching gameplay.

### Player and interaction
- **ControlLocks** is a reference-counted "player can't move" state. Cinematics, notes, dialogue and loading each take their own lock.
- **Interactor** (on the player camera) sphere-casts for **IInteractable**s, raises focus events for the HUD, and calls `Interact` on E. **Interactable** is the general version (prompt, flag, hint, UnityEvent); **Door**, **PickupItem** and **ReadableNote** extend it.

### Dialogue and cinematics
- **DialogueAsset** = list of lines (speaker, text, optional voice clip, timing). Without a voice clip the on-screen time is estimated from the text, so scenes can be timed before recording.
- Outside cinematics, **DialogueRunner**/**DialogueTrigger** play lines, positional if the speaker has a **DialogueSpeaker** in the scene.
- Cinematics are **Timeline**s driven by **CinematicSequence** (locks control, hold-to-skip, completes the segment at the end). Custom tracks:
  - **Subtitle Track**: subtitle clips (speaker profile + text)
  - **Screen Fade Track**: fade the global black overlay
  - **Vision Track**: eyelids, blur (Depth of Field volume) and vignette, with "flutter" for drifting consciousness
  - **Camera Shake Track**: impacts and road vibration
  - Timeline's own Audio, Animation, Activation and Signal tracks work alongside these.

---

## 5. Required GameObjects, components and assets

### Persistent: `Resources/TheWayBack/Systems.prefab` (spawned automatically, never place it in a scene)
| GameObject | Components | Notes |
|---|---|---|
| `GameFlow` | GameFlowManager (→ GameCatalog), SceneLoader, SaveManager | |
| `Audio` | AudioManager | Assign AudioMixer groups once a mixer exists |
| `Dialogue` | AudioSource (2D), DialogueRunner | |
| `Vision Blur Volume` | Volume (global, priority 100, weight 0) → `VP_VisionBlur` | Weight driven by VisionEffects |
| `UI` | Canvas (overlay, order 100), CanvasScaler | Children in draw order: |
| └ `HUD` | CanvasGroup, InteractionHud | Dot, Prompt, Hint |
| └ `Vision` | VisionEffects | Vignette (RawImage), UpperLid, LowerLid |
| └ `Note` | CanvasGroup, NoteView | Paper, Title, Body |
| └ `Fader` | Image (black), CanvasGroup, ScreenFader | |
| └ `Subtitles` | CanvasGroup, Text, SubtitleView | Drawn above the fader so voices in the dark are subtitled |

### Every chapter scene
| GameObject | Components | Notes |
|---|---|---|
| `[Segment]` | SegmentController | Exactly one per scene. Its child `Global Volume (grade)` holds the shared colour grade |
| A camera | Camera (tag MainCamera), AudioListener, CameraShake, URP post-processing on | Cinematic scenes use `Cinematic Camera`; playable scenes use the Player's camera |
| `Ambience` | AmbienceZone (Apply On Start) | Base ambience bed |

### Cinematic scenes (01-06)
| GameObject | Components |
|---|---|
| `[Cinematic]` | PlayableDirector (Play On Awake off, Wrap Mode None, `TL_*` asset), CinematicSequence (Start Mode: On Segment Start, Complete Segment On Finish) |

### Playable scenes (07 onward)
| GameObject | Components | Notes |
|---|---|---|
| `Player` (prefab) | CharacterController, PlayerInputReader, FirstPersonController, FootstepPlayer, PlayerSaveable, SaveableEntity; tag **Player** | |
| └ `CameraPivot/CameraBob` | HeadBob | |
| └ `.../Main Camera` | Camera, AudioListener, CameraShake, Interactor | |
| └ `.../Flashlight` | Flashlight, SaveableEntity; child Spot Light | Needs `item.flashlight` |
| Floors | Collider + SurfaceIdentifier (→ FootstepSet) | Picks the footstep sounds |
| Doors (`PH_Door`) | Door, SaveableEntity; collider on Panel | Hinge child is what rotates |
| Pickups / notes / examinables | Collider + PickupItem / ReadableNote / Interactable (+ SaveableEntity if their state matters) | |
| Checkpoints / triggers | Trigger collider + Checkpoint / PlayerTriggerVolume (+ SaveableEntity) | |
| Atmosphere | RandomSoundEmitter, LightFlicker, AmbienceZone triggers | |

### Data assets
- `GameCatalog` → `Chapter01_TheDisappearance` (7 segments: drive, news_crash, rescue, hospital, police, news_missing, jack_wakes)
- `Character_*` (Blake, Jack, paramedics, radio, nurse, doctor, DS Hale, DC Moreno, anchor, reporter)
- `DLG_01`...`DLG_07` draft script
- `Footsteps_Concrete/Wood/Lino`
- `VP_Global_Grounded` (ACES, slight desaturation, grain, vignette, gentle bloom), `VP_VisionBlur` (Gaussian Depth of Field)

---

## 6. What's in each placeholder scene

| Scene | What happens now |
|---|---|
| 00_MainMenu | New Game / Continue (enabled when a save exists) / Quit |
| 01_TheDrive | Night, rain, fog. The car drives a generated winding forest road (`RoadPath` + `CarOnRoad`, driven by the **Car Route** Timeline track). Jack's hands grip the wheel (`SteeringWheelGrip`), the wheel turns with the bends (`SteeringWheel`). Player can look round a little (`CinematicHeadLook`), centre dot always shown. The tailgater's lights come up behind; on standing water at a left-hander the car slides, Jack counter-steers, and it runs off the right into a tree; cut to black, ringing |
| 02_NewsCrash | Studio with anchor, channel bug, lower third, ticker. News sting + bulletin |
| 03_EmergencyRescue | Black, heartbeat; eyes struggle open on the road; blurred paramedics, ambulance lights, rain; passes out; radio: "one casualty at the scene" |
| 04_Hospital | Eyes open in a ward bed; nurse and doctor; Blake asks for Jack; monitor beeping, a flickering tube |
| 05_PoliceInterview | Interview room, DS Hale and DC Moreno, the four required questions |
| 06_NewsMissing | Updated bulletin: Jack missing, appeal for dashcam footage |
| 07_JackWakes | **Playable.** Jack wakes in a boarded-up back bedroom. A torch, a water bottle someone left, a torn shopping list. Hallway, locked doors, noises upstairs. Reaching the front door ends the slice |

The dialogue is a **first draft** for timing and tone. Edit the `DLG_*` assets freely. The generated timelines are a timing draft too; after editing a DLG asset, either adjust the Timeline by hand or rebuild that scene.

### 01_TheDrive environment (generated)
- `ForestRoadBuilder` (editor) lays out the road (seeded, `ForestSeed` in `Chapter01SceneBuilder`) so the crash bend lands where the car is when the dialogue ends. Road/verge/ground are chunk meshes; trees, ferns, grass, bushes, rocks and logs are ~20 template meshes drawn with GPU instancing by `InstancedScatter` (one component on `Environment/Forest Road/Forest`). All generated meshes live in `Art/Generated/01_TheDrive/ForestRoad.asset`, rebuilt with the scene.
- Tuning: drive speed, slide timing and the slide curves are constants/curves at the top of `BuildDrive` / `BuildSlideClip`; grip angle, finger curl and lean are on the `SteeringWheelGrip` component; look range on `CinematicHeadLook`.
- `ScrollingRoad` is no longer used by the drive.

## 7. Replacing placeholders

- **Models:** open a `PH_*` prefab, delete the primitives, drop the real model in. Every scene instance updates. For people, keep a `Head` child where voice audio should come from.
- **Audio:** replace a `.wav` in `Audio/Placeholder/` with a file of the same name (or reassign the reference). Move finished audio to `Audio/SFX`, `Audio/Ambience`, `Audio/Dialogue`.
- **Voice:** set `voiceClip` on dialogue lines. DialogueRunner uses it automatically; for Timelines put the clip on an Audio track.
- **UI:** placeholder UI uses legacy `Text` so it works without importing TextMeshPro resources. Swap to TMP during the UI pass; the view scripts are the only things that touch the text components.

## 8. Conventions

- Story flags: `ch01.subject_fact`, lower case. Items: `item.<id>`.
- Never rename a `chapterId`, `segmentId` or SaveableEntity id after release: saves refer to them.
- Duplicating objects that have a SaveableEntity? Run **Tools > The Way Back > Fix Duplicate Save IDs In Open Scenes**.
- One `SegmentController` per scene. Finish a segment through it, never by loading scenes directly.

## 9. Not in Stage 1 (planned for later stages)

- Real art, animation, voice and mocap; the hospital gurney ride through corridors (stage 5); TV/online news montage (stage 7).
- Pause menu, settings (sensitivity, subtitles, head-bob intensity), save/load menu UI.
- Steam integration (achievements, cloud saves through a new `ISaveStorage`).
- AudioMixer setup and occlusion; localisation of subtitles.
