# The Fold — story bible (the people who took Jack)

Fictional group for **The Way Out**. Internal reference for both sides; nothing here is said outright in Chapter 1.
Logo files: `Assets/Game/Shared/Art/TheFold/` (PNG, for Unity) and `Docs/Story/TheFold_Mark.svg` (vector).

> Design rule: the Fold is a closed, controlling rural community, **not** a hate group and not modelled on any real one.
> No robes, hoods, crosses, runes, flags or slogans about race or religion. Their danger is control, isolation and
> loyalty: ordinary-looking people who have decided the law doesn't apply inside their fence.

## Name

- Members say **"the Fold"** ("he's Fold", "she left the Fold"). A fold is an old word for a sheep pen.
- Locals around Ashby Vale call them **"the Hollin lot"**, after Hollin Farm, where it started. Police files (later chapters) list them as the Hollin Farm community.

## The mark

A ring with a gap at the bottom; the gap is closed by a gate between two posts. Inside stand three upright lines.

- The ring is the fold, the land and the people inside it.
- The three lines are the three founding families (Hollin, Pryce, Garside). Members say they are "the ones who stood".
- The gate is shut. It is painted with the gate closed on purpose: nobody wanders in and nobody walks out.

They paint it by hand (gateposts, barn doors, the inside of a door, the back of a sign) and stitch it small inside jacket collars. It is never on anything a stranger would see from the road.

## What they believe (one paragraph)

Roy Hollin lost most of Hollin Farm to the bank after the 2001 foot-and-mouth cull, and watched the council, the bank and the papers carry on as if nothing had happened. He came out of it believing that everything outside the fence (debt, screens, councils, police, the news) exists to take things from people like him, and that the only safe life is a closed one: shared land, shared work, no debt, no phones in the house, children taught at home, problems dealt with inside. Over twenty-five years three families and the people they married into, now about thirty-five adults, have bought or rented the farms and cottages around Ashby Vale. Most of them hold ordinary jobs in town and are polite at the shop. What makes them dangerous is the one rule underneath everything: **what belongs to the Fold stays in the Fold, and that includes people.** Leaving is treated as theft.

## How they're organised

- **Roy Hollin** (late 60s). Not a preacher; he rarely raises his voice. People do what he asks because they owe him their homes.
- **The gate rota**: five or six trusted men and women who "keep the gate": they watch who comes and goes, collect people, and handle anything that would bring police onto the land. They carry the ledger.
- **Houses**: each household keeps the same rules, written out and pinned by the door. Everyone wears the same plain work clothes (waxed jackets, steel-toe boots) bought in bulk.
- **No mobiles in Fold houses.** Some cottages still have an old landline in the hall that nobody uses. That is how Jack is able to ring his mum (scene 07, see `Assets/Game/Jack/Scripts/Editor/JackPhoneCallBuilder.cs`): it's their blind spot, not luck.

## Why they took Jack (hidden in Chapter 1)

Eight months before the crash, Roy's granddaughter **Beth Hollin** (19) left the Fold. Jack, who did deliveries to the farm shop, was the one who drove her out and got her to a refuge in another city. He has told nobody, not even Blake. The Fold worked out it was him from his car at the farm gate.

On the night of the drive they were waiting. One car tailgated the brothers on Old Mill Road with full beams to push Jack into stopping at a lay-by further on, where the gate rota had a second car. It was meant to be a quiet "collect" of Jack alone. The rain turned it into a crash.

A passing driver called 999 and saw two people in the car. In the minutes before the crews arrived, two of the gate rota pulled Jack (conscious, hurt) out of the driver's door and took him. They left Blake because Blake wasn't who they wanted and taking two people would bring a far bigger search. They left Jack's jacket and phone in the car on purpose so the phone couldn't be followed. This is why the news says the driver's door was open with a jacket and phone inside.

They are holding him at an empty Fold cottage in the woods above the vale. They want one thing: **where Beth is.** Roy also believes, honestly, that Jack can be "brought in" if they keep him long enough.

## Chapter 1: what the player sees vs. what stays hidden

| Shown in Chapter 1 (scene 07) | Hidden until later |
|---|---|
| The mark, painted on the wall of the room Jack wakes in, where the moonlight falls | The name "Hollin", Roy, the families |
| Three identical jackets and three pairs of the same boots by the door: more than one person lives here | How many of them there are |
| A sheet of house rules pinned by the coats, including "Don't talk to him. Don't answer him." and ending "Nothing leaves the Fold." | What the Fold is |
| A hand-painted board: SHUT THE GATE, with the mark | Why the gate matters to them |
| A ledger left on the bench by the coats: a week's work rota. "Thu — Fernley. Collect. (J.)" is crossed out; "Fri — Old Mill Rd. Both cars. Lay-by past the bridge." | That Fernley and Old Mill Road were about Jack, and Beth |
| Sounds upstairs (already in the scene) | Who is upstairs |

Jack reacts out loud, at normal volume, in short lines (no whispering). He never names the group or guesses the motive.
All of it is built by `Assets/Game/Jack/Scripts/Editor/JackFoldHintsBuilder.cs` under a root GameObject **Fold Hints**:

| Object | Jack says (DLG_07_Fold_*) |
|---|---|
| Fold Mark (bedroom wall) | "Somebody painted that. Took their time over it, too." |
| Fold Coats and Boots | "Three coats. All the same." / "Same boots. Same size. There's more than one of them." |
| Fold Ledger | "Fernley. Dad lives in Fernley." |
| Fold House Rules | "\"Don't talk to him.\" ...That's me. That's about me." |
| Fold Sign (Shut the Gate) | "Shut the gate. That mark again." |

## Ideas for later chapters

- Blake (Chapter 2) sees the mark painted on the back of a gatepost near the crash site, then again in a dashcam still from the police appeal.
- DS Hale's team know the "Hollin lot" from old complaints (planning, a child's school attendance) but have nothing criminal on them. Realistic police: they need evidence before they go onto private land.
- Beth is alive, frightened, and the key witness. Finding her before the Fold does could be the spine of the story.
- Optional faint mention in scene 06 (news): none yet. If wanted, the reporter could stand by a field gate with the mark half out of frame. Not added, to keep Chapter 1 clean.
