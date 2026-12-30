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
| `FootRescuer` | the player | Walks, runs, stumbles, kneels to somebody who lies and stands with somebody who stands; owns the camera on foot and at the wheel |
| `Partner` | the second rescuer | Follows, takes the other end of the stretcher |
| `LandCase` | added to every resident of a land mission | One person's way to safety: found, checked, treated, led / supported / on the stretcher, loaded, given over, registered |
| `Obstacle`: `KitchenFire`, `LiftTarget`, `HandRubble` | in the scene | What stands between the crew and somebody. `holds` names the residents behind it |
| `Listening` | `LandMission.Listening` | The call, who answers, how clearly, and the line on screen; `ListenArc` draws the arc |
| `Helpers`, `Neighbour` | in the scene, three pairs | What the neighbours can be asked for, and how they walk, carry and step aside |
| `RescueVehicle` with `FireHose` or `LiftArm` | prefabs in `Assets/Prefabs/Vehicles` | Driving, seats, the vehicle's tool, and the reset: offered after 8 s without moving, or 30 s of going back and forth inside 10 m |
| `HandoverPoint` | hall, field, street's end | Takes one tag each: yellow, green, red |
| `Aftershock` | on the RescueManager's object | Warning 8 s before, shock at 420 s for 10 s, on mission time. The one place that decides the shake |
| `Crumble`, `LooseDebris`, `Sway` | in the street | What the shock brings down (it waits while anybody is under it), what falls now and then, what swings |
| `ClosedStreet` | on the wall that closes P. Barabat Street | Which part of the street a place is on, and where a vehicle has to go round |
| `OpenGround` | static | Where nothing can fall on somebody. The scene builder and the game use the same test |
| `TagCheck`, `TagPanel` | made while somebody is checked | The three signs, then the three tags |
| `CrewDecisions` | `LandMission.Decisions` | What the report's DECISIONS section is written from |
| `QuakeAtmosphere` | in the scene | Sun, sky and fog of the *Earthquake* look; makes the next two |
| `QuakeFilter` | made as the scene starts | The picture's filter, three volumes over the player's COLOR look: *Dusty air* (always), *Dust wave* (while one hangs), *Aftershock* (as hard as it shakes) |
| `QuakeAir` | made as the scene starts | Ash that drifts, haze along the streets; in the shock grit from the eaves and dust out of the road; birds fly up at the warning |
| `QuakeFx`, `QuakeSounds` | made when first needed; in the scene | Pooled dust and steam, sounds |

Shared with the flood, with a branch for land: `Survivor`, `SurvivorCondition`, `Roster`, `ScoreSheet`, `AfterActionReport`, `GameHud`, `TouchControls`, `HudShortPrompt`, `LiveWireZone` (`onLand`).
The mission is data: `Assets/Resources/Maps/MabuhayEarthquakeMission.asset`, chosen by `MapChoice.QuakeId`.

## Controls

The flood's buttons, and three for the tags (1, 2 and 3 on the keyboard), shown only while a tag is given. The big one is named after what it does at that moment, with its icon: RIDE, GET OUT, CHECK, TREAT, LEAD, HOLD, CARRY, KALSO,
LOAD, RELEASE, HAND OVER, RESET, COVER, ASK, CLEAR. With nothing to do it is pale and says ACTION. Tap it, or hold it until the bar is full; on touch, a prompt that would only repeat the lit button is hidden. The names and icons are
one table, `HudShortPrompt.Buttons`, matched on the action's text; a new action needs a line there. The joystick says WALK or DRIVE. In a vehicle the THROW button is HOSE (hold, and drag to
aim) or LIFT (hold); on foot with nobody along it is CALL, and beside somebody just tagged CHECK. POWER CUT asks for the line to be cut. On the keyboard: E, T and C.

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
| Listening distances, what the neighbours do | the numbers at the top of `Listening`, `Helpers`, `HandRubble` |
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

## Checking somebody, and the tag

Everybody who is hurt is judged by the player. CHECK brings up three signs, one a second, beside the person: do they walk, how do they breathe, do they answer. Then three buttons: GREEN, YELLOW, RED, each with
its shape. The rule stands above them. Nothing names the right tag. Walking off leaves the check, and nothing is lost. Until they are moved, the THROW button says CHECK and the tag can be changed.
Who is not hurt still gets GREEN at once.

Whoever gets out on their feet walks round the vehicle to a place of their own at the station and is written down there, after 10 s at the latest wherever they are (`LandCase.WalkIn`).

A wrong tag never harms anybody: the staff look again at the handover (8 s, `HandoverPoint.RecheckSeconds`), the bonus for that person is lost, and the report says what the signs were. The signs' words are in
`EarthquakeMissionBuilder.Signs`; they follow the person's condition, so somebody who got worse shows it. The rule is a **simplified START**: no pulse, no counting, nothing of the version for children.

## Lifting in steps

The wall on Dodong goes up in three steps (`LiftTarget.Steps`). The Kalso first; the partner stays at the wall to set the blocks. Hold LIFT, let go inside the green mark on the bar: a block goes in and the wall rests on it.
Let go early and it comes down softly. Hold too long and it slips back onto the last block: Dodong loses 5 % of his condition, and the report counts it. While the ground shakes it stays where it is.
The slab and the tree, with nobody under them, still go in one lift.

## Taking cover

From the warning (8 s before) until it stops, the big button is COVER, hold it. A green ring marks the nearest open ground, with its distance: at least 2.5 m from walls, poles, wires and everything that will come
down, and never more than 18 m away on foot. The banner says GO TO OPEN GROUND until they are there, then TAKE COVER. The builder works these places out, marks them in `LandMission.openGround` and names every gap with `!!`. The partner and whoever walks along get down too; the stretcher is set
down first. Afterwards everything goes on as it was. At the wheel: stop in the open and stay inside.

On their feet, or covering beside a wall, for more than a second and a half: the player is thrown off their feet, and the report has a mark. Nobody loses condition for it.

**The closed street.** The aftershock brings a wall down across P. Barabat Street (`QuakeRoute.Closed`). People get past on the far side, vehicles do not: the radio says so, a marker over the rubble too, the minimap has a cross, and the markers lead round
by the other end. It waits while anybody is under it. All three vehicles get out of the part with the evacuation area in under 30 s (tested).

## Calling and listening

Those nobody can see have no marker of their own. Where the radio knows only that somebody is there, the map shows a search circle (25 m) round a place that is not quite theirs. CALL (the THROW button, on foot with free hands):
the crew calls, the partner holds up a fist, everything else goes quiet, and for 6 s the player stands still. The nearest one not found yet knocks. Moving ends it; the next call can be made after 8 s.

| How far | What is told |
|---|---|
| up to 60 m | "(knocking, left, faint)": only ahead, right, behind or left |
| up to 35 m | "clear", and the arc round the crew points at them |
| up to 15 m | They are found, also behind a wall |

The line and the arc always show, with sound and subtitles off as well, so the game never has to be heard. The arc does not pulse. Children answer only from nearby (`ResidentSpec.answersWithin`). Whoever cannot be found this way
is still found by walking up to them, and RADIO makes the nearest circle smaller (10 m), so nobody can stay lost. The numbers are at the top of `Listening`.

## The neighbours

Three pairs stand by, in Espiritu Street, A. Laurora Street and the lane at the school (`QuakeRoute.Helpers`). Within 25 m they wave if there is something they can do; within 8 m the big button is ASK. One thing at a time:

- **Carry** the stretcher to an ambulance that is parked up to 40 m away. Dodong may be taken up with it that far off when a pair is near; otherwise it has to be close.
- **Guide** somebody with a green tag to the evacuation area.
- **Clear** light rubble by hand: the gate before Mila (`HandRubble`), 4 s instead of the crew's 10. What is taken away stays away.

They have no training, so they say no near a live line, a fire, the wall on Dodong before it is on its blocks, and while the ground shakes ("Delikado diyan. After you, Ate."). In the aftershock they get down and go on afterwards.
If the way is blocked for 3 s, or the ambulance has filled up when they reach it, they set the person down there, and the message, the marker and the roster say where. They make room for a vehicle. Asking costs nothing and scores nothing; the banner and the report thank them.
The mission can be finished without them (the bot plays it both ways).

**With nothing to do** neighbours live a little (`Neighbour`, in the fire too). Who has no part in anything strolls: up to `roams` metres (4; 0 = stays) from their place, along the sidewalk or up to a friend, and
back. Two who stand within 2.6 m of each other turn round and talk in turns; that includes the pairs and the fire's crowd, who otherwise stay where they are. They look at vehicles, the crew and the fire, and step aside for
the crew. They never go within 2.4 m of the middle of a street vehicles use, into a doorway, under a roof, or near a case, a job, a live line or anything that can fall (`CanWalk`, `IsFit`). A job, a vehicle, CALL and the
shaking all come first, and beyond 40 m from the player they stand still.

## What the crew wears

Scenes and code always say C21 to C24. `CharacterLibrary.Dressed` gives them the outfit of the mission: C31 to C34 after an earthquake, C35 to C38 at a fire. Use `FindFor(id)` for the crew of a mission and in the loadout, and plain
`Find(id)` where it must be the flood's (the menu's film, the flood's intro, the boat).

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
`RuinCutterTests`, `DrawBudgetTests`, `VisualCaptureTests.Earthquake_views`, `Earthquake_decisions`, `Earthquake_cover`, `Earthquake_people` (pictures of each mechanic). The bot (`QuakeBot`) plays the whole mission through the on-screen controls; run
`The_bot_saves_all_ten_with_a_minute_to_spare` by name, alone: once with the neighbours (`True`), once without (`False`); in a command-line filter escape the brackets. It leaves its account in `Temp/QuakeBot/log.txt`.
