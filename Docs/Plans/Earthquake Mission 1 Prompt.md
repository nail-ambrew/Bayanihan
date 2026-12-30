# Build Earthquake Mission 1: Unang Yanig (Easy)

You are the lead session on **Bayanihan: Disaster Rescue Game** (`Game/`, Unity 6000.3.9f1, URP). Build the first earthquake
mission from start to finish: playable from the main menu, on a phone and on a computer, tested, and looking like a barangay
that has just been through an earthquake.

Read first: `CLAUDE.md`, `Docs/ART_BIBLE.md`, `Docs/Systems/Rescue Flow.md`, `Docs/Systems/Map and Props.md`,
`Docs/Workflows/Running Tests.md`, `Docs/Workflows/Visual Captures.md`. Facts below were checked against the project on
24 December 2026. If the code disagrees with this file, trust the code and log the difference.

---

## 1. Work without confirmation

The owner has approved this whole task. **Do not ask questions, do not wait for approval between phases, and do not stop at a plan.**

- When something is unclear, take the simplest choice that fits this file, write it in `Docs/DECISIONS.md` with the reason, and go on.
- When something fails, find the cause and fix it. If an approach fails twice, use a simpler one that still meets the acceptance check, and log it.
- Keep `Docs/Plans/Earthquake Mission 1 Progress.md` up to date after every phase: done, next, open problems. If the session is
  interrupted, read it and carry on from there.
- Commit at the end of each phase, one subject per commit.

**Already approved** (these replace "Ask first" in `CLAUDE.md`, for this mission only): new mission flow, on-foot and vehicle controls,
new HUD states, new loadout items, scoring additions, a new scene in Build Settings, removing flood objects from the *new* scene, and
rubble, fallen trees, wires and vehicles on Bagumbayan and A. Mapalad Streets *in the new scene*.

**Not part of this task. Skip these, do not ask about them:** pushing, pull requests, merging, rewriting history, checking in to Unity Version
Control, deleting existing assets, buying or downloading anything, adding packages, signing in to any account, opening the Account scene,
changing `HQ/`.

**Before you start:** the working tree has many uncommitted changes on `visual-overhaul` (rescue flow, touch controls, HUD, materials).
Create the branch `earthquake-mission-1` from the current HEAD and put all of that in a first commit of its own, *Snapshot: uncommitted work
before Earthquake Mission 1*. Then run the EditMode tests once and note any that already fail, so they are not blamed on this work.

---

## 2. What the player experiences

The shaking has just stopped. Tan dust hangs over Barangay Mabuhay, two smoke columns lean in the wind, houses are cracked, tilted or down, and
cables hang from the poles. The player is **a rescuer on foot** outside the Barangay Hall. There is no boat and no flood. Three vehicles are
parked there: an ambulance, a fire truck and a tractor. A partner rescuer follows on foot.

Ten residents from five households wait along the street, further and further from the hall. The player runs, assesses, treats, escorts, drives,
puts out a fire, clears a road and lifts a wall. At 240 seconds an aftershock hits. The clock is 600 seconds.

**It succeeds when** the vehicles have to be used in a sensible order, triage matters, and a player who comes from the flood mission feels it is a
different disaster in the first five seconds.

---

## 3. Design (from the team's manuscript: keep these values)

| Setting | Value |
|---|---|
| Quake strength | 0.5 on a 0 to 1 scale (moderate, magnitude 6.2) |
| Time limit | 600 s |
| Aftershock | One, scripted, at 240 s of mission time. All vehicles pause for 10 s |
| Residents | 10, in 5 households |
| Evacuation field | The open ground beside the hall. Green tags go here |
| Field Medical Station | The Barangay Hall. Yellow tags go here |
| Hospital | By ambulance through the street's exit past the hall. Red tags go here |

### Vehicles

| Vehicle | Role | Limit |
|---|---|---|
| Ambulance | Takes injured residents to the Field Medical Station or the hospital | Two patients a trip. Cannot pass debris |
| Fire truck | Puts out fires | Limited water tank. Slow on damaged roads |
| Tractor | Clears blocked roads, lifts walls and slabs | Slowest. Cannot lift during an aftershock |

The manuscript also gives the fire truck a ladder and foam. No resident in Mission 1 needs them: leave them for Mission 2.

### Loadout: pack 4 of 6

| Item | Use |
|---|---|
| Botika (First-Aid Kit) | Treats the injured and slows their timer |
| Stretcher | Needed to load critical residents into the ambulance |
| Kalso (Wedge) | Cribbing blocks that hold debris still while the tractor lifts |
| Radyo (Radio) | Has the power cut on a downed line; confirms a hospital slot |
| Flashlight | Residents are spotted from further away. Mainly for Mission 2 |
| Liyabe (Wrench) | Shuts gas valves. No use in Mission 1, and Dispatch says so: "No gas mains reported" |

Recommended pack: Botika, Stretcher, Kalso, Radyo. It reaches all ten. A missing item locks out the residents who need it, and the prompt says which item is missing.

### Residents

| Household | Resident | Station | Situation | Vehicles | Items | Start condition | Tag at start |
|---|---|---|---|---|---|---|---|
| Garcia | Nico (child) | Near the hall, by the court | Unhurt, frightened | On foot | None | 1.00 | Green |
| Garcia | Rosing (elder) | Near the hall, at home | Sprained ankle | Ambulance | Botika | 1.00 | Yellow |
| Flores | Nida | Station 1, her sari-sari store | Minor cuts | On foot | Botika | 1.00 | Green |
| Mendoza | Lorna | Station 1, at home | LPG fire in the kitchen blocks the exit | Fire truck | None | 1.00 | Green |
| Mendoza | Ella (infant) | With Lorna | Same fire | Fire truck | None | 0.90 | Yellow |
| Ramos | Ben (elder) | Station 2 | Door jammed by debris | Tractor | None | 1.00 | Green |
| Ramos | Kiko (teen) | With Ben | Broken arm | Ambulance | Botika | 0.85 | Yellow |
| Castillo | Mila | Station 3, at home | Pregnant, slightly injured | Ambulance | Botika | 0.85 | Yellow |
| Castillo | Dodong | Station 3 | Leg pinned under a hollow-block wall | Tractor, ambulance | Kalso, Stretcher | 0.35 | Red |
| Flores | Tonyo | Far end | Head wound; road blocked by a fallen tree and a live line | Tractor, ambulance | Radyo, Stretcher, Botika | 0.50 | Red |

Five residents need the ambulance, so a full rescue takes three trips. The tags come from the existing `RescueRules.Urgency` with these start conditions; check that with a test.

Details the table leaves open, decided here:
- **Kiko is behind Ben's door**, so the tractor frees both.
- **Ella has no model of her own.** Lorna carries her as a small wrapped bundle, made in code. Ella still has her own record, tag and score. They move together and go where the more urgent of the two tags says.
- **Mila** uses an adult model. Her card says "Pregnant". Do not reshape a body.
- **Anybody who goes critical** (condition 0) also needs the Stretcher. Nobody dies.

---

## 4. Where it takes place

**Map: Barangay Mabuhay.** Use Bagumbayan Street (`w668009058`) and the start of A. Mapalad Street (`w145889435`), the flood mission's streets.

**The manuscript is mirrored.** It puts the hall at the west end with residents to the east, which was the Manila map. On Mabuhay the hall is near the
street's east end and the flood residents are west of it. So keep every distance and the order, and swap the directions: residents are spread **west**, and
the hospital exit is the street's **east** end, which is also the side the real hospital is on. In-game text says "past the hall" and street names, never "east end" or "west exit".

Positions in metres of road from the hall's front (the hall is at about s = 127 on Bagumbayan; the street's corner is at about s = 24):

| Place | Where |
|---|---|
| Hall, desk, Field Medical Station, parked vehicles | 0 |
| Rosing | About 15 to 20 m from the hall, on the south side |
| Station 1 (Nida, Lorna and Ella) | About 45 m west, south side of Bagumbayan |
| Station 2 (Ben, Kiko) | About 90 m west |
| Station 3 (Mila, Dodong) | About 127 m, where Bagumbayan meets A. Mapalad |
| Far end (Tonyo) | About 45 to 60 m into the **east** lane of A. Mapalad. Not the west fork: it is too close to the map's edge |
| Evacuation field, Nico | The court at layout (74.7, 25.4), about 80 m east of the hall, and the open ground at its street side |
| Hospital exit | The east end of Bagumbayan, about 88 m past the hall |

Move a station up to 15 m to suit the houses that stand there. Compute positions from the layout with the `Street` helper in `MabuhayLevelBuilder`; no typed world coordinates.

**Protected land, and this is easy to break.** Macaria Business Center's outline runs only 3 to 4 m north of Bagumbayan's centre line, so *the whole north
side of the street is protected*, along with WalterMart. In the new scene too: nothing placed, moved, ruined or removed there. The one exception is loose
mission objects on the carriageway itself, up to the north kerb. All ruined houses, rubble heaps and camps go on the **south** side and along A. Mapalad.
The dust, light and smoke in the distance may pass over the protected areas.

---

## 5. Architecture

Add the earthquake beside the flood mission. **The flood mission must play, look and score exactly as before.**

- New runtime code goes in `Assets/Scripts/Earthquake/`, editor code in `Assets/Scripts/Editor/Earthquake/`, in the existing assemblies.
- **New scene** `Assets/Scenes/Maps/MabuhayEarthquake.unity`, made by a builder: **Bayanihan > Earthquake > Build Mission 1 Scene**. It opens the finished
  `MabuhayGameplay` scene, saves it *as* the new scene, removes the flood, ruins the street, places the mission, bakes the NavMesh and saves. It never saves
  over `MabuhayGameplay.unity`. Running it twice gives the same result.
- `MabuhayGameplay.unity` is 60 MB of text and GitHub refuses files over 100 MB. In the new scene, drop houses, plants and props more than about 200 m from
  the route (never landmarks or anything in the protected areas) and let the dust hide the edge. Aim for under 40 MB.

**What to reuse:** `RescueManager` (its boat is optional), `Roster`, `ScoreSheet`, `RescueRules`, `SurvivorCondition`, `RegistrationDesk`, `RescueBanner`,
`AfterActionReport`, `GameHud`, `TouchControls`, `UiKit`, `UiTheme`, `InputHelper`, `CharacterRig`, `CharacterAnimator`, `Plume`, `LightLook`, `ProceduralArt`,
`FlashLimiter`, `CharacterSkin`, and the existing prefabs named in section 7.

**Do not** stretch `SimpleBoat`, `PlayerRescuer` or `EvacuationCenter` to cover land. Write `FootRescuer`, `RescueVehicle` and `HandoverPoint`, and share small helpers.
Where shared code assumes a boat or water (`GameHud`, `TouchControls`, `Survivor`, `SurvivorVisual`, `ResidentSpawner`, `AfterActionReport`, `MissionCompleteScreen`, `ResidentCalls`), add a clean branch for land.

### Traps in this codebase

1. `MissionDefinition.LoadShipped()` returns the **first** asset in `Resources/Missions`. Put the new asset at `Resources/Maps/MabuhayEarthquakeMission.asset`.
2. Enums are saved as numbers. Add new values to `Situation`, `Need`, `RescueItemId` and `TouchAction` **after** the existing ones (`TouchAction.Count` stays last) and never reorder.
3. `RescueItems.All`, `DisplayOrder` and `Suggested` are the flood's six items. Give each mission its own item list, recommended pack and descriptions; the flood keeps its own.
4. `LoadoutScreen.Start` always calls `MapChoice.Select(MapChoice.Selected.id)`, and `MapChoice.All` draws the Mabuhay/Manila buttons. PLAY must remember which mission was
   picked. Make the earthquake map findable but not in that selector, hide the selector for it, and make sure that choosing Flood afterwards goes back to the flood.
5. `PlaySelectionTests` uses *Earthquake Mission 1* as its example of a blank mission. Point that check at Earthquake Mission 2.
6. `MissionCatalogueBuilder` writes the mission cards. Change it there and run it; do not edit the assets by hand. Mission 2 stays a placeholder.
7. `IntroFlow` plays the flood film by scene name. It must not play here.
8. Ground on the route is at y = -1 and falls away to the east. Sample the height; do not assume 0.
9. Plants were left out wherever the flood hid the ground, so the dry street will look bare. Dress it.
10. The mud line on walls follows the wetness value. The Earthquake look has wetness 0; make sure no water, rain, rain sound or flood current is left.
11. The levee at the map's edge looks wrong in a dry barangay. Keep it out of sight behind houses and dust.
12. `SafetyRecord` and the report speak of hulls, swims and lines. Give the earthquake its own wording.

---

## 6. Gameplay

### On foot
- `FootRescuer`: walk 2 m/s, run 4.5 m/s (a full push of the joystick runs), capsule on the ground, steps up to 0.4 m, slides off steep rubble. Never falls through or gets wedged.
- Third-person camera behind the rescuer, reusing the look speed, smoothing, FIELD OF VIEW and wall-avoidance the swimmer has. Same rescuer body and vest.
- The model has only idle, walk, float and swim clips. Run is the walk clip played faster with a small lean. Kneel, carry and support are bone poses added to `CharacterPoses` like the ones there.
- **The partner** follows on the NavMesh, takes the other end of the stretcher, and rides along in vehicles. If it falls more than 25 m behind and is off screen, move it near the player.

### Controls: the existing buttons, no new screens

| Button | On foot | In a vehicle |
|---|---|---|
| Joystick / WASD | Walk, run | Steer, throttle, reverse |
| RESCUE / E | Assess, treat, escort, load, place the wedge, get in. Hold where it takes time | Get out (only when stopped) |
| THROW slot / T | Hidden | HOSE in the fire truck, LIFT in the tractor. Hold |
| CUT / C | Radio for the power cut | Same |
| RADIO / Q | Nearest resident not yet found | Same |
| LIGHT / F | Flashlight | Headlights |

Prompts say one clear thing at a time and name the button being used. HUD words stay short, as the team wants: icon and one word.

### Vehicles
Sources in `../Source Assets/Vehicle/`:

| File | Size (W x H x L) | Notes |
|---|---|---|
| `ambulance_exterior.glb` | 2.35 x 2.58 x 5.66 m, 6,150 tris | Separate wheels, doors, light bars, `Seat_Driver`. Drop `Collider_Body`'s renderer |
| `firetruck_exterior.glb` | 3.03 x 3.67 x 10.54 m, 9,408 tris, 161 meshes | `Steer_FL/FR`, wheels, `WaterCannon_Pivot`, ladder parts, light bar, `Seat_Driver` |
| `rescue_excavator_exterior.glb` | 3.2 x 4.35 x 9.25 m, 9,142 tris, 160 meshes | **This is the TRACTOR.** Moving `Upper_Body`, `Boom`, `Stick`, `Bucket`, `Hydraulic_Thumb`, `Dozer_Blade`; `COL_*` shapes; `Seat_Operator`; `Exit_Point_L`; an `Attachment_Library` (grapple, lift hook); and a `Debris_Library` (slabs, bricks, beams, a tree trunk, a car shell, a rubble pile) |
| `ambulance_interior_fpv.glb` | | Use only its `Stretcher` mesh, as the carried stretcher |

- Copy them to `Assets/3D Models/Vehicles` and make prefabs with an importer in the style of the others. The camera is third person, so do not import the other interiors.
- **Merge the still parts of each vehicle by material**, keeping only what moves separate. Unmerged, one fire truck costs more draw calls than a phone can spare. Target at most 15 a vehicle on Low.
  Take the two libraries out of the tractor and make them separate prefabs. If a model is over the bible's 8,000 triangles, log it as an approved exception and add a lower LOD.
- Log all of them in `Docs/ASSET_CREDITS.md`: written by three.js's exporter, author not recorded.
- `RescueVehicle` is a simple, forgiving rigidbody with four ground rays. Top speeds: ambulance 9 m/s, fire truck 7 (4 on damaged road), tractor 3. Wheels and tracks turn. Nothing flips; one that tilts too far rights itself.
- **The street is about 6 m wide and the fire truck is 10.5 m long**, so it cannot turn round there. Let kerbs and sidewalks be driven on, give the ambulance a turning circle that fits, park the fire truck
  facing west, let the tractor turn on the spot, and leave a passing place at each station.
- **Never stuck:** a vehicle wedged for 8 s offers "Hold RESCUE to reset" and is put back on the nearest clear road. A parked vehicle can never seal the street.
- The driver sits visibly in the seat. Light bars flash through `FlashLimiter`, steady with Reduce Motion. The siren fades down after 5 s.

### How each rescue goes
1. **Nico, Nida (on foot).** Reach them, assess, treat Nida, escort. They walk with the player on the NavMesh. Once within 20 m of the hall or the field a volunteer waves them in and they finish the walk alone.
2. **Rosing, Mila, Kiko (ambulance).** Treat, support them to the ambulance's rear doors (it must be within 12 m and stopped), hold to load.
3. **Lorna and Ella.** Smoke and flames in the kitchen doorway. Park the fire truck within 15 m, hold HOSE and aim. The fire needs about 8 s of water on it and grows back slowly if left. The tank holds 25 s and refills
   beside the hydrant at the hall. When it is out, Lorna comes to the door with Ella and can be escorted.
4. **Ben and Kiko.** A slab and a beam lie across the door. LIFT with the tractor (4 s), the piece is set down at the side, the door opens, both come out.
5. **Dodong.** On foot, place the Kalso (hold 2 s). Only then does the wall take a LIFT (4 s). Then the Stretcher: the player and the partner carry him.
6. **Tonyo.** Radio for the power cut (10 s, as in the flood mission). When the line is dead, the tractor lifts the tree aside and the ambulance can get through. Treat, Stretcher, load.

The game decides the lift: the player drives up, a frame on the target turns green when in reach, and the arm moves by itself while the button is held. It must look right: bucket or grapple on the piece, the piece swinging
with it, dust coming off, and a clear thud when it is set down. Letting go lowers it.

**Where people go** is set by their tag when the crew first reaches them: Red to the hospital exit, Yellow to the Field Medical Station, Green to the evacuation field. Yellow or Green may go in the ambulance if there is room.
At the hospital exit the crew hands over at once with the Radyo; without it the hospital has not confirmed a slot, and they wait 8 s.
A resident counts and scores only when **registered**, as in the flood mission: at the hall's desk, by the marshal at the field, or by the hospital crew at the exit. Then they walk or are carried in, and the banner celebrates them.

### Condition: starting values, to be tuned by play

Loss per minute, before the existing factors for child, elder and injured: outdoors 0.02, at home 0.03, smoke or fire 0.10, behind debris 0.04, pinned or cut off 0.05. In reach of the live line x 2. After Botika x 0.35. No loss once loaded or escorted.
Untouched, Dodong goes critical at about 420 s and Tonyo at about 400 s.

### The aftershock
- **At 235 s:** a warning. Birds go up, dogs bark, dust trickles from cracks, a low rumble, and the radio says "Aftershock! Stop and hold on!"
- **At 240 s, 10 s long:** all vehicles stop and cannot be driven, the tractor cannot lift (a load already up stays held), hanging wires and signs swing, small debris falls, and the camera shakes. The on-foot rescuer
  slows to a brace. Prompt: "DUCK, COVER, HOLD".
- **It changes something:** one tilted house finishes collapsing, one wall falls into the street and one new smoke column starts. These are fixed, prepared events. They leave at least 4 m of clear road and never cut anybody off.
- After it, a dust wave thins out over about 20 s.
- `CutsceneHold`, pause and the end of the mission all hold or cancel it properly. Restart resets it.

### Falling debris and safety marks
- Between shocks, now and then, a loose piece falls from a damaged house: a hollow block, a roof sheet, a bit of eave. Dust trickles for 1 s first. It only happens within 40 m of the player and never onto a resident or a spot where the player has to stand still.
- If one hits the player: a 1 s stumble and a mark in the report. A vehicle: a thud and a mark. Nobody dies, nobody loses condition.
- The clean-run bonus needs none of: hits by debris, hard vehicle strikes, shocks from the line, moving a resident without treating them first.

### Score, end, report
Use `ScoreSheet` and `RescueRules` as they are: points by tag, the household bonus, priority and clean run. The end screen shows Time Taken, Survivors Saved, Areas Cleared and Supplies Used. The full report says how each person came in
(on foot, ambulance, stretcher) or why not, which vehicle freed them, and what each packed item was used for. End it with one line of real advice, for example "During shaking: duck, cover and hold. Aftershocks can bring down what is already cracked."

### Text
Title: *Unang Yanig · The First Tremor*. Write the briefing (about 200 characters), dispatch reports, prompts, tips and report lines in the flood mission's voice: plain English with the Filipino item names. Add loading tips that are true to this mission,
and show a mission only the tips that fit it. All the radio's lines have subtitles. There are no recorded voices for these residents: use short on-screen calls and list the voices as a placeholder.

---

## 7. Look: this must be a full change of mood

Follow the art bible. Reserved colours stay reserved: people, danger, objectives and safety are the brightest things. Nobody dies: **no bodies, blood or gore**.

### Air and light
- Use the ready-made **Earthquake** `LightLook` (pale, dusty sun, hazy white sky, tan fog). `TyphoonWeather` is not in this scene: write a small `QuakeAtmosphere` that sets the sky, sun, fog and shader globals and undoes them when the scene closes.
- Tan haze with the light behind it, thicker near fresh collapses. A resident at 40 m must still be found within two seconds.
- Slow dust motes near the camera on Medium and High.

### Ruined houses
There are no ruined models in the project. Build a **ruin kit** in the editor: **Bayanihan > Earthquake > Build Ruin Kit** takes the house models that stand along the route and saves damaged prefabs in `Assets/Prefabs/Ruins`.

| Grade | What it looks like | Share within 60 m of the route |
|---|---|---|
| 1, cracked | Diagonal cracks from windows and doors, fallen plaster showing hollow block, broken panes, a bent gutter, a slipped roof sheet | About 45% |
| 2, broken | A corner, a wall or half the roof gone. Inside: floor slab, back wall, a few plain pieces of furniture. Rubble at its foot | About 25% |
| 3, collapsed | Leaning over 8 to 15 degrees, a soft ground floor crushed under the upper one, or down to a heap with the roof on top | About 12% |
| 0, standing | Untouched, with dust on it | The rest |

- Cut the real house meshes along uneven planes and throw away what falls. The houses are thin shells: give cut walls a thickness and inner faces, so no hole shows the world through the back of a wall.
- Broken edges show hollow-block courses and bent reinforcing bars. One shared broken-concrete material for the whole kit.
- At least 24 different ruins, never the same one twice within 25 m. No more than two grade 3 houses side by side.
- Neighbours tell one story: a collapsed house has cracked neighbours, and its rubble lies in the direction it fell.
- Budget: 1,200 triangles for a ruined row house, 7,000 for a street model, 500 for a rubble skirt. LODs and cull distances like the other houses.
- Every solid part has a collider of the shape drawn.
- Bagumbayan's south side has few houses close to the street. If the ruins look thin there, stand extra ruined houses on free ground on that side, clear of the hall and the protected strip.
- The six houses in the mission (Rosing's, Nida's store, Lorna's, Ben's, Mila's and the one by Dodong) are set pieces: make each one readable, with a clear door and a clear reason why somebody is stuck.
- The Barangay Hall stands, with light cracks only: it is the safe place.

### The street
Use what exists before making anything: `RoadKit/Damage` (cracks, potholes), `Concrete_Rubble_A/B`, `Concrete_BlockStack_*`, `RoofSheet_01` to `10`, `Barrier_Sawhorse`, `TrafficCone`, `FireHydrant`, `Pole_Utility_*`, `Wire_Span_*`, the jeepneys, the `Person_*` prefabs and the tractor's `Debris_Library`.
- Cracked road, a lifted slab or two (never over 0.2 m on the way through), poles leaning, cables sagging, fallen compound walls, a jeepney under a fallen wall, spilled pots and goods outside the store, a dropped slipper, a stopped tricycle if one can be made simply.
- **By the hall:** desk, two tents, a triage mat, water jugs, a hand-painted sign *FIELD MEDICAL STATION*, the hydrant, the parked vehicles. **At the field:** mats, tarps, neighbours sitting together, a marshal, a sign *EVACUATION AREA*.
- Neighbours watch from a safe distance and look at the player going by. One helps clear rubble by hand: this is bayanihan.

### Effects
- **Smoke:** `Plume` for Lorna's kitchen, two tall columns on the skyline, small wisps from rubble. **Dust:** at collapses, under a moving lift, behind vehicles on broken road.
- **Fire:** flames in the art bible's danger colour with a flickering light, hissing to white steam under the hose.
- **Water:** the hose as an arc with splash and mist.
- **Falling debris:** small tumbling pieces from a pool, with a puff and a bounce.
- **Downed line:** make a dry version of `LiveWireZone`'s cable, sparks and danger ring that lies on the ground, seen from 25 m.
- **Shake:** one place decides it. Off with Reduce Motion, where the aftershock shows as swinging wires, falling dust and the prompt.
- Every effect is pooled, has a Low version, and stops when nobody is near. Overdraw is what hurts phones: at most three large plumes on screen on Low.

### Sound
Reuse `Sfx_Collapse`, `Sfx_Creak`, `Sfx_DogBark` and `Sfx_PowerOut` from the intro. Generate the rest in the project (rumble, engines, siren, hose, fire, footsteps, debris), send them through `Bayanihan.mixer`, and list them as placeholders. No rain, wind-storm or thunder.

---

## 8. HUD
- The BOAT chip becomes the vehicle being driven: AMBULANCE 1/2, TRUCK with the water left, TRACTOR. On foot it shows the ambulance's load. Icons: draw simple ones in the Figma icons' style and list them as placeholders.
- `icon_stretcher`, `icon_wedge` and `icon_wrench` already exist in `Assets/UI/Figma/HUD`. The loadout cards and the packing stage need these three items as well.
- Resident cards, roster and minimap work as before. A card also shows the vehicle needed. The minimap shows the vehicles, the field, the medical station and the exit.
- Markers point to where the people on board or in tow must go, by tag.
- The aftershock warning is a banner with an icon and words, not only colour.
- Check a 20:9 phone with a notch, 16:9, and left-handed controls. Nothing may overlap.

---

## 9. Phases and what each must pass

Do them in order. Each ends with: compiles, no new Console errors or warnings, its tests pass, pictures looked at where something can be seen, notes updated, committed.

| # | Phase | Passes when |
|---|---|---|
| 1 | **Data and flow.** Enums, item lists, mission asset, catalogue, map choice, loadout for this mission | PLAY > Offline > Earthquake > Mission 1 > Loadout > LAUNCH opens the new scene; Flood still opens the flood; Mission 2 is still blank |
| 2 | **Dry scene.** The builder, flood removed, look, NavMesh, dressed ground | No water, rain or boat left; dry NavMesh joins every station, the hall, the field and the exit; scene under its size limit |
| 3 | **On foot.** Rescuer, camera, partner, controls | Run the whole route by touch and by keyboard without getting stuck |
| 4 | **Vehicles.** Import, merge, driving, getting in and out, reset | Each drives from the hall to its furthest job and back |
| 5 | **Rescues.** Hazards, lift, fire, power cut, stretcher, escort, handover, score, report | Each of the ten can be saved; each missing item locks out exactly the residents in section 3 |
| 6 | **Ruins and street.** Ruin kit, set pieces, camps | Three grades clearly different in pictures; protected areas unchanged |
| 7 | **Aftershock and effects.** Shocks, falling debris, smoke, dust, sound | On time, 10 s, pauses vehicles, seals nobody off, calm with Reduce Motion |
| 8 | **HUD, text, balance.** | The bot saves all ten with at least 60 s left |
| 9 | **Performance and final checks.** | Section 10 |

Use the project's agents for work that can run beside yours and for reviews (`art-reviewer` for the look, `qa-tester` for tests). The reviewer is never the one who made the thing. Only you change scenes, drive the Editor and commit.

If the bot cannot save all ten in time, change in this order: parking spots and station positions, speeds, hold times, loss rates. Leave 600 s, 240 s, 10 s, two patients and the item rules as they are.

---

## 10. Final checks

**Tests to add**
- EditMode: the mission asset matches section 3 (ten residents, five households, needs, tags at start, times); the recommended pack reaches all ten; each missing item locks out the right people; old enum numbers are unchanged; the flood's items, mission and pack are unchanged; ruin prefabs are inside budget.
- PlayMode: menu to mission; no water or boat; walking; each vehicle's drive, entry, exit and reset; the ambulance takes two and not three; debris stops the ambulance; the fire goes out and the tank empties; no lift without the Kalso or during the aftershock; the live line; where each tag goes; registration and score;
  the aftershock's time, pause and pause-menu behaviour; every resident still reachable after it; Reduce Motion; restart and retry; WalterMart and Macaria unchanged; draw budgets beside every resident.
- A bot that plays the whole mission through the real inputs, in the style of `MissionBot`. Run it alone, not beside another Unity run.

**Then**
- Run the whole EditMode and PlayMode suites. The flood mission's bot must still save all ten.
- Stay inside the art bible's budgets on High, Medium and Low (Low: 200,000 triangles, 600 draw calls), also during the aftershock with all three vehicles on screen.
- Add fixed views for this scene to `VisualCaptureTests` (hall, each station, the far end, the aftershock, a phone HUD); do not move the old ones. Look at every picture and fix the five weakest things. Do that twice.
- Make an Android development build in `../Builds` if the build support is there. Do not commit it. Say plainly that frame times on a real phone are not measured.
- Docs: a new `Docs/Systems/Earthquake Mission.md` (how it works, how to rebuild, what to tune); update `Docs/Home.md`, `Overview.md`, `UI and Settings.md`, `Audio.md`, `ASSET_CREDITS.md`, `DECISIONS.md`, `Game/README.md`, and in `CLAUDE.md` move Earthquake Mission 1 out of *Not built yet* (Mission 2, fire and multiplayer stay there).

**Not in this task:** Earthquake Mission 2, night, gas leaks, the fire truck's ladder and foam, fire missions, multiplayer, an earthquake cutscene, first-person driving.

---

## 11. Final report

Short and honest, for someone who did not watch:
1. What can be played now, and how to start it.
2. Test results as numbers, and anything that fails or was not run.
3. Triangles and draw calls against the budgets.
4. Every placeholder.
5. Decisions the owner should look at, most important first.
6. What to try first in a play-through, and what the bot cannot judge.

Never call something working that was not run. Begin now with section 1, *Before you start*, and continue through phase 9 without stopping for confirmation.
