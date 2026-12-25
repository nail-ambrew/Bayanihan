# Earthquake Mission 1: Unang Yanig

Ten residents, spread over a kilometre of streets, eighteen minutes, one aftershock. The player is on foot with a partner, and drives an ambulance, a fire
truck and a tractor. It is played in the south of the barangay, away from the flood's streets. Design and values: [[Earthquake Mission 1 Prompt]]. Progress and what was tried: [[Earthquake Mission 1 Progress]].

**To play it:** PLAY > Offline > Earthquake > Mission 1 > pack four items > LAUNCH.

## Where it is played

A loop of 833 m round Hebron, Loyola, Espiritu, San Jose (over the bridge) and A. Laurora Streets, with P. Barabat Street through the middle to the school, and
Capanayan Street as a dead end. The crew starts on Hebron Street. Yellow goes to the medical tent there, green to the school, red to the ambulances at the street's end.
`QuakeRoute` holds the streets as lines (`Loop`, `School`, `Capanayan`, `East`), and every place as metres along one and to its side. The minimap shows 110 m on this
mission, and an amber "?" for somebody nobody has found yet.

## How it hangs together

| Part | Where | What it does |
|---|---|---|
| `LandMission` | on the RescueManager's object | One big button for everything: each frame it asks every case, obstacle and vehicle what can be done here, and offers the nearest. Radio, light, power cut |
| `FootRescuer` | the player | Walks, runs, kneels, stumbles; owns the camera on foot and at the wheel |
| `Partner` | the second rescuer | Follows, takes the other end of the stretcher |
| `LandCase` | added to every resident of a land mission | One person's way to safety: found, checked, treated, led / supported / on the stretcher, loaded, given over, registered |
| `Obstacle`: `KitchenFire`, `LiftTarget` | in the scene | What stands between the crew and somebody. `holds` names the residents behind it |
| `RescueVehicle` with `FireHose` or `LiftArm` | prefabs in `Assets/Prefabs/Vehicles` | Driving, seats, the vehicle's tool, and the reset: offered after 8 s without moving, or 30 s of going back and forth inside 10 m |
| `HandoverPoint` | hall, field, street's end | Takes one tag each: yellow, green, red |
| `Aftershock` | on the RescueManager's object | Warning 5 s before, shock at 420 s for 10 s, on mission time. The one place that decides the shake |
| `Crumble`, `LooseDebris`, `Sway` | in the street | What the shock brings down, what falls now and then, what swings |
| `QuakeAtmosphere` | in the scene | Sun, sky and fog of the *Earthquake* look; makes the next two |
| `QuakeFilter` | made as the scene starts | The picture's filter, three volumes over the player's COLOR look: *Dusty air* (always), *Dust wave* (while one hangs), *Aftershock* (as hard as it shakes) |
| `QuakeAir` | made as the scene starts | Ash that drifts, haze along the streets; in the shock grit from the eaves and dust out of the road; birds fly up at the warning |
| `QuakeFx`, `QuakeSounds` | made when first needed; in the scene | Pooled dust and steam, sounds |

Shared with the flood, with a branch for land: `Survivor`, `SurvivorCondition`, `Roster`, `ScoreSheet`, `AfterActionReport`, `GameHud`, `TouchControls`, `HudShortPrompt`, `LiveWireZone` (`onLand`).
The mission is data: `Assets/Resources/Maps/MabuhayEarthquakeMission.asset`, chosen by `MapChoice.QuakeId`.

## Controls

The flood's buttons, no new ones. The big one is named after what it does at that moment, with its icon: RIDE, GET OUT, CHECK, TREAT, LEAD, HOLD, CARRY, KALSO,
LOAD, RELEASE, HAND OVER, RESET. With nothing to do it is pale and says ACTION. Tap it, or hold it until the bar is full, as the prompt says. The names and icons are
one table, `HudShortPrompt.Buttons`, matched on the action's text; a new action needs a line there. The joystick says WALK or DRIVE. In a vehicle the THROW button is HOSE (hold, and drag to
aim) or LIFT (hold). POWER CUT asks for the line to be cut. On the keyboard: E, T and C.

## Rebuilding

Never edit the scene by hand. In this order, each only when what it makes has changed:

1. **Bayanihan > Earthquake > Build Mission 1 Asset**: residents, items, times, texts (`EarthquakeMissionBuilder`).
2. **Import Vehicles**: the models in `Assets/3D Models/Vehicles` (`VehicleImporter`).
3. **Build Ruin Kit**: damaged houses in `Assets/Prefabs/Ruins` (`RuinKitBuilder`).
4. **Build Mission 1 Scene**: opens `MabuhayGameplay`, saves it as `MabuhayEarthquake`, takes the flood out, makes the raised sidewalks solid (the flood map only draws them) and puts the mission in (`EarthquakeSceneBuilder`). Rebuild it after every change to the flood's map.

Its last lines say how many houses stand, are cracked, broken or collapsed, and name anything that stands on a place that must be free (`!!`).

## What to tune, and where

| To change | Look in |
|---|---|
| Where anybody or anything stands | `QuakeRoute`: metres along the street and to its side |
| Speeds | the vehicle prefabs (`VehicleImporter` sets them); `FootRescuer.walkSpeed`, `runSpeed` |
| Hold times | `LandCase`, `LiftTarget.seconds`, `KitchenFire` |
| How fast people get worse | `MissionDefinition.rules` in `EarthquakeMissionBuilder` |
| Time | `timeLimit` and `aftershockAt` in `EarthquakeMissionBuilder`. After a change play the bot: it must have a minute to spare |
| The air | the *Earthquake* line in `LookBuilder` (sun, sky, fog colour), `QuakeAtmosphere` (how thick), `QuakeFilter` (the picture), `QuakeAir` (what drifts and falls); how far LOW sees, `GameplayQuality.DustyLow` |
| Heights on the road | the asphalt lies 0.09 m above the ground a place is on, its paint 0.10 m (`RoadBuilder`); put marks on the road above that |

## What tells the player which vehicle to use

`LandMission.JobsFor(kind)` is the one list of what is left for a vehicle: every `Obstacle` by its `ClearedBy`, and for the ambulance everybody who `NeedsAmbulance`. The HUD
(`GameHud.VehicleJobs`) and the messages read it.

| Where the player is | The clue |
|---|---|
| Getting into a vehicle, and after each of its jobs | "Tractor: 3 jobs. Next: lift the slab, 203 m"; with none left, which vehicles are still needed |
| At the wheel | A yellow marker to the next job, on the edge of the view if it is out of sight, and its tool on the minimap. An empty tank points to the hydrant |
| Close to the job | "Stop here to lift the tree", the ring and LIFT; HOSE; for the ambulance "Get out and fetch Rosing" |
| Within 40 m of something in the way, on foot or in another vehicle | Over it, the vehicle and what for: "TRACTOR: LIFT THE WALL - KALSO FIRST" |
| Standing before it, or before somebody who needs the ambulance | A marker to where that vehicle is parked |
| On foot with somebody along | "LOAD NICO HERE" at the back of the nearest vehicle that can take them |

A new kind of obstacle needs its `Task` (and `Before`, if something has to be done first).

## Riders

The ambulance takes two, the fire truck two: anybody who can walk or sit, on foot beside the player or with an arm round their shoulder. LOAD at the back door. Whoever lies on the stretcher needs the
ambulance (`LandMission.Suits`). The tractor has no seat for anybody.

## The vehicles' sizes

The models are full size; `VehicleImporter` makes them smaller (`AmbulanceSize`, `FireTruckSize`, `TractorSize`) and gives each a box to match. The narrowest lane, P. Barabat
Street, has 2.7 m between its kerbs.

| | Box, wide x long | The model |
|---|---|---|
| Ambulance | 1.67 x 4.98 m | 1.9 x 5.66 m |
| Fire truck | 1.85 x 7.07 m | 2.5 x 10.1 m |
| Tractor (its tracks) | 2.46 x 4.0 m | 3.0 x 4.9 m |

The crew keeps its size, so its seats are set lower (`Seats`, `down`).

## Tests

`EarthquakeMissionTests` (Edit Mode: the data; Play Mode: the scene, vehicles, hazards, handover, aftershock), `EarthquakeFlowTests` (menu to mission and back to the flood),
`RuinCutterTests`, `DrawBudgetTests`, `VisualCaptureTests.Earthquake_views`. The bot (`QuakeBot`) plays the whole mission through the on-screen controls; run
`The_bot_saves_all_ten_with_a_minute_to_spare` by name, alone. It leaves its account in `Temp/QuakeBot/log.txt`.
