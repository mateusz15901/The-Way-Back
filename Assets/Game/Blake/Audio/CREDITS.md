# Blake side: third-party audio

Files are **CC0 1.0** (public domain) unless marked CC-BY 4.0 in the sound-effects section at the bottom (those need credit, and have it in the in-game Credits screen). Both are free for commercial use, including on Steam.
We credit the authors anyway. Licenses were checked on each source page on 2026-12-18.
Rule: CC0 and CC-BY only; no CC-BY-NC, no CC-BY-SA, no Pixabay-licence-only. Check the licence on the source page.

Voice-over in `VO/` is not covered here (see the voice-line notes; it is generated, not third-party).
`SFX/04_Hospital/SFX_PA_Chime.ogg` is still synthesised from scratch (no third-party source); the other four hospital sounds are real recordings, listed at the bottom.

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

## Sound-effects upgrade (2026-12-18): real recordings replace the synthesised placeholders

All from Freesound; licence read on each sound page. The files keep their old names and paths (same Unity GUIDs), so no scene needs changing. Edits were done with ffmpeg and numpy: trimmed, crossfade-looped, filtered, normalised. Source files used are Freesound's HQ previews.
Paths are in `Assets/_Project/Audio/Placeholder/` unless a folder is given.

**CC-BY 4.0 (credit required, shown in the in-game Credits screen):** licence https://creativecommons.org/licenses/by/4.0/

| File | Title / author | Source | License | Changes made |
|---|---|---|---|---|
| `sfx_pickup.wav` | "Small Object on Fabric" by andersmmg | https://freesound.org/s/518971/ | CC-BY 4.0 | loudest 0.4 s |
| `Blake/Audio/SFX/04_Hospital/SFX_MonitorAlarm_Loop.ogg` | "Medical, EKG Alarm, Re-Creation" by NoahBangs | https://freesound.org/s/702161/ | CC-BY 4.0 | 6 s steady section, looped, high-passed 100 Hz |

**CC0 1.0:**

| File | Title / author | Source | License | Changes made |
|---|---|---|---|---|
| `amb_car_interior_loop.wav` | "Driving in rainstorm, interior" by AugustSandberg | https://freesound.org/s/335483/ | CC0 1.0 | 20 s steady section, looped with crossfade, -6 dB |
| `amb_wind_loop.wav` | "night_wind.wav" by BranndyBottle | https://freesound.org/s/464694/ | CC0 1.0 | looped with crossfade, high-passed 30 Hz, -6 dB |
| `amb_rain_loop.wav` | "Heavy Rain" by EricsSoundschmiede | https://freesound.org/s/666624/ | CC0 1.0 | 16 s steady section, looped, -6 dB |
| `amb_siren_distant_loop.wav` | "Distant Ambulance Siren" by brunoboselli | https://freesound.org/s/469363/ | CC0 1.0 | 16 s looped, high-passed 100 Hz, -6 dB |
| `amb_hospital_roomtone_loop.wav` | "HOSPITAL - LONG CORRIDOR - ATMO / AMB (02)" by tferrino | https://freesound.org/s/618353/ | CC0 1.0 | 20 s steady section, looped, -6 dB |
| `amb_house_night_loop.wav` | "night ambience" by opalmirage | https://freesound.org/s/666758/ | CC0 1.0 | 24 s steady section, looped, -6 dB |
| `amb_newsroom_loop.wav` | "G16-11-Police Teletype and Ambience.wav" by craigsmith | https://freesound.org/s/438135/ | CC0 1.0 | 16 s section, looped, high-passed 80 Hz, -6 dB |
| `sfx_car_crash.wav` | "Car Crash (with Glass)" by magnuswaker | https://freesound.org/s/592388/ | CC0 1.0 | fade-out tail, normalised |
| `sfx_tinnitus.wav` | "tinnitus.wav" by tnturner | https://freesound.org/s/377205/ | CC0 1.0 | 5 s with long fades |
| `sfx_heartbeat_loop.wav` | "heartbeat-80bpm.wav" by loudernoises | https://freesound.org/s/332820/ | CC0 1.0 | whole beats looped, low-passed 400 Hz |
| `sfx_monitor_beep.wav / amb_monitor_loop.wav` | "heart monitor beep.wav" by gustavo.hanke | https://freesound.org/s/517508/ | CC0 1.0 | single beep cut out; loop = one beep per second |
| `sfx_door_creak.wav` | "Opening a creaking door" by Ryding | https://freesound.org/s/125957/ | CC0 1.0 | loudest 1.6 s |
| `sfx_door_close.wav` | "Wood Door Close with Metal Latch 01" by MadMaxSFX | https://freesound.org/s/352330/ | CC0 1.0 | trimmed to 0.9 s |
| `sfx_door_locked.wav` | "closet locked.ogg" by Kneeling | https://freesound.org/s/642877/ | CC0 1.0 | trimmed to 0.5 s |
| `sfx_distant_thud.wav` | "Big Structure Collision Heard from Inside" by Osvoldon | https://freesound.org/s/653294/ | CC0 1.0 | loudest hit, low-passed 700 Hz |
| `sfx_floor_creak.wav` | "Creaking Wooden Floor [9]" by SoundDesignForYou | https://freesound.org/s/646695/ | CC0 1.0 | first 1.2 s |
| `sfx_flashlight_click.wav` | "Flashlight Switch Click" by Ralph0o7 | https://freesound.org/s/690300/ | CC0 1.0 | normalised |
| `sfx_news_sting.wav` | "In Other News" by code_box | https://freesound.org/s/558059/ | CC0 1.0 | first 3 s, fade-out |
| `fs_wood_01-04.wav, Jack 07_Upstairs/sfx_upstairs_steps_01-03.wav` | "footsteps boots wood planks loose jump.wav" by alec_mackay | https://freesound.org/s/463670/ | CC0 1.0 | 4 single steps cut out; upstairs clips are steps low-passed 420 Hz and spaced into a muffled walk |
| `fs_concrete_01-04.wav` | "Footsteps on concrete" by florianreichelt | https://freesound.org/s/459964/ | CC0 1.0 | 4 single steps cut out |
| `fs_lino_01-04.wav` | "Footsteps_Linoleum_Walking.aif" by crcavol | https://freesound.org/s/154660/ | CC0 1.0 | 4 single steps cut out |
| `Blake/Audio/SFX/04_Hospital/SFX_RunningSteps_Loop.ogg` | "run in corridor.WAV" by cupido-1 | https://freesound.org/s/519640/ | CC0 1.0 | 6 s steady section, looped |
| `Blake/Audio/SFX/04_Hospital/SFX_GurneyRoll_Loop.ogg` | "Person Pushing Cart down hallway.wav" by WavJunction.com | https://freesound.org/s/456768/ | CC0 1.0 | 10 s steady section, looped |
| `Blake/Audio/SFX/04_Hospital/SFX_SwingDoors_Bang.ogg` | "Door slam" by TiesWijnen | https://freesound.org/s/455540/ | CC0 1.0 | loudest hit, 1.6 s |
