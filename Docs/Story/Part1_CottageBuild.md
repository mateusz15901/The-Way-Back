# Part 1 (the cottage): build status (first pass, not yet opened in Unity)

Plan: `Chapter1_JackGameplayPlan.md` and `JackCampaign.md` (in PR #32).

Built as greybox by `Assets/Game/Jack/Scripts/Editor/JackCottageBuilder.cs` (runs on "Rebuild Placeholder Prefabs and Scenes", or "Tools > The Way Back > Chapter 1 > Build Cottage (Part 1)") with runtime scripts in `Assets/Game/Jack/Scripts/Cottage/`.

| Beat | In the build |
|---|---|
| 1a room, 1b hall + phone | existing (bedroom, hallway, barks, Fold hints, hall phone) |
| 1c check + hinge puzzle | `CottageDirector` locks the bedroom door ~30 s after the second call is cut short (or walks Jack back if he is out); spoon (kitchen) frees the stuck drawer, screwdriver inside, three `HingePin`s lift the door off |
| 1d ground floor + cellar | lounge (photo wall, pension book), kitchen (spoon, boarded window gap), back porch (bolted door), cellar room behind the kitchen (fuse box `PowerSwitch`, coal chute hatch, Ellis letter); house lights stay off until the fuse box is thrown |
| radio | on a shelf at the foot of the stairs; available after the call; gives the "seven, before it's light" deadline |
| 1e upstairs | stairwell, upstairs room, `StealthWatcher` (reading / drinking / listening), three `CreakBoard`s, house keys on a hook; three noticed noises walk Jack back to the hallway |
| 1f yard | front door opens with the keys, `YardArrival` drives headlights up the track, torches sweep three times, woodshed hides Jack, bolt cutters in the shed, treeline trigger ends the segment |

Differences from the plan: the cellar is a half-sunk room behind the kitchen (no stairs down); the watcher does not react to the torch; there is no fail state for the radio deadline (only timed hints); the gate key in the coat pocket and the Chapter 1 forest (Part 2) are not built yet; new Jack lines are subtitles/hints only (no voice yet).
