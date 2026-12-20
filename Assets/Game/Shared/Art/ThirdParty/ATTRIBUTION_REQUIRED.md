# Assets that require credit (CC BY and similar)

Only these go into the in-game Credits screen (`Assets/Game/Shared/Resources/TheWayOut/Credits.txt`, opened from the main menu).
CC0 and no-attribution assets are deliberately NOT credited in game (decision by taxi, 2026-12-20); their sources are still
recorded in `ThirdParty/CREDITS.md` and `Assets/Game/Blake/Audio/CREDITS.md` so nothing is lost.

When you add a CC BY asset: add a row here AND a credit block in `Credits.txt` (title, author, link, licence, "Modified" if changed).
No NC, ND or SA licences.

| Asset | Author | Link | Licence | Modified | Used for | In Credits.txt |
|---|---|---|---|---|---|---|
| "Small Object on Fabric" (`sfx_pickup.wav`) | andersmmg | https://freesound.org/s/518971/ | CC BY 4.0 | yes, trimmed | Pickup sound | yes |
| "Medical, EKG Alarm, Re-Creation" (`SFX_MonitorAlarm_Loop.ogg`) | NoahBangs | https://freesound.org/s/702161/ | CC BY 4.0 | yes, looped | Hospital alarm | yes |
| PLACEHOLDER: "Simple european Compact van" | MaG80 (Sketchfab) | (add Sketchfab URL when imported) | CC BY 4.0 | (fill in) | Van (not yet in the repo) | **no, add when imported** |

## Checked and left out (no credit required)
- All Poly Haven models, textures and HDRIs (CC0).
- 23 Freesound/OpenGameArt files under CC0 (see `Assets/Game/Blake/Audio/CREDITS.md`).
- MPFB/MakeHuman characters (CC0 output), our own Blender models, synthesised audio (pickup sounds, generator, car door, etc.).
- Fonts Bebas Neue and Courier Prime: SIL OFL 1.1, no in-game credit required; licence texts ship next to the fonts in `Assets/Game/Blake/Fonts/`.
- Camo blanket texture: cut from a photo the project owner supplied and allowed.
- Unity packages (no third-party plugins in `Packages/manifest.json`).
- Not an asset licence, but note: ElevenLabs voice lines were generated on the free plan (`Docs/VoiceLines_Chapter01.md`); regenerate on a paid plan before a commercial release.
