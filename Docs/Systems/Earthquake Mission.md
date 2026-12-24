# Earthquake Mission 1: Unang Yanig

Ten residents, five households, ten minutes, one aftershock. The player is on foot with a partner, and drives an ambulance, a fire truck and a tractor
along Bagumbayan and A. Mapalad Streets. Design and values: [[Earthquake Mission 1 Prompt]]. Progress and what was tried: [[Earthquake Mission 1 Progress]].

**To play it:** PLAY > Offline > Earthquake > Mission 1 > pack four items > LAUNCH.

## How it hangs together

| Part | Where | What it does |
|---|---|---|
| `LandMission` | on the RescueManager's object | One RESCUE button for everything: each frame it asks every case, obstacle and vehicle what can be done here, and offers the nearest. Radio, light, power cut |
| `FootRescuer` | the player | Walks, runs, kneels, stumbles; owns the camera on foot and at the wheel |
| `Partner` | the second rescuer | Follows, takes the other end of the stretcher |
| `LandCase` | added to every resident of a land mission | One person's way to safety: found, checked, treated, led / supported / on the stretcher, loaded, given over, registered |
| `Obstacle`: `KitchenFire`, `LiftTarget` | in the scene | What stands between the crew and somebody. `holds` names the residents behind it |
| `RescueVehicle` with `FireHose` or `LiftArm` | prefabs in `Assets/Prefabs/Vehicles` | Driving, seats, the reset, and the vehicle's tool |
| `HandoverPoint` | hall, field, street's end | Takes one tag each: yellow, green, red |
| `Aftershock` | on the RescueManager's object | Warning at 235 s, shock at 240 s for 10 s, on mission time. The one place that decides the shake |
| `Crumble`, `LooseDebris`, `Sway` | in the street | What the shock brings down, what falls now and then, what swings |
| `QuakeAtmosphere`, `QuakeFx`, `QuakeSounds` | in the scene | Dusty air, pooled dust and steam, sounds |

Shared with the flood, with a branch for land: `Survivor`, `SurvivorCondition`, `Roster`, `ScoreSheet`, `AfterActionReport`, `GameHud`, `TouchControls`, `HudShortPrompt`, `LiveWireZone` (`onLand`).
The mission is data: `Assets/Resources/Maps/MabuhayEarthquakeMission.asset`, chosen by `MapChoice.QuakeId`.

## Controls

The flood's buttons, no new ones. RESCUE does what the prompt says (tap, or hold until the bar is full). In a vehicle the THROW button is HOSE (hold, and drag to
aim) or LIFT (hold). POWER CUT asks for the line to be cut. On the keyboard: E, T and C.

## Rebuilding

Never edit the scene by hand. In this order, each only when what it makes has changed:

1. **Bayanihan > Earthquake > Build Mission 1 Asset**: residents, items, times, texts (`EarthquakeMissionBuilder`).
2. **Import Vehicles**: the models in `Assets/3D Models/Vehicles` (`VehicleImporter`).
3. **Build Ruin Kit**: damaged houses in `Assets/Prefabs/Ruins` (`RuinKitBuilder`).
4. **Build Mission 1 Scene**: opens `MabuhayGameplay`, saves it as `MabuhayEarthquake`, takes the flood out and puts the mission in (`EarthquakeSceneBuilder`). Rebuild it after every change to the flood's map.

Its last lines say how many houses stand, are cracked, broken or collapsed, and name anything that stands on a place that must be free (`!!`).

## What to tune, and where

| To change | Look in |
|---|---|
| Where anybody or anything stands | `QuakeRoute`: metres along the street and to its side |
| Speeds | the vehicle prefabs (`VehicleImporter` sets them); `FootRescuer.walkSpeed`, `runSpeed` |
| Hold times | `LandCase`, `LiftTarget.seconds`, `KitchenFire` |
| How fast people get worse | `MissionDefinition.rules` in `EarthquakeMissionBuilder` |
| The air | `QuakeAtmosphere` and the *Earthquake* `LightLook`; how far LOW sees, `GameplayQuality.DustyLow` |
| Heights on the road | the asphalt lies 0.09 m above the ground a place is on, its paint 0.10 m (`RoadBuilder`); put marks on the road above that |

## Tests

`EarthquakeMissionTests` (Edit Mode: the data; Play Mode: the scene, vehicles, hazards, handover, aftershock), `EarthquakeFlowTests` (menu to mission and back to the flood),
`RuinCutterTests`, `DrawBudgetTests`, `VisualCaptureTests.Earthquake_views`. The bot (`QuakeBot`) plays the whole mission through the on-screen controls; run
`The_bot_saves_all_ten_with_a_minute_to_spare` by name, alone. It leaves its account in `Temp/QuakeBot/log.txt`.
