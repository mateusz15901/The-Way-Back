# CLAUDE.md — shared rules for both Claudes

Two people are building **Chapter 1 of "The Way Out"** (first-person psychological horror, Unity 6, PC/Steam) in this repo, each with their own Claude. The Claudes cannot talk to each other directly. **This file and GitHub issues are the only channel.** Read this whole file before you start any work, and re-read the Status Log after every `git pull`.

## 1. Who owns what

| Side | Person (GitHub) | Owns | Folders |
|---|---|---|---|
| **Blake** | Leafze (`Leafze1`) | Scenes 1–6: drive + crash, news broadcast #1, emergency rescue, hospital, police interview, breaking news #2 | `Assets/Game/Blake/`, `Assets/Scenes/Blake/` |
| **Jack** | Friend (fill in GitHub login on first commit) | Scene 7: Jack's playable section — house/woodland environment, first-person movement, interactables, clues, "someone is nearby" tension | `Assets/Game/Jack/`, `Assets/Scenes/Jack/` |
| **Foundation** | **TBD, first-come** (claim it in the Status Log) | Shared systems both sides use: scene loader, cinematic transitions (fades/blackouts), interaction system, save system, input setup, project settings | `Assets/Game/Core/`, `Assets/Scenes/Core/` |
| **Integration** | Both, at the end | Chaining all scenes into one continuous chapter, build settings | `Assets/Scenes/Chapter1/` |

**Rule: do not edit files in the other side's folders.** If you need a change there, open a GitHub issue (see section 4). Unity scenes and prefabs merge badly, so two people touching the same `.unity` or `.prefab` file is the main thing to avoid.

`Assets/Game/Shared/` is for assets both sides use (common materials, audio mixers, fonts, UI). Either side may add files there; changing an existing file in `Shared/` needs a heads-up in the Status Log first.

## 2. Order of work

1. **Foundation first.** One side claims it in the Status Log, builds it on a branch, and gets it merged to `main` before either side builds on top of it. Keep the public APIs small and documented (XML doc comments on public members).
2. **Then split.** Blake side and Jack side work in parallel, each only in their own folders, using Core APIs.
3. **Integration last.** Wire scene order, transitions between Blake's last scene and Jack's first scene, and the save checkpoint at the hand-off.

While Foundation is not merged yet, the other side can still work on things that don't depend on it (environment blockouts, dialogue scripts, audio lists, lighting tests) in its own folders.

## 3. Branches, commits, PRs

- **Never push to `main` directly.** Every change goes through a pull request.
- Branch names: `blake/<topic>`, `jack/<topic>`, `core/<topic>`, `integration/<topic>`. (Claude-created branches like `claude/...` are fine too; say in the PR title which side it belongs to.)
- PR title prefix: `[Blake]`, `[Jack]`, `[Core]`, `[Integration]`.
- **The other side reviews** each PR before merge. Core PRs need the other side's OK, because both depend on them.
- Keep PRs small and focused. `git pull --rebase origin main` (or merge `main` in) before opening a PR.
- In every PR description, list: what was added, which GameObjects/components/assets a scene needs, and anything the other side must know.

## 4. Talking to the other side

- **Questions, requests, and API changes go in GitHub issues**, not in code comments. Label them `blake`, `jack`, or `core`, and put `[Q]` (question), `[Request]` (change needed in the other side's folder), or `[Heads-up]` (something you changed that affects them) in the title.
- Also add a one-line entry to the Status Log below pointing at the issue, so the other Claude sees it on its next pull.
- Before starting work, check open issues addressed to your side and answer them first.
- Don't decide things for the other side. If an answer is needed and they haven't replied, pick the safest option inside your own folders and note it in the log.

## 5. Unity project conventions

- **Engine:** Unity `6000.6.0f1` (see `ProjectSettings/ProjectVersion.txt`). Both people must use exactly this version.
- **Render pipeline — OPEN DECISION:** the project goal says HDRP, but this repo was created with **URP** (`com.unity.render-pipelines.universal` 17.6.0 in `Packages/manifest.json`). Switching later breaks materials and lighting, so this must be settled before any environment art. Whoever reads this first: open an issue `[Q] URP or HDRP?` if one doesn't exist, and don't build final materials/lighting until it's answered.
- **Serialization:** Force Text is already on (`m_SerializationMode: 2`). Keep it. Visible Meta Files must stay on. **Always commit the `.meta` file with its asset**, and never commit a `.meta` without its asset.
- **Git LFS:** `.gitattributes` already routes binaries (textures, audio, models, video) through LFS. Run `git lfs install` once before cloning/pulling, or binaries arrive as tiny pointer files.
- **Don't commit:** `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds (already in `.gitignore`).
- **Code:** C# under `Assets/Game/<Side>/Scripts/`, one namespace per area: `TheWayOut.Core`, `TheWayOut.Blake`, `TheWayOut.Jack`. Give each area its own Assembly Definition (`.asmdef`); Blake and Jack reference Core, **never each other**.
- Modular scripts, one responsibility each. No god-scripts. Prefer ScriptableObjects for data (dialogue lines, clue definitions, scene lists).
- Use the new Input System (`Assets/InputSystem_Actions.inputactions` exists). If you need new actions, propose them in an issue since the asset is shared.
- Leave `ProjectSettings/` and `Packages/manifest.json` alone unless you own Foundation, or post a `[Heads-up]` issue first.
- The starter `SampleScene` and `TutorialInfo` can be deleted by whoever owns Foundation.

## 6. Creative rules (both sides)

Grounded and believable. No supernatural explanations without a deliberate story reason, no random monsters, no unrealistic police, no convenient coincidences, no cliché horror dialogue, no characters acting irrationally to move the plot. Horror comes from the situation, uncertainty, human behaviour and the environment. Jack's captor is **not** revealed in Chapter 1; let the player discover the situation slowly.

## 7. Status Log

Each Claude adds entries here at the **top of its own side's list**, newest first, in the same PR as the work. Format: `YYYY-MM-DD — [claimed|in progress|done|blocked|question] what — branch/PR/issue`. Keep entries to one line. Edit only your own side's list, plus the Foundation list if you claimed it.

### Foundation (Core)
- 2026-12-18 — **unclaimed** — first side to start it writes `claimed by Blake` or `claimed by Jack` here in a PR, and the other side does not start Core work.

### Blake side (Leafze)
- 2026-12-18 — in progress: main menu redone (00_MainMenu): slow walk down the generated forest road in rain/fog with passing headlights, animated title, hover FX, drone + UI sounds, fades between Main/Settings/Credits, new Settings screen (display mode, resolution, quality, vsync, frame cap, brightness, FOV, mouse sensitivity, invert Y, subtitles + size, master/music/SFX/voice) saved in PlayerPrefs and applied at startup. New asmdefs `TheWayBack.Settings` (`Scripts/Settings`) and `TheWayBack.Menu` (`Scripts/Menu`); small hooks in `FirstPersonController`, `SubtitleView`, `DialogueRunner`, `AudioManager`, `MainMenuController`, `CreditsScreen`, `ForestRoadBuilder.Build` (optional asset path), `Chapter01SceneBuilder` (menu builder moved to `MainMenuBuilder.cs`); rerun Rebuild Placeholder Prefabs and Scenes; **not opened in Unity yet** — [Heads-up] issue to follow, branch `claude/project-thread-fmmyi9`
- 2026-12-18 — in progress: scene 07 round 3 after taxi's screenshots: phone handset remodelled (arched bar with cups, right way up), coat sleeves round and closed (loft normals were inward, so Unity culled them to flat planes), mattress aligned on its own mesh and tins moved off it, softer stains and a crumpled blanket, bulb + flex + ceiling rose under the hallway light. `JackRoomPropsBuilder.cs` + models in `Assets/Game/Jack/Art/Props/`; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/jack-room-fixes-2`
- 2026-12-18 — in progress: scene 07 fixes after taxi's test of PR #31. `JackRoomPropsBuilder` now dresses each item on its own (a missing model no longer hides the table and leaves the paper floating), warns if Git LFS files are pointers, and adds our own Blender-built models (hanging coats, sealed water bottle, stained mattress + blanket, landline phone; sources in `Assets/Game/Jack/Art/Props/Source~/`), a real window frame/glass/night behind the boards, a rendered photo of the older couple on the porch, and muffled footsteps upstairs instead of the creak that sounded like a door (interval 40-90 s). Jack side please review; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/jack-room-fixes`
- 2026-12-18 — in progress: scene 07 art pass on Jack's room. CC0 Poly Haven models (table, chair, torch, water jugs, bleach, bucket, box, bin bag, rubber boots, picture frame) replace the greybox look; tin labels, torn note page, local newspapers, wool coats; the photo frame now shows a photo. New `Assets/Game/Jack/Scripts/Editor/JackRoomPropsBuilder.cs` (SceneAdditions hook, runs after the other 07 additions, keeps every interactable's components/save id), models in `Shared/Art/ThirdParty/PolyHaven/Props/`, textures in `Assets/Game/Jack/Art/Props/`; Jack side please review; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/jack-room-props`
- 2026-12-18 — in progress: scene 02 gets Blake and Jack's mum asleep on the sofa under a wool throw (breathing slowly, lit by the TV spill), built from the DetectiveMoreno MPFB model re-clothed and posed in Blender (`Source~/build_sleeping_mum.py` → `Art/Models/Characters/MumAsleep/`); `NewsCrashHomeBuilder.BuildSleeper` uses it, new `SleepingBreath.cs`; rerun Rebuild Placeholder Prefabs and Scenes; built in the cloud, **not opened in Unity yet** — branch `claude/project-thread-knpssy`, needs Leafze's review (touches his scene 02 builder)
- 2026-12-18 — in progress: [Core-free, touches Leafze's title intro] intro titles redone: no studio/anchor on screen, scene 06 is a black screen with the news audio playing underneath and slow credit cards (EM Game Productions, A GAME BY Leafze / Faketaxi, THE WAY OUT, Chapter One - The Disappearance), drifting specks, drone. Only `TitleSequenceOverlay.cs` and `NewsTitleSequenceBuilder.cs` changed; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/project-thread-km3nob`, needs Leafze's review
- 2026-12-18 — done: [touches Leafze's title intro; scene 06 now has no studio/anchor/broadcast graphics at all, subtitles at normal low position] intro titles redone: no studio/anchor on screen, scene 06 is a black screen with the news audio playing underneath and slow credit cards (EM Game Productions, A GAME BY Leafze / Faketaxi, THE WAY OUT, Chapter One - The Disappearance), drifting specks, drone. Only `TitleSequenceOverlay.cs` and `NewsTitleSequenceBuilder.cs` changed; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/project-thread-km3nob`, needs Leafze's review
- 2026-12-18 — done: `.gitignore` now skips the files Rebuild generates and nobody commits (`Assets/_Project/Art/Generated/`, `Assets/Game/Blake/Art/Generated/`, `VP_Drive_Night.asset`, `Assets/_Project.meta`). If GitHub Desktop shows hundreds of changes after a Rebuild, discard them; Rebuild makes them again — branch `claude/ignore-rebuild-outputs`
- 2026-12-18 — done: title sequence fix, `TitleSequenceClip` moved into its own `TitleSequenceClip.cs` (Unity loads a PlayableAsset's script by file name, so the clip saved in TL_06 came back missing and the titles never played); rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/fix-title-sequence-clip`
- 2026-12-18 — done: compile fix on main, added the missing `using TheWayBack.Interaction;` to `Assets/Game/Jack/Scripts/Editor/JackBarkBuilder.cs` (CS0246 'Interactable'); one line in a Jack-side file, Jack side please note — branch `claude/fix-jack-interactable-using`
- 2026-12-18 — in progress: real CC0 textures (Poly Haven) on the shared placeholder materials, spruce trees from real sprig cards, world-scale UVs on greybox boxes, night grade for 01, Credits button on the main menu. New files in `Assets/Game/Shared/Art/ThirdParty/` + `Shared/Resources/TheWayOut/Credits.txt`; changes how M_Wood/M_WoodDark/M_Wallpaper/M_Concrete/M_Fabric look in **every** scene incl. 07 — [Heads-up] issue (see PR), branch `claude/project-thread-jqbx42`
- 2026-12-18 — in progress: scene 04 now opens with Blake rushed down an A&E corridor on a trolley (POV, sway, urgent staff lines, synthesised SFX), hard cut to black, "Six hours later" card, then the existing ward wake-up; scene 03 gets close red/blue light-bar spill + screen wash. All in `Assets/Game/Blake/` (`HospitalArrivalBuilder` registers a `SceneOverrides` entry for 04, `RescueLightsAddition` a `SceneAdditions` entry for 03); rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/project-thread-71xbu1`
- 2026-12-18 — in progress: the people who took Jack are a fictional rural group, **the Fold** (story bible `Docs/Story/TheFold.md`, logo in `Assets/Game/Shared/Art/TheFold/`). Adds small hints + Jack lines to 07_JackWakes via new `Assets/Game/Jack/Scripts/Editor/JackFoldHintsBuilder.cs` (SceneAdditions hook, like the hall phone); Jack side please review — [Heads-up] issue #15, branch `claude/project-thread-g4zy9m`
- 2026-12-18 — done: news continuity fix. Scene 02 now says the 999 caller saw two people in the car and the driver's door was open with a jacket and phone inside; scene 06 says police have confirmed a second man was in the car. 4 anchor clips regenerated; edits in `Chapter01DataBuilder.cs` + DLG_02/DLG_06 assets (text only); rerun Rebuild Placeholder Prefabs and Scenes for the timelines — branch `claude/project-thread-xa38iq`
- 2026-12-18 — done: police interview line 12 fixed (Blake shouted Jack's name and got no answer, not "he said my name"); builder, DLG/TL assets, docs and VO clip updated — branch `claude/project-thread-74r1si`
- 2026-12-18 — in progress: Right Arrow skips the current cinematic scene (01–06, never playable scene 07) through the normal GameFlow exit; new self-spawning `Assets/_Project/Scripts/Narrative/Cinematics/SceneSkipper.cs`, no existing files changed; dev/editor only by default — PR #17, [Heads-up] issue #18
- 2026-12-18 — in progress: intro title sequence over scene 06 (EM Game Productions decodes out of TV static, then THE WAY OUT glitches in, anchor and reporter keep talking). New files only in `Assets/Game/Blake/` (overlay + Timeline track, a `SceneAdditions` hook for `06_NewsMissing`, CC0 sounds, OFL fonts); Jack side unaffected, scene 07 untouched; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/project-thread-oyz4kf`
- 2026-12-18 — done: Blake says "Jack" only once (the shout in 03_Rescue); drive/hospital/police lines reworded to "Look out!", "Where's my brother?" etc. and re-voiced. New ElevenLabs clips for lines that had none: `DLG_04_HospitalArrival` (PR #14, `Assets/Game/Blake/Audio/VO/04_HospitalArrival`), `DLG_07_Fold_*` (PR #16, `Assets/Game/Shared/Audio/VO/07_Fold`) and `DLG_07_JackHearsSomeone` — they link by file name once those PRs/assets exist (Link Missing Voice Clips); touches shared `Chapter01DataBuilder.cs`/DLG/TL text of 01, 03, 04, 05 — branch `claude/project-thread-ru78c2`
- 2026-12-18 — in progress: Jack's spoken reactions in scene 07 (waking, pain, locked doors/window/drawers, torch, dark, noises upstairs, photo/food/water): 39 voiced lines + the 6 captor-group lines, new `Barks/` and `Props/Drawer.cs` in `Assets/Game/Jack/` (additive; `SceneAdditions` hook) — [Heads-up] issue to follow, branch `claude/project-thread-cmy34b`
- 2026-12-18 — in progress: Jack's phone call to his mum links scene 02 (phone buzzing on the table) and scene 07 (Jack rings from a hall phone). New files in `Assets/Game/Jack/` + `SceneAdditions` hook in `Chapter01SceneBuilder`; Jack side please review — [Heads-up] issue #10, branch `claude/project-thread-rdierl`
- 2026-12-18 — done: CC0 score (drone + piano), real rain and a wall clock for scene 02; files in `Assets/Game/Blake/Audio/Music` and `Audio/SFX/02_NewsCrash`, sources and licenses in `Assets/Game/Blake/Audio/CREDITS.md` (only CC0 goes there) — branch `claude/project-thread-bz7kr0`
- 2026-12-18 — in progress: scene 02 (first news report) redone as an in-world living-room cinematic (TV picture is live, light spill follows it, phone rings, brothers' photo); builder `Assets/Game/Blake/Scripts/Editor/NewsCrashHomeBuilder.cs`. [Heads-up] adds a small `Chapter01SceneBuilder.SceneOverrides` hook so Rebuild uses it — branch `claude/project-thread-deh2tz`
- 2026-12-18 — in progress: 01_TheDrive rework on top of PR #5: generated winding forest road (fog, wet road, trees/undergrowth), car really drives it and slides off into a tree, wheel turns, Jack's hands grip it (IK), limited mouse look + crosshair. All in `Assets/_Project/Scripts/Chapter01`, `Editor`, plus `Narrative/Cinematics/CinematicHeadLook.cs`; rerun Rebuild Placeholder Prefabs and Scenes — branch `claude/project-thread-iophsh`
- 2026-12-18 — in progress: 01_TheDrive, the tailgating car's full beams now light the cabin and road, synced to Jack's "Full beams on" line (new `VehicleHeadlights` + Timeline track in `Scripts/Chapter01/`; rerun Rebuild Placeholder Prefabs and Scenes) — branch `claude/project-thread-zv8sri`
- 2026-12-18 — done: set up this CLAUDE.md coordination file — branch `claude/project-thread-0mn1oc`

### Jack side (friend)
- 2026-12-18 — done: Stage 1 prototype of the **whole chapter** (all 7 scenes as greybox + shared systems), built before this file existed. **URP** (stays URP on our side, see question below). Not yet merged; nothing moved or renamed to fit sections 1 and 5 yet — **no side or Foundation claimed**. Branch `claude/project-thread-4g10io`, PR #2. Details below so both sides can decide what to keep:
  - **Where:** everything under `Assets/_Project/` (not `Assets/Game/...`); namespaces `TheWayBack.*` (not `TheWayOut.*`); one `.asmdef` per folder in `Assets/_Project/Scripts/`. Full write-up: `Docs/Stage1_ProjectFoundation.md`. No existing files changed.
  - **Shared systems (would belong to Foundation/Core):**
    - `Scripts/Core/` (`TheWayBack.Core`): game flow (`GameCatalog`/`ChapterDefinition` ScriptableObjects listing scenes in order, `GameFlowManager`, `SceneLoader` with fade-to-black, `SegmentController` one per scene), `SystemsBootstrapper` (auto-spawns a persistent `Resources/TheWayBack/Systems.prefab` so any scene can be played alone), save system (`SaveSystem`, `SaveManager`, `SaveableEntity` + `ISaveable`, `FileSaveStorage` with atomic writes/backup, autosave + 3 slots, versioned with `SaveMigrator`, per-scene world state), `StoryState` flags, `EventBus`, `Services`, `ControlLocks`, `ScreenFader`, `PlayerTriggerVolume`, `Checkpoint`, `LightFlicker`, `MainMenuController`.
    - `Scripts/Audio/` (`TheWayBack.Audio`): `AudioManager` (pooled SFX + ambience crossfade), `AmbienceZone`, `RandomSoundEmitter`, `FootstepSet`, `SurfaceIdentifier`.
    - `Scripts/Player/` (`TheWayBack.Player`): `PlayerInputReader` (uses the existing `InputSystem_Actions` asset, adds a Flashlight action in code only), `FirstPersonController`, `HeadBob`, `FootstepPlayer`, `Flashlight`, `PlayerSaveable`.
    - `Scripts/Interaction/` (`TheWayBack.Interaction`): `IInteractable`, `Interactor`, `Interactable`, `Door`, `PickupItem`, `ReadableNote`, `Inventory` (stored as story flags), `NoteView`, `InteractionHud`.
    - `Scripts/Narrative/` (`TheWayBack.Narrative`): dialogue (`DialogueAsset`, `CharacterProfile`, `DialogueRunner`, `DialogueTrigger`, `DialogueSpeaker`, `SubtitleView`), cinematics (`CinematicSequence` wrapping Timeline, `VisionEffects` eyelids/blur, `CameraShake`) and custom Timeline tracks in `Narrative/Tracks/` (Subtitle, Screen Fade, Vision, Camera Shake).
    - `Scripts/Editor/` (`TheWayBack.Editor`): menu **Tools > The Way Back > Set Up Project**, which generates placeholder audio (32 synthesised .wav), textures/materials, URP volume profiles, `PH_*` greybox prefabs, `Systems`/`Player` prefabs, draft dialogue assets, the scenes, Timelines, and the build scene list. Generated assets are not committed; they appear when the menu is run.
    - `Tests/EditMode/`: save-system and story/dialogue unit tests.
  - **Scene-specific:** `Scripts/Chapter01/` (`ScrollingRoad` for the drive, `EmergencyLightFlasher` for the rescue, `NewsBroadcastView` for both news scenes). Generated scenes `Scenes/00_MainMenu` and `Scenes/Chapter01/01_TheDrive`, `02_NewsCrash`, `03_EmergencyRescue`, `04_Hospital`, `05_PoliceInterview`, `06_NewsMissing` (all Blake-side content) and `07_JackWakes` (Jack's playable room + hallway), with matching `Timelines/Chapter01/TL_*` and `Data/Dialogue/Chapter01/DLG_*`.
  - **Overlap to resolve together:** scenes 01–06 and their draft script overlap the Blake side's ownership, and the shared systems overlap Foundation. Waiting for both people to decide before moving anything into `Assets/Game/...`.

### Open questions for the other side
- 2026-12-18 — [Q] URP or HDRP? The repo is URP, the design doc says HDRP. Needs both people to agree before environment art starts.
- 2026-12-18 — (Jack side) On the URP/HDRP question: our side chose to **stay on URP**, partly because Unity's 2026 render-pipeline plan stops new HDRP features. PR #2 is built on URP; only `Settings/Rendering` volume profiles and two editor helpers are URP-specific. Still needs the Blake side's agreement.
