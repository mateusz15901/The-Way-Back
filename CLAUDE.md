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
- 2026-12-18 — done: set up this CLAUDE.md coordination file — branch `claude/project-thread-0mn1oc`

### Jack side (friend)
- _(nothing yet — add your first entry here)_

### Open questions for the other side
- 2026-12-18 — [Q] URP or HDRP? The repo is URP, the design doc says HDRP. Needs both people to agree before environment art starts.
