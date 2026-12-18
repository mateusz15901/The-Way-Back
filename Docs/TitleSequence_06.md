# Intro title sequence (scene 06, second news report)

Plays over `06_NewsMissing` while the anchor and reporter keep talking. Blake side only; scene 07 is untouched.

## What you see and hear
1. **Studio card** (starts about 2.6 s into the first line): the picture loses signal, channel-change blips, static swells, a scan-line roll crosses the screen, then **EM GAME PRODUCTIONS** decodes letter by letter out of the noise (typewriter font), a thin rule draws under it, a soft sub thud lands. It scrambles back into static and clears.
2. **Game title** (as the reporter starts): white flash, static burst, riser into a low impact, **THE WAY OUT** lands with red/cyan glitch splitting that settles, slow push-in, then `CHAPTER ONE - THE DISAPPEARANCE` types itself underneath. It glitches out before the existing fade to black into scene 07.
3. A low drone sits under both cards. Every title sound is quiet and the voice track is untouched.

Times come from `DLG_06_NewsMissing`, so they follow the lines if the dialogue changes. The scene's own timing and ending are not changed.

## How it is built
| Piece | Where |
|---|---|
| Overlay (pure function of time, UI only, no shaders) | `Assets/Game/Blake/Scripts/Cinematics/TitleSequenceOverlay.cs` |
| Timeline track and clip | `.../Cinematics/TitleSequenceTrack.cs` |
| Builder (hooks into `Chapter01SceneBuilder.SceneAdditions["06_NewsMissing"]`, adds a canvas and tracks to `TL_06_NewsMissing`) | `Assets/Game/Blake/Scripts/Editor/NewsTitleSequenceBuilder.cs` |
| CC0 sounds (credited in `Audio/CREDITS.md`) | `Assets/Game/Blake/Audio/SFX/06_NewsMissing/`, `Audio/Music/MUS_TitleDrone_glueIsobar_CC0.ogg` |
| Fonts (OFL, not CC0) | `Assets/Game/Blake/Fonts/` |

## View it in Unity
1. `git lfs install`, pull this branch, let Unity import.
2. **Tools > The Way Back > Rebuild Placeholder Prefabs and Scenes** (rebuilds all Chapter 1 scenes, including the new title tracks in scene 06).
3. Open `Assets/_Project/Scenes/Chapter01/06_NewsMissing.unity`, press Play (or open Window > Sequencing > Timeline, select `[Cinematic]`, and scrub: tracks "Title Overlay" and "Title ..." audio show the cues).
4. Tune: cue times are fields on the `Title Sequence` canvas object (`studioStart`, `studioEnd`, `titleStart`, `titleEnd`); title sound levels are the clip volumes on the "Title ..." audio tracks.
