# Chapter 1, scene 07: gameplay plan for Jack's section

This is **Part 1 of 9** (now 75 min, expanded in `JackCampaign.md` with a cellar, a yard stretch and the upstairs stealth; Part 2 is the forest) of `JackCampaign.md`. Derived from `Plot.md` section 8. **Plan only, nothing here is built.** "Exists" means already in the repo (see `JackBarks_Scene07.md`, `TheFold.md`, `JackPhoneCallBuilder.cs`, `JackFoldHintsBuilder.cs`, `Chapter01SceneBuilder.BuildJack`).
Target play time: 25 to 35 minutes. In-game clock 05:50 to about 07:25. The player is never killed and never sees a face. The threat is being heard, being found out of the room, and running out of time.

## 1. Locations

| Area | Status | Purpose |
|---|---|---|
| Back bedroom (3.6 x 4.2 m) | exists | Wake-up, first clues, locked in once, hinge puzzle |
| Hallway (1.6 x 8 m) | exists | Hub: phone, coats/rules/ledger, front and side doors |
| Lounge | new | Old-couple furniture under dust sheets, dead TV, photo wall; quiet exploring, a creaking floor |
| Kitchen | new | Tins, spoon, small boarded window with one gap to look out |
| Back porch / utility | new | Bolted back door with padlocked mortice lock; no key |
| Under-stairs cupboard | new | Fuse box, handheld radio (story device), somewhere to crouch during a check |
| Stairs and upstairs landing | new | Final stealth sequence; one lit room with the watcher |
| Yard and treeline outside the front door | new, tiny | Last 20 seconds: headlights on the track, run into the woods |

Layout rule: hallway is the spine. The stair door is at the far (dark) end. The front door is at the near end beside the coats.

## 2. Key items

| Item | Where | Used for |
|---|---|---|
| Torch (exists) | Bedroom table | Light; also a tell: the beam shows under doors |
| Spoon | Kitchen tray with the tins (or the tin on the bedside) | Pry open the stuck drawer |
| Flat screwdriver | Stuck drawer, bedroom | Take out the bedroom door's hinge pins |
| Gate key (heavy, iron, tagged with the mark) | Coat pocket, hallway | Not usable in Ch1; Jack keeps it into Ch2 |
| House keys (ring of three, one tagged) | Hook on the upstairs landing | Front door deadbolt |
| Radio | Under the stairs | Story only; overhearing, no player use |

Inventory limit: items are carried, no menu; picking up is one press.

## 3. Beats, objectives, triggers

| # | Beat | Objective shown | What the player does | Ends when |
|---|---|---|---|---|
| J1 | Wake | *Find out where you are.* | Look around, free movement after the opening blink | Leaves the mattress area / opens the bedroom door |
| J2 | Search the room | (same) | Pockets check, window, drawers, shopping list, photo, torch | Torch picked up, door opened |
| J3 | Hallway | *Find a way out.* | Test front door and side door, read the rules, ledger, sign, coats | All three Fold clues seen or the phone reached |
| J4 | The call | *Call for help.* | Use the hall phone; dial Mum; ring out; redial; click on the line | Second call cut off (existing hook sets `ch01.jack_call_cut_short`) |
| J5 | The check | *Get back to the room.* | 30 s warning (footsteps above, stair key). Return to the bedroom and lie on the mattress. If he is in the room: the watcher looks, leaves, **locks the door**. If he is caught out: the watcher silently walks him back by the arm (no violence), locks the door; torch is left on the shelf | Bedroom door locked |
| J6 | Hinge puzzle | *Get out of the room.* | Pry the stuck drawer with the spoon, take the screwdriver, remove the hinge pins (a hold-to-turn interaction, quiet or loud depending on how long the player rushes) | Door lifted off its hinges |
| J7 | Explore | *Search the house for a way out.* | Lounge, kitchen (look through the gap), back porch (bolts, padlock), coats (gate key), under stairs (radio) | Radio overheard |
| J8 | The deadline | *Get out before they arrive.* | Hears the radio exchange: **"Half an hour. Moved before it's light."** On-screen: no timer shown; a wall clock and the radio cues convey it | Player goes to the stair door |
| J9 | The stairs | *Get the keys.* | Silent climb. Floorboards: some creak, safe ones are marked by the torch glow. The watcher's attention is a state (reading, drinking, listening). Take the keys from the landing hook | Keys taken |
| J10 | Out | *Go.* | Down the stairs, unlock the front door, step out, headlights on the track. Run into the woods, torch off | Player crosses the treeline trigger |
| J11 | Cut | none | Black screen; indoor audio of the Fold entering and finding the empty room | "End of Chapter One" card; save checkpoint `ch01_end` |

Saved flags (extending `StoryState`): `ch01.read_rules`, `ch01.read_ledger`, `ch01.seen_mark`, `ch01.jack_called_mum`, `ch01.jack_call_cut_short` (exists), `ch01.locked_in`, `ch01.door_freed`, `ch01.has_gate_key`, `ch01.overheard_radio`, `ch01.has_house_keys`, `ch01.escaped`.

## 4. Stealth rules (kept simple)

- One watcher, upstairs. She never leaves the landing room except for the scripted check in J5 and the final turn in J10.
- Noise sources: running, dropping items, the fuse box clunk, the screwdriver on the hinge pins if rushed, the front door. Each makes the watcher pause (floor creak above). Three pauses in J9 in a row without staying still = she comes to the stair head; Jack must back into the cupboard. Failing again returns him to the hall with the keys still on the hook (no hard fail).
- Light: the torch is a risk only on the landing; elsewhere it is free.
- No combat, no chase against a visible enemy until J10.

## 5. Clues (what the player should work out, in order)

1. Someone cared for him (strapped ribs, dressing) and also locked him in. They aren't a stranger who wants him dead.
2. More than one person lives here (coats, boots).
3. They know exactly who he is (rules sheet, ledger), and the crash was not an accident on their side (Old Mill Rd, both cars).
4. The house isn't theirs (photo of the couple). The same mark is on the wall, the sign and the key tag.
5. They don't use phones (landline, radio), which is why the call works and why the crash left no trace.

## 6. Audio and tension notes

- Constant: wind, old house settling, a clock ticking in the lounge (gives the deadline weight without a HUD).
- Upstairs presence: footsteps with a pattern (about 18 s between passes), a kettle, a chair, a radio hiss that rises when a check is coming.
- Silence is a tool: Jack makes no sound when sneaking. All speech in J9 and J10 is from the Fold, never from Jack.
- Music: none until J10; a low drone under the headlights.

## 7. Dialogue and VO list (list only)

**Exists and voiced** (39 Jack barks and the 6 Fold-hint lines, plus phone lines in `JackBarks_Scene07.md` and `DLG_07_PhoneDial1/2`, `PhoneRing1/2`, `JackHearsSomeone`): keep as is.

**New lines needed** (Jack: normal voice or shouting only):

| ID | Trigger | Line (draft) |
|---|---|---|
| Jack_Click | After the line clicks on call 2 | "Hello? ...There's someone there." |
| Jack_Dead | Line goes dead | "Hello?! ...Dead." |
| Jack_Locked | Lock heard turning outside after the check | "That's the lock. They've fixed it." |
| Jack_Spoon | Picks up the spoon | "A spoon. That'll do for a start." |
| Jack_Screwdriver | Opens the drawer | "A screwdriver. That's what they used on the lock." |
| Jack_Hinges | Door lifts off its pins | "Hinges on my side. Nobody thought of that." |
| Jack_Gap | Kitchen board gap | "A track. A gate. One light, a long way down." |
| Jack_GateKey | Coat pocket | "A key. Heavy. That mark again." |
| Jack_Radio | Finds the radio | "A radio. They're using radios." |
| Jack_Front | Keys in the front door | (none: silent) |
| Jack_Out | Outside, headlights | "Lights. They're coming up the track." |

**New Fold voices** (heard through the floor and over the radio; unnamed, anonymous; two voices: the watcher, a woman, and "Gate", a man):

1. Gate (radio): "Wood, Gate. Did he ring out?"
2. Watcher: "He did. Twice."
3. Gate: "Who to?"
4. Watcher: "Doesn't matter who."
5. Gate: "We're coming up. Half an hour. He's to be moved before it's light."
6. Gate: "And don't speak to him."
7. Watcher, at the end, one word: "Jack."
8. Arrival, off-screen, black screen: "The bed's cold." / "He can't have gone far. He's hurt."

Total new lines: 11 Jack, 9 Fold. At current free-tier limits that is about 20 short clips.

## 8. What this plan needs from other people

- **Jack side (friend):** owns scene 07 and its folders; the plan adds rooms, a stealth watcher, items and a hinge interaction in `Assets/Game/Jack/`. Needs a `[Heads-up]` issue before any build.
- **Core:** a "hold to turn" interaction, an `ObjectiveTracker` if none exists, and a saved-flag helper (check existing `StoryState` first).
- **Blake side:** none, apart from the `END OF CHAPTER ONE` card after the cut.
