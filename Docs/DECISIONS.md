# Decisions

Choices made without stopping to ask, newest last. Each says what, why, and how to undo it.

## 23 December 2026: visual overhaul

| # | Decision | Why |
|---|---|---|
| 1 | The rules live in `Game/CLAUDE.md`; the outer `Bayanihan/CLAUDE.md` only imports it. | Only `Game/` is in git, so this is the copy teammates get and the only one that can be committed and reverted. |
| 2 | New documents are in the existing `Docs/`, not a second `docs/`. | macOS treats them as the same folder; Git and Linux do not. |
| 3 | The snapshot commit leaves out the two `…DontShip…` folders, `.plastic/` and `.DS_Store`; they are ignored, still on disk. | 900 MB of generated build output and per-machine data. |
| 4 | The snapshot commit includes teammates' uncommitted work (voices, fonts, TextMesh Pro, settings). | The brief said to commit all uncommitted work first. The staged part is also kept as a patch in the 3D Asset Creator's `backups/Before visual overhaul 2026-12-23`. |
| 5 | The 155 street models stay in the game although they were modelled from Google Street View screenshots. | The owner had them made and imported before the rule against it. Taking them out would undo approved work and empty the streets. No new work uses those screenshots. **The owner should decide:** see the final report. |
| 6 | `HQ/` documents were not touched. | It is a separate tool with its own repo. |
| 7 | The nine agents' copies of the team rules were removed; they read this repo's `CLAUDE.md` instead. | Agents load it by default (Claude Code docs, *Subagents*), and nine copies had drifted. |
| 8 | The lead built the first street alone; helpers start with full production. | Shaders, weather, water and materials all depend on each other in that slice, and two people may not share a material or a scene. |
| 9 | The "before" pictures were taken again from the snapshot commit. | The first set was taken with the Editor on Android, which only offers the phone settings, so its "High" was not what a PC shows. High is now taken with the Mac target and Low with Android. |
| 10 | The weather supplies the sky in every scene that has a storm, the menu included; `MenuCinematicTests` now checks for that sky. | One sky for the whole game. The menu used to bring its own. |
| 11 | Fog distance was not changed, only its colour. | How far you can see a resident is gameplay. |
| 12 | The WalterMart and Macaria areas keep their own materials and shapes. The plants in and around them share materials with the whole map, so they do take the new plant shader. | Splitting the plants would need new materials inside the areas, which is a bigger change to them than the shared one. |
| 13 | 12 plain grey blocks stay plain, among them the large one beside the barangay hall. | They touch the Macaria area or its 5 m buffer. The other 20 got shopfronts. |
| 14 | Plain blocks get their windows and doors from the shader, not from models. | No new triangles, colliders or draw calls, and no invented buildings. |
| 15 | Evacuation banners became thin flags. Same places, same heights, same "unconfirmed" colour. | The old slabs were the largest shapes on screen. |
| 16 | Scenery colours are capped at 60% saturation in the shader. | Residents, the boat and hazards must be the loudest things on screen. The textures are untouched. |
| 17 | On PC, contact shading (SSAO) reads depth only and is drawn after the opaque objects. | It used to draw the whole map a second time for normals. Mabuhay's draw calls and triangles fell by about half, and the picture barely changes. |
| 18 | Manila's 21,740 loose parts are drawn as 1,002 merged pieces (`MapMerger`, `MergedMap`). The parts stay in the scene with their colliders; only their renderers go off at the start. | 21,677 draw calls became 1,004 on PC settings. Nothing was moved or deleted, and undoing it is deleting the "Merged Map" object. |
| 19 | Roads, poles, signs and jeepneys on Mabuhay use weather copies of their model files' materials (`Assets/Art/Materials/Kit`). Streets do so right up to the protected areas. | They stayed dry in the rain. A street is one surface, so a dry stretch beside WalterMart would show a seam. |
| 20 | Residents, rescuers and the boat keep their own bright materials: no wetness, no saturation cap. | They must be the easiest things to find. |
| 21 | The danger zone is a deeper, fuller red, level with the water, with sparks at shorter intervals. Its size, damage and timing are unchanged. | The art bible: a live wire must show from 25 m. The old disc also covered the boat's floor. |
| 22 | High graphics cuts off distant objects a little sooner (LOD bias 1 → 0.65; Medium 0.7 → 0.5), and PC uses 2 shadow cascades instead of 4 over its 40 m. `GameplayQualityTests` was updated to match. | About 20% fewer draw calls with no visible difference in the storm. |
| 23 | Floating crates and drums use the weather shader. | They were the same orange as the rescuers. |
| 24 | The menu film was rebuilt from today's map, and its boat shot is now filmed from the open water. | It showed old streets, and for three seconds the camera ran through the inside of a house. |
| 25 | The still behind the loadout screen is a frame of the menu film, in place of the old Figma picture (`Assets/UI/Figma/Background.png`, kept). | The old one showed the previous sky and water. Undo: point `FigmaSpriteImporter.Assign` back and run Assign Figma Sprites. |
| 26 | `Plume` (smoke and dust) exists, but no mission uses it yet. | The brief asks for effects the fire and earthquake missions can reuse, and forbids building those missions now. |
| 27 | Manila keeps 32 m merged pieces. Superseded in part by 44: Low is now within its triangle budget too. | 24 m pieces saved triangles but took 689 draw calls (budget 600). Draw calls are what phones run out of first. |
| 28 | Words and icons on the team's orange are dark ink, not white as in the Figma frames. The orange stays. `UiTheme.On` picks ink or white for any fill. | White on that orange is about 2.2 to 3.1:1; the art bible asks for 4.5:1. Ink gives 5.2 to 7.2:1. |
| 29 | The chips got their words back (TIME, SAFE, BOAT, SCORE), and the minimap shows streets and buildings on Mabuhay. Manila's stays plain. | Figma has the words. Manila has no layout data to draw from. |
| 30 | The live wire's red disc lies 0.35 m under the water, and its cable and sparks are drawn after the flood. The zone's size and rules did not change. | At the surface the disc stained the boat's floor red. The flood painted over the sparks. |
| 31 | The mission bot once saved 9 of 10 while two full test runs shared the Mac. Alone it saved 10 of 10, and so did the old code, which also missed grabs. Taken as load, not a change in play. | The rescue code was not touched. |
| 32 | The visual captures no longer open the Account scene. | Mistake on 23 December 2026: four capture runs opened it, and the game resumed the session saved on this computer. That added four entries to that account's login history and moved its last login. No gameplay data changed. |
| 33 | "Click anywhere to start" moved from the crew's faces down onto the water, and every loading screen's words sit on a dark card. | White words over a pale street could not be read. |
| 34 | The strip between a street and a building close behind it has no grass now (2,143 patches cut). The cut is made in `LookBuilder.DressMap`, on the finished map. | It hid the shopfronts and hung over the road. A wider cut left bare ground, which the map's tests forbid. Replanting would have moved every other plant, including those in the protected areas. |
| 35 | Phones on Medium now have the foam and soft edge where the flood meets walls, posts and people, like PC. The gameplay camera keeps its depth for it (`GameplayQuality.waterline`). Low does not, and keeps more sky and darker silt instead. | Without it, people and boats looked pasted on. A line painted on walls was tried first and looked like a pale sleeve. The cost on a real phone is **not measured**: if Medium runs slowly, set `waterline = false` there. |
| 36 | The vest's straps follow the torso only. | They followed the arms too, and ballooned off the swimmer's waist. Bones, clips and poses did not change. |
| 37 | The bushes on 27 street models were rebuilt again: eight sides that shade round, soft leaves without deep bumps, and House 62's flowers painted on. Same names and sizes, and no model passes 1,500 triangles. | The first rebuild still glared white in the rain, and its flowers were cubes. |
| 38 | The pink ground round WalterMart and Macaria is wet soil now (`Mock_Area_Commercial`, was C7A8A8). The owner approved it on 2026-12-23. Only the colour changed. | It was a leftover map-key colour and looked like a missing material. The neighbouring commercial lots (Metrobank, Verdant Square, Shell) share the material, so they changed too. |
| 39 | The menu's shade is darker (HOW TO PLAY measures 5.5:1, was 3.7:1), and empty slider tracks are darker. | The art bible asks for 4.5:1. |
| 40 | The loose roof sheet by Ben's post no longer jumps. Floating debris is pushed out of walls at 1 m/s at most (`FloatingDebris`, was 10). The owner asked for the fix on 2026-12-23. | It wedged against House 52 and shot about 3 m up. Four runs after the change: nothing rose above 0.45 m. Speed, drift, damage and score did not change. |
| 41 | The four rescuers in the prop pack wear an open hard hat (`PropPackImporter.OpenHelmet`). The menu film hides its fallen wire after 16 s, and the child in the intro floats lower. | They had boxes for heads, the wire crossed the logo, and the child stood on the water. |
| 42 | The picture tests always use the DEFAULT colours (`ColorGrade.Override`). | They used whatever COLOR is set on the computer, so two sets could not be compared. |
| 43 | Run the bot's full mission (`MabuhayBotTests`) on its own, not beside another Unity run. | Sharing the machine, it missed Lito (9 of 10) on 2026-12-23, with and without the debris change. Alone it rescued 10 of 10, score 1495. |
| 44 | Every preset now keeps its budget beside every resident on both maps, looking six ways, and `DrawBudgetTests` checks it. Undergrowth is drawn once per plant type, not per tile (`InstancedFoliage`). Manila's cables, rails, posters and jeepney lettering go at about 67 m on Low, 125 m on Medium, 160 m on High (`MergedMap`). Medium's plants reach × 0.5 (was 0.6) at 65 % (was 70 %); Low's LOD bias is 0.27 (was 0.3). | The fixed views missed the worst places: Manila on Low reached 280,000 triangles and 713 calls, Mabuhay on Medium 878,000 triangles. Old and new pictures look the same. PC High fell from 3,512 draw calls to about 2,100. |
| 45 | The flood missions get a low gold sun from the southwest under a dark storm front (`LightLook.sunHeight`, `sunBearing`, `haze`), on both maps. The scenes' own suns are not edited: `TyphoonWeather` turns them while it runs. | Asked for: more dramatic light. The sun looks along Bagumbayan, so one way the street glitters and the other way the fronts are lit against the dark sky. |
| 46 | People get their own shader variant (`PeopleLook`), made at run time from `Resources/Looks/Person.mat`. | Under a low sun a resident in the shade went nearly black. Their models' own materials cannot be edited in place. |
| 47 | WalterMart and Macaria keep their materials; only the light, fog colour and grading reach them. | The hard limit on those two areas. |
| 48 | PC shadows reach 70 m (was 40), phones 30 m (was 40). | Longer shadows cost Medium 12 % more triangles; 30 m puts it back within its budget. |
| 49 | STORMY is no longer grey: less desaturated and exposed higher than before. | It took the colour out of the new light. It is still the darkest look. |
| 50 | Walls, kerbs and lines are added to the finished map by their own last step (`RoadsideBuilder`), not by changing the road builder. | Nothing that stands moves, and it can be undone alone: delete `Roads/Roadside` and rebuild. |
| 51 | A wall is left out where it would cut the boat or a swimmer off, or make a way much longer or narrower than it was (34 pieces). | Mission flow must not change. A first version left Rosa and Migo a way only just wide enough, and the bot's full mission rescued 8 of 10; now 10 of 10. |
| 52 | Footpaths, dirt tracks and bridges get no walls or kerbs; WalterMart and Macaria (with the land across from the hall) get nothing. | They are not streets, and the hard limit on those two areas. |
| 53 | Landmarks and walled compounds keep their own front instead of a new wall. | They have walls and gates already. |
| 54 | The mission's two streets get poles too, on the sidewalk's outer edge, clear of residents and the boat. | They had none of the lines the other streets have. |
| 55 | Floating debris looks different but weighs, measures and floats as before. | Hull strikes and the jam are gameplay. |
| 56 | The new greenery stops at WalterMart and Macaria (and 7 m round them); the first grass and bushes stay there, 7,877 grass patches among them. | The hard limit on those two areas. They hold the two largest fields on the map, so much of what the boat passes still looks as before: the owner's to decide. Replaced by 60. |
| 57 | Trees, bananas and vines are kept; only the low grass, the tall grass and the bushes are replaced. | Trees have trunk colliders the boat and the residents' places were tested with. |
| 58 | No plants float or drift, and none has a collider. | Floating things are debris, which is gameplay. |
| 59 | Residents, hazards, the hall's landing and the boat's start keep their clear circles. | People to rescue must be seen. |
| 60 | WalterMart and Macaria get the new greenery as well, in place of the first grass and bushes. The owner asked for it on 2026-12-23. Buildings, walls, ground, trees and positions there are unchanged. | They hold the two largest fields on the map, along the rescue route. |
| 61 | Water is kept out of the boat, and plants are bent under it, in the shaders only. Floating, waves, weight and collisions are as before. | How the boat rides is gameplay. |
| 62 | Rain still falls into the boat. | It is open; only the flood stays outside. |
| 63 | A line that misses costs time (it has to be hauled back), not score. | Asked for: aiming. Scoring needs the owner's say, and a miss is not a danger to anybody. |
| 64 | A throw is forgiving by 1.5 m, and the ring is drawn that big. | The boat rocks and people drift; a phone's thumb is not a mouse. Change `BoatRescue.catchRadius` to make it harder or easier. |
| 65 | Helping somebody off takes 1 s of holding RESCUE, and holding on carries over to the next. | Four people should not be four separate chores. The desk (2 s each) is still what a boatload waits for. |
| 66 | Residents go in after they are registered, not before. | The desk is on the porch, and "safe" has always meant on the list. |
| 67 | FOV and RENDER DISTANCE default to what the game had. RENDER DISTANCE stops at 400 m; HIGH on AUTO still has no limit. | Nobody's picture changes until they change it. |
| 68 | The camera swings side-on at the hall while people go in, and returns by itself. With Reduce Motion it cuts instead of swinging; dragging still turns it. | Asked for: the rescued seen going inside. From astern the door is out of the picture. |
| 69 | The hall's doorway is a warm light while people are brought in, not an opening door. | The doors are part of the hall's model and cannot open. In the reviewer's pictures people vanished at dark glass. |
| 70 | Earthquake Mission 1 has its own scene, made from the flood's finished one and saved under its own name before anything is changed. | The flood mission must stay exactly as it was. Nothing in the builder can save over it. |
| 71 | The crew cannot move a hurt resident before treating them, so the mark for "moved without treating them first" can never be earned. | The prompt simply does not offer it. A rule the player cannot break needs no penalty. |
| 72 | Tonyo waits outside the live line's reach, behind the fallen tree. | In its reach his condition would run out at 200 s instead of the 400 s the design gives him. The line still stops the tractor until the power is cut. |
| 73 | Kiko may be freed by the tractor and then goes in the ambulance; his card shows both. | He is shut in with Ben, and he cannot walk. |
| 74 | Vehicles stop by themselves for people. | Nobody dies in this game, and nobody should be run over by a thumb. |
| 75 | Pushing the stick sideways alone makes the ambulance and the fire truck creep as they turn. | A wheeled vehicle that does nothing when a thumb is pushed sideways feels broken on a phone. |
| 76 | The ambulance has to be stopped within 12 m before somebody can be brought to it on an arm or the stretcher. | Otherwise a player carries somebody the length of the street and wonders why. |
| 77 | People who walk behind the crew wait where they are when the crew drives off. | They must not run after a vehicle. |
| 78 | The player is held about 85 m from the route by walls nobody sees; everything further off is haze. | Houses more than 190 m away are left out to keep the scene small. |
| 79 | The ground round the route is planted again for dry land; the protected areas keep the plants they had. | The flood used to hide it, so it was bare. |
| 80 | The fire truck keeps to 4 m/s on broken road and the ambulance does not slow. | The design gives only the truck a slower speed there. |
| 81 | Somebody pinned or shut in never counts as "passed over" when the crew takes another first. | Nobody could have taken them yet. The flood has no such residents, so its score is unchanged. |
| 82 | The code of phases 1 to 8 was drafted together outside the project while the flood's tests ran, so the first commit holds more than its phase needs. | One Editor runs one test run at a time, and nothing under `Assets` may change during it. |
| 83 | The vehicles wait behind the crew at the start, in the order ambulance, tractor, fire truck. | Parked in front, the tractor hid the street, the smoke and Rosing: the first thing seen was the back of a tractor. |
| 84 | On LOW the earthquake is seen to 105 m, not 140 m, unless RENDER DISTANCE says otherwise. | Dry streets show more houses and people at once than the flood. The dust hides the edge, and it keeps LOW under 200,000 triangles. |
| 85 | Neighbours, the camps' crew and parked vehicles are left undrawn when they are only a few pixels tall. Residents always are drawn. | They were a tenth of LOW's triangles, behind haze. Nobody who has to be rescued may vanish. |
| 86 | The basketball court and the flagpoles wear plain grey concrete in the earthquake scene only. | On the flood's map they have the map's marker orange, which the art bible keeps for people. |
| 87 | The fire truck has 8,992 triangles, over the 8,000 set for a vehicle. | It is one of a kind and the mission as a whole is inside the budget. Cutting more would break its ladder. |
| 88 | Commits are split by subject, not one for each phase. | The phases were written together (82); a commit that says what it holds is worth more than one that says when. |
| 89 | In first person, the eye moves out up to 15 % further when looking steeply down. | At the limit of 55° a deep breath brought the swimmer's own chest into the middle of the picture now and then. |
