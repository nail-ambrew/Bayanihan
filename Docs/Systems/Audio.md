# Audio

Everything that makes a sound is set up from code; no scene needs an audio object placed in it. Clips are in
`Assets/Audio/` and are reached through `UiAssets` (Resources), except the residents' voices (below).

## Volume
Settings has three sliders (`GameSettings`): **Volume** (master, `AudioListener.volume`), **Music** (`MusicVolume`)
and **Sound Effects** (`SfxVolume`). Each sound multiplies its own level by the one that applies to it, so the master
is always on top. The missions on land and the films play through the mixer, whose groups follow the same sliders
(`CutsceneAudio.ApplyVolumes`): at start-up and whenever a slider moves, so also in the pause menu.

| Sound | Script | Own level | Follows |
| --- | --- | --- | --- |
| Menu and gameplay music | `MusicPlayer` (lives across scenes, crossfades 1.5 s) | 0.45 | Music |
| Interface sounds, and the rescue chime (`UiSoundKind.Celebrate`, made in code) | `UiSound.Play(UiSoundKind)` | 0.35 | Sound Effects |
| Outboard engine | `BoatEngineSound` (put on every boat as a scene loads) | 0.25 idle to 0.9 full | Sound Effects |
| Rain, wind and thunder in the flood | `TyphoonWeather` | 0.6 and 0.5 with the storm; thunder 0.6 to 1, two claps at most | Sound Effects |
| Residents calling out | `ResidentCalls` | 1.0 | Sound Effects |
| The earthquake mission: rumble, engines, siren, hose, fire, steps, debris, blocks, knocks. `QuakeSounds.Hush` turns the rest down while the crew listens | `QuakeSounds` | per sound | Sound Effects |
| The fire mission: the same, and far fire, crackle, roof sheets, whistle, crowd, coughs, breath in the mask, crowbar, tank, crying. Outside sounds are muffled indoors | `QuakeSounds`, `FireSoundscape` | per sound | Sound Effects |

In `QuakeSounds`, steps have a source of their own and other sounds take a free one, so a long sound is heard to its end.
At the end of a mission the engines, the siren and the fires fall silent.

## Where the clips come from
- **Weather:** rain and wind are long, so they are streamed in mono (`Assets/Audio/Weather`; source and licence not recorded,
  see `Docs/ASSET_CREDITS.md`). Thunder is the films' `Sfx_Thunder_01` and `_02`; `Thunder.mp3` is no longer played.
- **Music:** "To the Ends" (menus) and "Stay the Course" (missions), Kevin MacLeod, incompetech.com, CC BY 4.0.
  They are credited on the Credits page (`MenuPages.Credits`), and the credit must stay if they ship
  (`Assets/Audio/Music/Music - Credits.txt`).
- **Interface:** Kenney Interface Sounds, CC0 (`Assets/Audio/UI`).
- **Engine:** "River boat with outboard engine" by nomadas, Freesound, CC0 (`Assets/Audio/Boat`), made 11 dB louder so the rain does not cover it.
- **Fire:** made by the script `../Source Assets/Audio/Fire/make_fire_sounds.py` (`Assets/Audio/Fire`). All 14 are placeholders: put a wav with the same name there to replace one.
- **Earthquake:** made by the script `../Source Assets/Audio/Earthquake/make_quake_sounds.py` (`Assets/Audio/Earthquake`), with
  collapse, creak (made 25.5 dB louder: it is a warning), dog and power-out from the intro. Placeholders: nobody has judged them by ear yet.
- **Residents' voices:** generated with ElevenLabs (`Assets/Audio/Voices`). See below.

## Residents calling out
When the crew first spots a resident (`Survivor.Discovered`, set by `BoatTools.LookForResidents`), they call out once
in their own voice from where they are, with a subtitle at the top of the view when **Subtitles** is on.

- One `ResidentCalls` lives for the whole game. It is made at start-up, as `MusicPlayer` is, and forgets who it has
  heard when a scene loads, so a restarted mission calls again.
- One call at a time: residents spotted together are heard one after the other, 0.35 s apart.
- Calls wait while a cutscene holds the mission (`CutsceneHold.Active`) or the game is paused. Anyone rescued before
  their turn comes is skipped.
- The sound is 60 % placed in the world (heard clearly across the street, fainter from far off).
- The subtitle is `Name: line`. A take with no text typed shows the caption `Name: (calls for help)`.

**Data:** `Resources/Audio/ResidentVoices.asset` (`ResidentVoices`) lists each voiced resident, the voice, and the
takes with their subtitle text. **Bayanihan > Audio > Build Resident Voices** (`ResidentVoicesBuilder`) fills it from
the files named `<FirstName>_<Voice>_<n>.mp3`, sets their import (mono, compressed in memory, preloaded), and keeps any
subtitle text already typed into the asset. Type the line for each take in the asset's Inspector.

**Cast.** Only adults and teens are voiced, because there are no child or elder voices yet. The kids (Joy, Migo) and
the elders (Nena, Ador) have no entry and stay silent.

| Resident | Age | Voice (ElevenLabs) | Takes |
| --- | --- | --- | --- |
| Ben Dela Cruz | adult | Rey Mark, Tagalog Narration | 2 |
| Lito Reyes | adult | Laurence, Deadpan, Muffled and Serious | 2 |
| Celia Bautista | adult | Carmela, Serious and Natural | 2 |
| Rosa Santos | adult | Amihan Reyes, Filipina Storyteller | 2 |
| Jun Bautista | teen | Ro Raza, Friendly | 2 |
| Tessa Villanueva | teen | Cielle, Calm and Natural Filipino | 2 |

Recorded but not cast yet: Asta (2 takes), Kael (1), Pio (1), and Weng (2, female). The original downloads are dated
2026-11-16.

**Placeholder.** These are generated voices, and their subtitle text is not filled in yet. To replace or add a voice:
1. Put the new takes in `Assets/Audio/Voices` as `<FirstName>_<Voice>_<n>.mp3`.
2. Add the resident to the `Cast` table in `ResidentVoicesBuilder` (full name as the mission spells it).
3. Run *Build Resident Voices*.

To voice a kid or an elder once there is a voice of their age, add them to the table and remove the check in
`ResidentVoicesTests.No_kid_or_elder_is_voiced`.

Tests: `SoundTests` (PlayMode) and `SoundSettingsTests` (EditMode) for the above; `ResidentVoicesTests` (EditMode: names, ages, takes) and `ResidentCallsTests` (PlayMode: an adult and a teen
call once with a subtitle, kids and elders stay silent, Subtitles off, paused).
