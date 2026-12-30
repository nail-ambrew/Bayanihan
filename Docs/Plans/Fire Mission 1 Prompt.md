# Build Fire Mission 1: First Alarm · Unang Alarma (Easy)

You are the lead session on **Bayanihan: Disaster Rescue Game** (`Game/`, Unity 6000.3.9f1, URP). Build the first fire mission from start to
finish: playable from the main menu, on a phone and on a computer, tested, and looking like a real barangay street with a house fire in it.

Earthquake Mission 1 already gives you walking, driving, a hose, escorting, handing over, reports, a ruin kit and a bot. **Build on it. Do not write a second copy.**

Read first: `CLAUDE.md`, `Docs/Systems/Earthquake Mission.md`, `Docs/Plans/Earthquake Mission 1 Progress.md`, `Docs/DECISIONS.md` (69 to 111 most of all),
`Docs/ART_BIBLE.md`, `Docs/Workflows/Running Tests.md`, `Docs/Workflows/Visual Captures.md`. Facts below were checked against the project on 26 December 2026.
If the code disagrees with this file, trust the code and log the difference.

---

## 1. Work without confirmation

The owner has approved this whole task. **Do not ask questions, do not wait for approval between phases, and do not stop at a plan.**

- When something is unclear, take the simplest choice that fits this file, write it in `Docs/DECISIONS.md` with the reason, and go on.
- When something fails, find the cause and fix it. If an approach fails twice, use a simpler one that still meets the acceptance check, and log it.
- Keep `Docs/Plans/Fire Mission 1 Progress.md` up to date after every phase: done, next, open problems. If the session is interrupted, read it and carry on from there.
- Commit at the end of each phase, one subject per commit.

**Already approved** (these replace "Ask first" and "Protected" in `CLAUDE.md`, for this mission only): new mission flow, controls and HUD states, two new loadout items,
new report lines, a new scene in Build Settings, taking flood objects, houses, walls and plants out of the *new* scene where the mission needs room, and mission objects, rubble and
vehicles on Bagumbayan and A. Mapalad Streets *in the new scene*.

**Not part of this task. Skip these, do not ask about them:** pushing, pull requests, merging, rewriting history, checking in to Unity Version Control, deleting existing assets,
buying or downloading anything, adding packages, signing in to any account, opening the Account scene, changing `HQ/`.

**Before you start:** create the branch `fire-mission-1` from the current HEAD of `earthquake-mission-1`. Two font files (`LilitaOne SDF`, `MergeOne SDF`) show as changed: Unity
rewrites them, so leave them out of your commits. Any other uncommitted work goes in a first commit of its own, *Snapshot: uncommitted work before Fire Mission 1*. Run the EditMode tests
once and note any that already fail.

---

## 2. What the player experiences

Daytime on A. Mapalad Street. Smoke leans over the roofs. In the middle of the street a three-door *paupahan* burns: the middle unit is alight, embers cross the road, sheets of roof
buckle and drop, and the shacks behind it are already black shells. Neighbours crowd the road with buckets. A mother keeps trying to run back in.

The player is a **bumbero on foot**, with a partner. There is no boat. They drive a **fire truck** and an **ambulance**, run out a hose, have the power cut, knock the fire down, crouch under
the smoke, force a door, search a room for a hidden child and carry a man out. The clock is 480 seconds.

**It succeeds when** the order matters (water, power, fire, then search), going inside is tense but readable, and it feels different from the flood and the earthquake in the first five seconds.

---

## 3. Design (from the team's manuscript: keep these values)

| Setting | Value |
|---|---|
| Fire strength | 0.4 on a 0 to 1 scale: a First Alarm structure fire (Bureau of Fire Protection convention) |
| Time limit | 480 s |
| Spread | To the next unit every 150 s if left unattended |
| Wind, traffic | Light. The direct route to the fire is open |
| Water | A working hydrant within reach of a good parking spot |
| Residents | 10, in 5 households |
| Vehicles | Fire truck and two-patient ambulance. The tractor is not in this mission |
| Barangay Hall | Field Medical Station and registration, for every tag |

| Vehicle | Role | Limit |
|---|---|---|
| Fire truck | Puts out fires with its hose, cools LPG tanks | Limited tank. Must be parked to spray. Hose reach 25 m |
| Ambulance | Takes the hurt to the hall | Two patients a trip. Cannot pass a street blocked by the fire or the crowd |

The manuscript also gives the truck a ladder for upper floors. Nobody is upstairs in Mission 1: leave the ladder for Mission 2.

### Loadout: pack 4 of 5

| Item | Use |
|---|---|
| Botika (First-Aid Kit) | Treats burns and smoke, stabilizes the critical |
| Radyo (Radio) | Has the power cut on the live service line |
| Maskara (Breathing mask) | Lets the rescuer stay in smoke-filled rooms |
| Bareta (Crowbar) | Forces a jammed or locked door |
| Flashlight | Spots people further away. Mainly for Mission 2 |

Recommended: Botika, Radyo, Maskara, Bareta. It reaches all ten. The manuscript has five items here, so show **five cards**, centred; do not invent a sixth. The *Basang Kumot*
(wet blanket) is found in the houses, in Mission 2 only.

### Residents

| Household | Resident | Where | Situation | Vehicle | Items | Start | Tag |
|---|---|---|---|---|---|---|---|
| Lopez | Ana | Outside the burning unit | Keeps trying to go back in for belongings | On foot | None | 1.00 | Green |
| Lopez | Bimbo (child) | Burning unit, back room | Hiding under a bed | On foot | Maskara | 1.00 | Green |
| Gonzalez | Pacing (elder) | West unit, front room | Door jammed by a heat-warped frame | On foot | Bareta, Maskara | 1.00 | Green |
| Gonzalez | Toto (teen) | On the street | Minor burn on his hand | On foot | Botika | 1.00 | Green |
| Aquino | Rico | Burning unit, kitchen | Overcome by smoke | Ambulance | Maskara, Botika | 0.45 | Red |
| Aquino | Liza | East unit, front room | Sparking service line over her door | On foot | Radyo | 1.00 | Green |
| Rivera | Celso (elder, cane) | West unit, back room | Beside the row's LPG tank | Fire truck | Maskara | 1.00 | Green |
| Rivera | Joan | Sari-sari store across the street | Its wall is heating up | Fire truck | None | 1.00 | Green |
| Salazar | Jomar (teen) | On the kerb by the row | Breathed smoke fighting the fire with a bucket | Ambulance | Botika | 0.80 | Yellow |
| Salazar | Lyka (child) | Back alley | Separated from her family | On foot | None | 1.00 | Green |

Only Rico and Jomar need the ambulance: one trip. The tags come from the existing `RescueRules.Urgency` with these start conditions; check that with a test.

**Points the manuscript leaves open, settled here:**
- **Three units, and three people in "end units".** Pacing and Celso share the west unit (front and back room, the back one with its own door to the alley). Liza has the east unit. So a missing Radyo locks out Liza alone.
- **There is no Stretcher in this loadout.** Whoever is overcome or goes critical is *carried* by the player, then treated in clear air. Today `Survivor.NeedsStretcher` is true for anybody critical on land,
  which would lock them out for good here: make "carried" this mission's rule.
- **A missing item locks out everyone whose row names it**, Jomar included. The report says so.
- **Tags:** Green is led to the hall on foot. Yellow rides in the ambulance. Red is stabilized with the Botika, then rides too. Somebody who could walk at the start and turns Yellow may still walk, slowly, or ride. Nobody dies.

---

## 4. Where it takes place

**Map: Barangay Mabuhay, on the flood mission's streets**, as the manuscript says: **A. Mapalad Street** (`w145889435`) and **Bagumbayan Street** (`w668009058`). The earthquake is played in the south, so the two
do not meet. A. Mapalad has houses on both sides and is about 50 m from the protected land. Bagumbayan could not hold the fire: its whole north side is Macaria's.

Places in metres along A. Mapalad (`s`, from its west end), and metres to its side (plus is north, the hall's side). Bagumbayan joins at s = 179. The Barangay Hall is behind the north row at s = 282, 27 m off the street.

| Place | s | Side | Notes |
|---|---|---|---|
| Fire station end: the crew's start, the truck parked facing west | about 455 | | The street's east end. A plain gate and a board *FIRE STATION*. No real emblems |
| The burning row | 329.5 to 342.5 | south, from -4 to -14.5 | Each unit 4.4 m wide |
| Back alley | 326 to 364 | -14.5 to -17 | At least 2 m clear, a way in at each end of the row |
| LPG tank | 333 | -14.8 | Outside Celso's back door |
| Lyka | about 362 | -16 | |
| Joan's store | about 328 | north | A `SariSari` house already stands there: use it |
| Hydrant | about 352 | +4.2 | |
| Good parking for the truck | about 349 | | Every place that needs water must lie within 23 m of it: let the builder check |
| Crowd, Ana, Toto, Jomar | 318 to 348 | | Clear of the vehicles' lane |
| Way through to the hall, on foot only | about 275 | north | Open it between the houses where it costs the fewest of them |
| Hall: medical station, registration, the ambulance parked in front | | | By road from the row: west to s = 179, up to Bagumbayan and east, about 285 m |

So a walker takes the 80 m short cut and the ambulance goes the long way round. The hall's handover place must be reachable from both: at its side, within range of the short cut and of the street in front.

Keep the row's middle in place and move anything else up to 10 m to suit the houses. No typed world coordinates: a `FireRoute` table like `QuakeRoute`. **WalterMart and Macaria:** nothing placed, moved, burnt or
removed there or in their 5 m buffer. The only exception is vehicles and people on Bagumbayan's carriageway and the hall's own front.

---

## 5. Architecture

**The flood and Earthquake Mission 1 must play, look and score exactly as before.**

- Runtime code in `Assets/Scripts/Fire/`, editor code in `Assets/Scripts/Editor/Fire/`, in the existing assemblies.
- **New scene** `Assets/Scenes/Maps/MabuhayFire.unity`, made by **Bayanihan > Fire > Build Mission 1 Scene**: opens `MabuhayGameplay`, saves it under the new name before changing anything, takes the flood out, thins what is far off,
  clears the lots, plants the dry ground, stages the mission, burns the street, bakes the NavMesh. Running it twice gives the same scene. Aim for under 30 MB.
- Mission asset `Resources/Maps/MabuhayFireMission.asset`, built by code.
- **Reuse as it is:** `FootRescuer`, `Partner`, `RescueVehicle`, `LandMission`, `LandCase`, `Obstacle`, `HandoverPoint`, `LiveWireZone` (`onLand`), `Neighbour`, `LooseDebris`, `Plume`, `SmokeColumn`, `RegistrationDesk`, `RescueBanner`,
  `ScoreSheet`, `AfterActionReport`, the vehicle prefabs, `MapCheck`, `RoadClearer`.
- **Where earthquake code is tied to the earthquake, open it up in place** instead of copying: `EarthquakeSceneBuilder`'s steps (drain, thin, clear, kerbs, plant, check) are tied to `QuakeRoute`; `FireHose` only knows `KitchenFire`; `RuinKitBuilder` only knows broken
  houses. Give the shared step a parameter or a small base class. Do not rename or move the earthquake's files. Rebuild its scene afterwards and show with its tests that nothing changed.

### Traps in this codebase

1. Enums are saved as numbers. Add to `RescueItemId`, `Need`, `Situation`, `PromptGlyph` and `QuakeSound` **after** the last value.
2. `HandoverPoint.For(tag)` returns the one place that takes that tag. Here one place takes all three.
3. `LandMission.JobsFor`, `NextJob` and the vehicle clues read `Obstacle.All` by `ClearedBy`. Every new job of the truck needs its `Task`, `Before` and `Hint`, or the player gets no clue.
4. The big button's word comes from `HudShortPrompt.Buttons`, matched on the action's text. Every new action needs a line there and in `LandRules`.
5. `FireHose.Prompt` names the hydrant on Hebron Street, `Follow()` names both vehicles, and `LoadoutScreen.LandObjectives` and `MissionDefinition.Intel` speak of tractors, aftershocks and three handover places. Make these come from the mission.
6. `DUCK, COVER, HOLD`, the aftershock banner and `QuakeAtmosphere` must not appear here. LOW's shorter view (`GameplayQuality.DustyLow`) asks for `QuakeAtmosphere`: ask for a land mission's own value.
7. `MissionDefinition.LoadShipped()` returns the first asset in `Resources/Missions`: keep the new one out of there. Add the map to `MapChoice.ownMaps`, not `All`.
8. `MissionCatalogueBuilder` writes the mission cards: change it there. Fire Mission 2 stays blank.
9. Everything drawn over smoke needs its render queue checked; the project's effects sit between 3004 and 3007.
10. Vehicles stop for people. A crowd in the lane stops them for good unless the crowd can move.

---

## 6. Gameplay

### The fire
- The row is a handful of connected places: each room, the neighbouring house downwind, Joan's wall and the LPG tank. Each has a **heat** from 0 to 1 and a **smoke** level that follows it. Water lowers heat; left alone it grows back. No physics simulation.
- **Knocked down** (heat under 0.35): the flames drop to embers and the doorway can be passed. **Out** (0): steam, wet black walls. From knocked down it takes about 45 s to flare up again without water.
- **Spread:** while the fire is not knocked down, a 150 s timer runs; water winds it back. It takes the east unit first (downwind), then the west, then the house beyond. Warn 15 s before: smoke curls out under the next roof and the partner calls it.
- A unit that burns never locks anybody out for good: the player knocks it down like the first.
- Units **char as they burn** and stay charred: see section 7.

### Water
- **The truck must be stopped to spray.** From the cab the cannon works as in the earthquake, reaching 25 m.
- **The hand line is this mission's main tool.** On foot beside the parked truck, take the nozzle and walk with it up to 25 m from the truck, down the side passages and into the rooms. HOSE (hold, drag to aim) sprays. Moving with it is slower, and nobody can be led or carried while holding it. The hose lies
  on the ground behind the player as a simple line. RELEASE puts it down; the truck cannot drive off while it is out, and says so.
- **The partner takes the nozzle:** ASSIGN hands it over and he keeps spraying that fire while the player goes in. This is how the player does two things at once.
- **Tank:** 25 s of water. **Hydrant:** with the truck stopped within 8 m, hold 3 s to connect, and the water no longer runs out. Driving off disconnects it.
- Water onto the live line, or within 3 m of it, shocks whoever holds the nozzle: a stumble and a mark. Radio first.

### Smoke
- Smoke hangs from the ceiling down to about 1.2 m. **Inside it the rescuer crouches by himself** (no new button), slower, with the camera low enough to see under it. That view is the heart of this mission: feet, bed legs and a hand must show under a dark ceiling of smoke.
- **Without the Maskara** the rescuer coughs and turns back after 3 s in the doorway. The prompt says "No Maskara packed". It is never a way to die.
- With it, he can stay. No air timer in Mission 1. The mask shows on his face; the edge of the view darkens slightly.
- Smoke thins as a room is knocked down.

### How each rescue goes
1. **Ana.** Every 25 s or so she dashes for the door, coughs, and is driven back by the heat. STOP her, then LEAD. She tells where Bimbo is.
2. **Toto.** Check, treat, lead.
3. **Jomar.** Check, treat, ambulance.
4. **Lyka.** Follow the crying into the back alley. Check, lead.
5. **Liza.** POWER CUT with the Radyo (10 s), then her door is safe. Lead her out.
6. **Pacing.** FORCE the door with the Bareta (hold 4 s, splinters, it gives way). Lead her out, crouching while there is smoke.
7. **Rico.** Knock the middle unit down, go in, find him on the kitchen floor, CARRY him out (one person, 1.6 m/s, slower than walking), set him down in clear air, treat, load.
8. **Bimbo.** Knock the unit down, go through to the back room, SEARCH: the wardrobe, the curtain, the bed (1.5 s each). He is under the bed. His card and the radio only say "in the back room" until then. He is frightened: a short hold to calm him, then he comes along holding a hand.
9. **Celso.** Cool the hot LPG tank with the hand line (5 s of water). Until then heat keeps everyone 4 m away from the back door. In Mission 1 the tank hisses and never bursts. Then in by the back door and lead him out, slowly, on his cane.
10. **Joan.** The store's wall heats up in about 240 s. Wet it (5 s) and she comes out. If it is left, the wall catches fire and has to be put out first.

### The fire ground: helpers, not chores
- **Barangay tanod.** Near the crowd, ASSIGN him: the people step back behind a rope, the lane stays open and Ana is held back. Without him, after about 90 s the crowd drifts into the road. It always moves aside for a vehicle within 6 s, so it costs time and never blocks for good.
- **A neighbour volunteer** comes at about 100 s. ASSIGN him somebody Green who is clear of the fire, and he walks them to the hall. One group at a time.
- **Account for everyone.** Each person registered at the hall names who of their household is missing: that puts an amber "?" on the minimap and a line on screen ("Jomar: Nasaan si Lyka?").

### Condition: starting values, to be tuned by play
Loss per minute, before the factors for child, elder and injured: outside 0.02, in a room with smoke drifting in 0.04, in the burning unit 0.06, twice that if the room they are in is alight. After Botika x 0.35. None once they are led, carried or loaded. Untouched, Rico goes critical at about 300 s.

### Falling pieces and marks
- Near the row, now and then a piece comes down: a ceiling board, a burning batten, a buckled roof sheet. One second of crackle and falling sparks first. Indoors too, never on a resident or where the player has to stand still. A hit is a 1 s stumble and a mark.
- When a unit is lost, its roof comes down in one prepared event, with a warning and nobody under it.
- The clean-run bonus needs none of: hits by debris, hard vehicle strikes, shocks, turning back from smoke without a Maskara.

### Never stuck
Fire, debris, crowd or a closed door can never trap the player or a resident: if the way back is burning, embers part for whoever walks out. The hose can always be dropped, a wedged vehicle put back, the partner called by walking 25 m away.

### Score, end, report
Points, household bonus, priority and clean run stay as they are. The report adds, without points: how many of the three units were saved, whether the hydrant was used, who was helped by a volunteer. Last line, true and useful: "Get out, stay out, call for help. Low and slow: crawl under smoke."

### Text
Title *Unang Alarma · First Alarm*. Briefing (about 200 characters), dispatch reports, prompts and tips in the other missions' voice: plain English with the Filipino item names, short calls in Filipino. Every radio line has subtitles. There are no recorded voices: on-screen calls, listed as placeholders.

---

## 7. Look: a full change of mood

Follow the art bible. Orange is kept for people and rescuers, red for danger: fire may glow, but **the houses and the air must not turn orange** (tried in the earthquake, and undone: decision 106). Nobody dies: **no bodies, no burns shown, no gore**.

### Air and light
- Start from the ready-made **Fire** `LightLook` and make it a *daytime* fire: a pale sun through brown smoke, cool shade, blue sky at the edges away from the fire. The nearer the row, the darker and warmer.
- The mission gets its own atmosphere, filter and air, as the owner asked for the earthquake, on top of the player's COLOR setting: drifting ash, embers crossing the road downwind, thin smoke along the street, a soft darkening close to the fire.
- Heat shimmer over the flames on Medium and High. None on Low or with Reduce Motion.

### The paupahan
- Built in the editor in the style of the barangay's houses: one storey, hollow block and painted plaster, a shared GI roof, three doors with grilles, meters, laundry, slippers, plants, a sign *ROOM FOR RENT*.
- **Real rooms**, because the player goes in: the middle unit has a sala, a kitchen and a back bedroom in a line; the end units have two rooms each. Doorways 1.1 m, ceilings 2.8 m. Furniture that tells who lives there and leaves a clear way 1.2 m wide.
- **Camera indoors:** about 1.7 m behind the shoulder; walls and roof between it and the player fade out. It never ends up outside the room or inside a wall.
- Three states for each unit, changed while playing: **whole**, **burning** (glow in the windows, soot climbing from every opening, blistered paint, sagging sheets), **burnt out** (roof open, black ribs, ash, steam).

### Ruined houses
The street must show what fire does. Extend the ruin kit with a burnt finish: **Bayanihan > Fire > Build Burnt Kit**, saved in `Assets/Prefabs/Burnt`, cut from the houses that stand near the row.

| Kind | What it looks like | How many |
|---|---|---|
| Burnt out | Light houses down to posts and twisted sheets; block houses with walls standing, roof gone, black inside, still smoking | 5 to 7: the shacks behind the row and downwind of it |
| Half burnt | One side or the roof gone, the rest scorched, rooms showing | 4 to 6 around them |
| Scorched | Soot tongues over windows, blistered paint, warped sheets, broken panes, water stains | 10 to 14 facing the fire, both sides of the street |
| Sooted | Ash on roofs and sills | The rest within 60 m |

- The story: these light shacks burned in the first minutes, before the crew came. Everybody from them is out, and Dispatch says so. It stays a First Alarm fire.
- Fire climbs and blows downwind: the marks must agree with where the row is and which way the smoke leans. One shared charred material. At least 12 different ones; never the same twice within 20 m.
- Budgets, colliders, thickness of cut walls and LODs as in the earthquake's ruin kit.

### Fire, smoke, water, falling things
- **Flames** with a body: a bright core, tongues that lean with the wind, out of windows and through the roof. Not a row of soft dots. They follow heat. Light that wavers slowly, still with Reduce Motion.
- **Smoke:** thick and dark from what burns, one tall column over the roofs seen from the fire station end, white steam where water lands. Indoors a soft ceiling layer, not a cloud of particles.
- **Water:** the jet as an arc with mist, running down walls, puddles on the road, wet black where it has been.
- **Falling debris:** pooled sheets, battens, boards, blocks with embers, a puff of ash and a bounce. Small bits keep dropping from burnt houses the whole time.
- **The live line** over Liza's door: sparks, a swinging cable, the danger ring, readable from 25 m.
- Every effect is pooled, has a Low version that still reads, and stops when nobody is near. At most three large smoke plumes and four flame bodies on screen on Low.

### The street
Buckets in a line, a hose across the road, belongings saved in heaps (a fan, a TV, a rice cooker, a mattress, a framed picture without a real face), neighbours with towels over their mouths, somebody wetting a roof with a pail, the tanod with a whistle, tricycles and stalls pushed aside. At the hall: a table, a tent, mats, water,
the sign *FIELD MEDICAL STATION · REGISTRATION*. Neighbours wear no orange.

### Sound
Extend `../Source Assets/Audio/Earthquake/make_quake_sounds.py` or add one beside it: fire near and far, roof sheets, a bucket, the whistle, crowd murmur, coughing, breath in the mask, the crowbar, the door giving way, a hissing tank, a child crying. Reuse the hose, steam, siren, spark, engines and debris. Muffled outside sound indoors. Through `Bayanihan.mixer`, listed as placeholders.

---

## 8. Controls and HUD: what the owner has already asked for

These came from play-testing the earthquake. They hold here from the first build:
- **The big button says what it does now**, with an icon, and is pale with ACTION when there is nothing to do. New words: STOP, FORCE, SEARCH, CALM, CARRY, CONNECT, NOZZLE, ASSIGN. No new screen buttons.
- The joystick says WALK, DRIVE or CROUCH.
- **Every vehicle knows its jobs and says so:** on getting in, a marker to the next job, "FIRE TRUCK: COOL THE TANK" over what needs it, and a marker to the parked vehicle when somebody needs it.
- Vehicles keep their smaller sizes and fit the street. Riders: the ambulance and the fire truck may take people who can sit, but the truck cannot leave while its hose is out.
- Markers and cards keep clear of the buttons and the minimap. The minimap shows an amber "?" for somebody missing.
- HUD words stay short: an icon and one word.

Also here: a chip with water (tank or HYDRANT), and one small picture of the three units with their heat and the seconds to the next spread. State is never shown by colour alone. `icon_mask`, `icon_crowbar` and `icon_wetblanket` are already in `Assets/UI/Figma/HUD`; the cards and the packing stage need a Maskara and a Bareta.
Check a 20:9 phone with a notch, 16:9, and left-handed controls.

---

## 9. Phases and what each must pass

Each ends with: compiles, no new Console errors or warnings, its tests pass, pictures looked at where something can be seen, notes updated, committed.

| # | Phase | Passes when |
|---|---|---|
| 1 | **Data and flow.** Items, needs, situations, mission asset, catalogue, map choice, loadout with five cards | PLAY > Offline > Fire > Mission 1 > Loadout > LAUNCH opens the scene; the other missions still open theirs; Fire Mission 2 is blank |
| 2 | **Shared parts opened up.** | The earthquake's scene rebuilt, its tests and its bot still pass |
| 3 | **Dry scene.** Route, lots, short cut, alley, hall, look | No water, rain or boat; every place joined on foot; both vehicles drive their ways; `MapCheck` finds nothing |
| 4 | **The row.** Rooms, indoor camera, crouching | Walk through every room by touch and by keyboard without the camera or the player getting caught |
| 5 | **Fire and water.** Heat, spread, smoke, cannon, hand line, partner, hydrant | The fire can be knocked down and put out; left alone it spreads at 150 s and 300 s |
| 6 | **Rescues.** All ten, carrying, search, door, line, tank, store, tanod, volunteer, handover, report | Each of the ten can be saved; each missing item locks out exactly those in section 3 |
| 7 | **Burnt houses, street, effects, sound.** | The burnt kinds clearly differ in pictures; protected areas unchanged |
| 8 | **HUD, text, balance.** | The bot saves all ten with at least 45 s left |
| 9 | **Performance and final checks.** | Section 10 |

Use the project's agents for work that can run beside yours and for reviews (`art-reviewer`, `qa-tester`). The reviewer is never the one who made the thing. Only you change scenes, drive the Editor and commit.

If the bot cannot save all ten in time, change in this order: positions, speeds, hold times, how long the volunteer takes to come, loss rates. If that is not enough, raise the clock in steps of 60 s to at most 600 s and log it as a decision for the owner, as was done for the earthquake. Leave 150 s, 25 m, two patients and the item rules.

---

## 10. Final checks

**Tests to add**
- EditMode: the mission asset matches section 3 (ten residents, five households, needs, tags at start, times); the recommended pack reaches all ten; each missing item locks out the right people; old enum numbers unchanged; the other missions' items, assets and maps unchanged; burnt prefabs inside budget; every place that needs water within reach of the parking spot.
- PlayMode: menu to mission; nothing of the flood or the earthquake left; walking every room and the alley; crouching in smoke; turned back without the Maskara; the hose's 25 m; no spraying while driving; tank, hydrant and disconnecting; the partner holding the fire; spread at 150 s and stopped by water; the shock from water on the live line; the door needs the Bareta;
  Bimbo only by searching; Rico carried, treated and loaded; a critical resident can still be saved without a Stretcher; the tank; the store with and without water; the tanod and the crowd; the volunteer; one handover place for all tags; nobody ever trapped; Reduce Motion; restart and retry; WalterMart and Macaria unchanged; draw budgets.
- A `FireBot` in the style of `QuakeBot`, through the on-screen controls only. Run it alone, not beside another Unity run.

**Then**
- Run the whole EditMode and PlayMode suites. The flood's and the earthquake's bots must still save all ten.
- Art bible budgets on High, Medium and Low (Low: 200,000 triangles, 600 draw calls), measured at the worst moment: two units burning, the crowd there, both vehicles near, hose running, from the street and from indoors.
- Add fixed views to `VisualCaptureTests` (fire station end, the row from both sides, the alley, indoors standing and crouching, a burnt-out unit, the hall, a phone HUD); do not move old ones. Look at every picture and fix the five weakest things. Do that twice.
- Make an Android development build in `../Builds` if the build support is there. Do not commit it. Say plainly that frame times on a real phone are not measured.
- Docs: a new `Docs/Systems/Fire Mission.md` (how it hangs together, how to rebuild, what to tune); update `Docs/Home.md`, `Overview.md`, `UI and Settings.md`, `Audio.md`, `Earthquake Mission.md` where shared parts changed, `ASSET_CREDITS.md`, `DECISIONS.md`, `Game/README.md`, and in `CLAUDE.md` move Fire Mission 1 out of *Not built yet*.

**Not in this task:** Fire Mission 2, night, the ladder, wet blankets, the water tanker, bursting LPG tanks, Earthquake Mission 2, multiplayer, a fire cutscene, first person.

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
