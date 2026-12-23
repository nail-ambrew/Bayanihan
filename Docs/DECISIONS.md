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
| 27 | Manila keeps 32 m merged pieces although Low then draws 204,057 triangles, 2% over the 200,000 budget. | 24 m pieces got it to 198,893 but took 689 draw calls (budget 600). Draw calls are what phones run out of first. |
| 28 | Words and icons on the team's orange are dark ink, not white as in the Figma frames. The orange stays. `UiTheme.On` picks ink or white for any fill. | White on that orange is about 2.2 to 3.1:1; the art bible asks for 4.5:1. Ink gives 5.2 to 7.2:1. |
| 29 | The chips got their words back (TIME, SAFE, BOAT, SCORE), and the minimap shows streets and buildings on Mabuhay. Manila's stays plain. | Figma has the words. Manila has no layout data to draw from. |
| 30 | The live wire's red disc lies 0.35 m under the water, and its cable and sparks are drawn after the flood. The zone's size and rules did not change. | At the surface the disc stained the boat's floor red. The flood painted over the sparks. |
| 31 | The mission bot once saved 9 of 10 while two full test runs shared the Mac. Alone it saved 10 of 10, and so did the old code, which also missed grabs. Taken as load, not a change in play. | The rescue code was not touched. |
| 32 | The visual captures no longer open the Account scene. | Mistake on 23 December 2026: four capture runs opened it, and the game resumed the session saved on this computer. That added four entries to that account's login history and moved its last login. No gameplay data changed. |
| 33 | "Click anywhere to start" moved from the crew's faces down onto the water, and every loading screen's words sit on a dark card. | White words over a pale street could not be read. |
| 34 | The strip between a street and a building close behind it has no grass now (2,143 patches cut). The cut is made in `LookBuilder.DressMap`, on the finished map. | It hid the shopfronts and hung over the road. A wider cut left bare ground, which the map's tests forbid. Replanting would have moved every other plant, including those in the protected areas. |
| 35 | Phones get more sky and darker silt in the water than PC, in the same brown. A waterline painted on walls and posts was tried and removed. | Phones have no foam, shoreline or mirrored houses, so the flood looked like soil. The painted line looked like a pale sleeve. A real one needs the depth texture, which costs phone speed: try it on a real phone first. |
| 36 | The vest's straps follow the torso only. | They followed the arms too, and ballooned off the swimmer's waist. Bones, clips and poses did not change. |
| 37 | The bushes on 27 street models were rebuilt rounder, with an unstretched leaf texture. Same names, sizes and triangle limits. | The old ones were plain cones with streaks, and House 62's flowers floated. |
| 38 | The pink ground round WalterMart and Macaria is wet soil now (`Mock_Area_Commercial`, was C7A8A8). The owner approved it on 2026-12-23. Only the colour changed. | It was a leftover map-key colour and looked like a missing material. The neighbouring commercial lots (Metrobank, Verdant Square, Shell) share the material, so they changed too. |
| 39 | The menu's shade is darker (HOW TO PLAY measures 5.5:1, was 3.7:1), and empty slider tracks are darker. | The art bible asks for 4.5:1. |
| 40 | Not fixed: a loose roof sheet by Ben's post sometimes pops about 3 m into the air for a second, 8 s into the Mabuhay mission. | It wedges against House 52. It did the same before the overhaul (2 of 3 runs, before and after). Debris physics is gameplay, which this work may not change. |
