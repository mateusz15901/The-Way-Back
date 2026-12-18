# Blake side: third-party audio

Every file here is **CC0 1.0 (public domain dedication)**: free for commercial use, including on Steam, no attribution required.
We credit the authors anyway. Licenses were checked on each source page on 2026-12-18.
Only add files to this list whose source page says CC0. CC-BY, CC-BY-SA and "free" sites such as Pixabay are not CC0.

Voice-over in `VO/` is not covered here (see the voice-line notes; it is generated, not third-party).
The placeholder sounds in `SFX/04_Hospital/` (trolley wheels, running feet, monitor alarm, swing doors, PA chime) are not
listed either: they were synthesised from scratch for this project (numpy noise and tones), so there is no third-party source.
Replace them with CC0 recordings when available and list those here.

| File | Title / author | Source | License | Changes made |
|---|---|---|---|---|
| `Music/MUS_Searching_yd_CC0.ogg` | "Searching" by yd | https://opengameart.org/content/searching | CC0 1.0 | Loudness-normalised to -16 LUFS |
| `Music/MUS_Sadness_Kistol_CC0.ogg` | "Sadness" by Kistol | https://opengameart.org/content/sadness | CC0 1.0 | +5.5 dB gain (loop seam untouched) |
| `SFX/02_NewsCrash/SFX_RainOnWindow_CC0.ogg` | "Silencyo_CC_Rain on Window_Reverberant room_Medium Perspective" by silencyo | https://freesound.org/people/silencyo/sounds/81819/ | CC0 1.0 | From Freesound's HQ preview; last 3 s crossfaded into the start for a seamless loop; normalised to -20 LUFS |
| `SFX/02_NewsCrash/SFX_ClockTick_CC0.ogg` | "small clock in room" by Yuval | https://freesound.org/people/Yuval/sounds/211192/ | CC0 1.0 | From Freesound's HQ preview; trimmed to exactly 59 ticks so it loops, high-passed at 150 Hz, mono, peak -3 dBFS |
| `Music/MUS_TitleDrone_glueIsobar_CC0.ogg` | "Cavernous Drone" by glueIsobar | https://freesound.org/people/glueIsobar/sounds/195137/ | CC0 1.0 | HQ preview; last 2 s crossfaded into the start for a seamless loop; normalised to -16 LUFS |
| `SFX/06_NewsMissing/SFX_TitleStatic_CC0.ogg` | "TV Static.wav" by DiArchangeli | https://freesound.org/people/DiArchangeli/sounds/116395/ | CC0 1.0 | HQ preview; first 16 s, band-passed 150 Hz to 7 kHz, short fades; normalised to -20 LUFS |
| `SFX/06_NewsMissing/SFX_TitleStaticBlips_CC0.ogg` | "tv channel change static blips ..." by kyles | https://freesound.org/people/kyles/sounds/454259/ | CC0 1.0 | HQ preview; high-passed at 150 Hz; normalised to -20 LUFS |
| `SFX/06_NewsMissing/SFX_TitleRiserHit_CC0.ogg` | "Scary Hits & Risers 001" by Xinematix | https://freesound.org/people/Xinematix/sounds/396161/ | CC0 1.0 | HQ preview; normalised to -16 LUFS (the hit lands 4.65 s in) |
| `SFX/06_NewsMissing/SFX_TitleLowImpact_CC0.ogg` | "Cinematic Low Pitch Impact" by Jofae | https://freesound.org/people/Jofae/sounds/408141/ | CC0 1.0 | HQ preview; normalised to -16 LUFS |
| `SFX/06_NewsMissing/SFX_TitleSubDrop_CC0.ogg` | "Sub Drop Smooth.wav" by newagesoup | https://freesound.org/people/newagesoup/sounds/428073/ | CC0 1.0 | HQ preview; normalised to -18 LUFS |

CC0 legal code: https://creativecommons.org/publicdomain/zero/1.0/

The two Freesound files come from the site's HQ previews (about 190 kbps). For the release, the lossless originals can be
downloaded from the same pages with a free Freesound account and dropped in under the same file names.


## Fonts (not CC0)

The title sequence uses two fonts in `Assets/Game/Blake/Fonts/`: Bebas Neue (Dharma Type) and Courier Prime (Courier Prime Project Authors), both under the SIL Open Font License 1.1 (free for commercial use, may be embedded in a game; licence texts sit next to the fonts). Sources: https://github.com/google/fonts/tree/main/ofl/bebasneue and https://github.com/google/fonts/tree/main/ofl/courierprime.
