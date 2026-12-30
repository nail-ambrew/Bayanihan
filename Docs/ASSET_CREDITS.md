# Asset credits

Source and licence of everything in the game the team did not make by hand. Add a line whenever something is imported.
**Unrecorded** means nobody wrote down where it came from: find out before the game is published.

## Third party

| Asset | Where | Source | Licence |
|---|---|---|---|
| Map data | `Docs/Maps`, the Mabuhay map | © OpenStreetMap contributors | ODbL: the credit must stay in the game |
| Elevation | `Docs/Maps/mabuhay-elevation.json` | SRTM 30 m (NASA), through OpenTopoData | Public domain data |
| "To the Ends", "Stay the Course" | `Assets/Audio/Music` | Kevin MacLeod, incompetech.com | CC BY 4.0, credited in game |
| Interface sounds | `Assets/Audio/UI` | Kenney, kenney.nl | CC0 |
| Outboard engine (made 11 dB louder) | `Assets/Audio/Boat` | nomadas, freesound.org | CC0 |
| Lilita One | `Assets/UI/Fonts` | Google Fonts | OFL 1.1, text included |
| Merge One | `Assets/UI/Fonts` | Google Fonts | OFL 1.1 there; **its licence text is not in the project** |
| Liberation Sans, TextMesh Pro | `Assets/TextMesh Pro` | Unity package | OFL 1.1 / Unity Companion |
| Cinemachine sample | `Assets/Samples` | Unity package | Unity Companion |
| Resident voices | `Assets/Audio/Voices` | Generated with ElevenLabs | Depends on the plan they were made on: **check it allows publishing** |
| Rain, wind, thunder | `Assets/Audio/Weather` | **Unrecorded** | **Unrecorded** |

## Made by or for the team

| Asset | Where | How |
|---|---|---|
| Menu and loadout still | `Assets/UI/Backgrounds/storm_team.png` | A frame of the game's own menu film |
| Figma art, logo, icons | `Assets/UI/Figma`, `menu_background.png` | The team's "Bayanihan UI" file |
| 13 landmarks, 180 houses, foliage, building kit | `Assets/3D Models` | Team models from Blender; sources in `../Source Assets` |
| 155 street models and other output | `Assets/3D Models/From Output` | Blender scripts in the 3D Asset Creator. **Modelled from Google Street View screenshots**, which the project no longer allows (`DECISIONS.md`, 5) |
| The 50 residents and rescuers | `Assets/3D Models/People` | Own work, made by the scripts in `../Source Assets/Characters` with Blender; nothing downloaded |
| Older characters, rescuer, jeepneys, school, hall, market, Manila map, boat, RoadKit | `Assets/3D Models/*.glb`, `RoadKit` | Written by three.js's exporter, so generated from code; **who made each is not recorded** |
| Roof sheets, buckets, blocks, vegetation (`.obj`) | `Assets/3D Models` | **Unrecorded** |
| Cutscene sounds, loadout models | `Assets/Cutscenes` | Scripts in `../Source Assets`; placeholders, see `Assets/Cutscenes/REPORT.md` |

## Visual overhaul, December 2026

Everything added is made in this project (shaders, code, generated textures). Nothing was downloaded or bought.

The roadside texture sheet (`Assets/Art/Textures/Roadside_Color.png`, `Roadside_Normal.png`) is drawn from noise by
`Docs/Roadside/make_roadside_atlas.py`. The two pictures the owner sent on 23 December 2026 (a block wall, a street with a fence of roofing
sheets) were looked at for the idea only: no part of them is in it.

The greenery (39 grasses, weeds, shrubs and creepers, `Assets/Generated/Grass/Greenery.asset`) is made by code, `GreeneryMesh` and
`GreeneryPlants`: no model, picture or texture from elsewhere.

The chime when somebody is rescued is made in code (`UiSound`, `UiSoundKind.Celebrate`): no recording is used.

## Earthquake Mission 1, December 2026

Nothing was downloaded or bought.

| Asset | Where | How |
|---|---|---|
| Ambulance, fire truck, excavator (the tractor), stretcher | `Assets/3D Models/Vehicles`; prefabs in `Assets/Prefabs/Vehicles` | From `../Source Assets/Vehicle`. Written by three.js's exporter; **who made them is not recorded** |
| Damaged houses | `Assets/Prefabs/Ruins`, `Assets/Generated/Ruins` | Cut in the project from the team's own houses by `RuinKitBuilder` |
| 27 sounds | `Assets/Audio/Earthquake` | Drawn from noise and tones by `../Source Assets/Audio/Earthquake/make_quake_sounds.py`. Placeholders |
| Stretcher, wedge and wrench for the loadout | `Assets/Cutscenes/Loadout/Models` | `../Source Assets/Loadout/make_loadout_models.py`. Placeholders |
| Vehicle and item icons | drawn in code (`QuakeIcons`) and in `UiAssets` | Placeholders in the Figma icons' style |

## Fire Mission 1, December 2026

| What | Where | From |
|---|---|---|
| 14 sounds | `Assets/Audio/Fire` | Drawn from noise and tones by `../Source Assets/Audio/Fire/make_fire_sounds.py`. Own work, no recordings, no spoken words. Placeholders |
