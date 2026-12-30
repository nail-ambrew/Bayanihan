# Map and Props

Barangay Mabuhay is generated from real map data; nothing on it is placed by hand.

1. **Layout** — `Docs/Maps/mabuhay-carmona.geojson` (OpenStreetMap) + `mabuhay-overrides.json` → `BarangayLayout`
   asset (`Bayanihan > Rebuild Barangay Layout`). Metres east/north of the barangay hall. See [[Maps/README|Maps]].
2. **Houses and landmarks** — `BarangayMockPlanner` gives every building one fate (a house prefab facing the street, a
   block, a shed, part of a landmark); `BarangayMockBuilder` makes it under `BarangayMock`. Landmarks are fitted to their
   lots and stand square to their roads (the road named in `BarangayMockPlanner.FrontRoads`, else the nearest), with
   the INC's forecourt to Purificacion Street. Every drawn part gets its own mesh collider (`SolidWhereDrawn`), slippery, so there are no invisible walls.
3. **Level** — `MabuhayLevelBuilder`: the hall and drop-off, the boat's start, residents, posts, live wire, the jam,
   wreckage fields, and the **levee** round the edge (crest at y 2.5, dry land beyond).
4. **Streets** — `RoadNetwork` (junctions at shared OSM nodes, each street trimmed short of them, one paved patch per
   junction) and `RoadBuilder`: each class's RoadKit cross-section (carriageway, sidewalks or gutters, centre and edge
   lines) swept along its real centre line, inside the road's library width. Then, world-sized under
   `BarangayMock/Street Furniture`: the kit's bridges over the OSM bridge ways (footbridges for footpaths), utility poles
   with wires, lamps on the main roads, stop signs, a traffic light, street-name signs and zebra crossings — never on the
   two mission streets. RoadKit: `Bayanihan > Roads > Import RoadKit` (`Assets/3D Models/RoadKit`, `RoadKitLibrary`).
5. **Walls** — `CompoundWallBuilder`: hollow-block walls round schools, churches, the hospital, the water works and
   other institutions; a low wall with a metal fence round commercial and industrial lots (`BarangayMock/Compound Walls`).
   Openings wherever a street or driveway crosses, at least two ways into each compound, and a gate opened wherever the
   boat could not otherwise reach a resident or a compound's open ground. The layout has no residential subdivisions
   inside the map's region, so none are walled.
5b. **Rows of houses and shops**: `RowBuilder` (`Assets/Scripts/Editor/RowBuilder.cs`) runs right after the map, before
   the level, so the residents find their roofs on the rows (two storeys at most, or the throw is too steep). It replaces the one-house-per-outline houses with continuous
   rows built only from the commercial (`BAY_F_*`) and residential (`BAY_I_*`) models in the placeholder library: the two
   packs, and the 3D Asset Creator's 155 street models (`BAY_F_Out_*`, `BAY_I_Out_*`).
   - **Buildings from the street photos go first:** `Docs/Maps/mabuhay-street-plan.json` says which model was seen where
     (J. M. Loyola, Hebron, Bernardo Hebron and A. Mapalad Streets mostly). Each stands at its spot, or up to 10 m along its
     street where there is no room, and is never swapped for another model. The rows fill in round them.
   - **Street fronts:** both sides of every street, 0.2–0.5 m off its edge, unit after unit wall to wall.
   - **Inner blocks:** back-to-back rows with 1.2 m alleys behind them, then a pass that packs the remaining holes.
   - **Which model:** main-road fronts take commercial models; everywhere else takes residential ones. Street fronts try the
     street models first (the ones the plan lists for a street twice as often) and the packs where none fits. The rows
     behind the fronts keep to the packs, which share one material.
   - **Storeys, by measured height:**
     - up to 4 m is one storey, up to 6.5 m two, anything taller three;
     - the four-storey Tower is left out;
     - the target is 75 / 18 / 7, and the build gets about 79 / 18 / 3;
     - never two three-storey units within 25 m, or more than two taller units side by side.
   - **Variety:** no model is used twice within four units of a row. A taller unit swapped in for the mix may be up to
     20 % shallower.
   - **Kept clear:**
     - streets and their junction pads, and waterways;
     - landmark lots, walled compounds and the map's plain blocks;
     - WalterMart and Macaria Business Center, plus 5 m.
   - **Keeping the boat's ways open:** after the level is placed and again on the finished terrain, `RowBuilder.KeepReach`
     takes out the units that cut the boat off from a resident (a thrown line within 9.5 m, in plain view), from the
     hall, or from a compound's open ground. It looks for the boat's way there that goes through the fewest houses
     (`BoatReach.Cost`) and takes out only those. It never takes out a unit a resident stands on, and it removes the props
     on any unit it takes out.
   - **Report:** `Source Assets/Houses/Rows_Report.md`, with the photographed buildings that found no room.

   The building kit's infill (`InfillBuilder`, `Source Assets/Buildings`) is no longer part of the build.
5c. **Models from the asset output**: `OutputAssetImporter` brings in the 3D Asset Creator's models, `PlacedAssetBuilder`
   stands those with spots of their own, right after the rows, and `MapSheet` writes what is on the map to
   `Source Assets/Map Layout`. See [[Rebuilding Mabuhay]].
6. **Foliage** — `FoliagePlanner`/`FoliageBuilder`: the Carmona Roadside Flora pack plus five low-poly trees, by
   habitat (yards, roadsides, banks, open lots), planted out to the levee. A grassland pass leaves no bare ground: tall
   cogon/talahib stands (now and then a bush or a tree) wherever nothing grows, and low grass over all open ground. The strip
   between a street and a building close behind it is cut clear at the very end (`LookBuilder.DressMap`), so shopfronts show.
   Trees are objects with thin trunk colliders (layer 2); everything without a trunk is drawn instanced
   (`InstancedFoliage`, `GrassField`) so the scene stores one line per plant. Step 11 puts the greenery in the place of this low
   grass, tall grass and bushes; the trees, bananas and vines stay.
7. **Props** — `PropPackImporter` (`Bayanihan > Props > Import Packs`) and `PropBuilder`:
   - jeepneys at the kerb of wide streets (never on the two mission streets, checked against `BoatReach`);
   - corrugated roof sheets leaning on shacks (no collider), buckets on roofs;
   - hollow-block stacks and rubble beside houses, barriers on the levee. No people: whoever stands on a map is part of its mission.
   - The roof, bucket and vegetation OBJs had no `.mtl`: the importer reads them piece by piece and colours them from
     the material names. Concrete blocks had no mesh: they are drawn from boxes.

8. **Terrain** — `TerrainBuilder` runs last. It turns the real elevation (`Docs/Maps/mabuhay-elevation.json`, SRTM 30 m,
   from `fetch_mabuhay_elevation.py`) into a `MapHeightField` (`Assets/Generated/MabuhayGameplay/MabuhayHeights.asset`):
   - smoothed over 45 m and taken relative to the hall;
   - scaled ×0.8 and softly held between −1.5 and +4 m about the ground level;
   - held at the ground level within 16 m of the mission route (easing back over 40 m), so the rescue keeps its depth;
   - raised to at least +1.75 m under candidate evacuation sites away from the route.

   It then replaces the flat ground with 64 m chunks, still named `Ground`, and bends the flat layers (lot tints,
   streets, paint, blocks, walls, wires) over them. It lifts everything that stands: a house goes to the highest ground
   under it, on a plinth (`Buildings/Plinths`), and whatever rests on something rises with it. It also lifts the plants
   and raises the levee's crest above the edge. At the flood's start about 60 % of the map is under water: the east and
   the creek valley are deep, and the west and south are dry.

9. **Sorting and NavMesh**: `MapFinisher`. Only the materials (`LookBuilder.DressMap`), the roadsides and the greenery come after it.
   - **Sorting:** it files the finished map by category under `BarangayMock`:
     - `Terrain`: the ground, the lot tints, the streams, and `Foundations` (the plinths);
     - `Roads`: the surfaces and paint, plus `Street Furniture`;
     - `Residential`: the `BAY_I_` rows;
     - `Commercial`: the `BAY_F_` rows and the plain blocks;
     - `Landmarks`: the models, plus `Compound Walls` and `Signs`;
     - then `Foliage` and `Props`.

     Find groups with the `MapGroups` paths (`MapGroups.Ground`, `MapGroups.Houses(root)`, …): the builders before it
     work on the map as they lay it out.
   - **Tiles:** it cuts every plain mesh wider than 96 m (not the rows, compound walls, foliage or props) into 64 m tiles, each a child
     named like the mesh with its own collider (`MeshTiler`, `Tiled_Meshes.asset`).
   - **NavMesh:** it bakes a `NavMeshSurface` (humanoid, from the colliders) to
     `Assets/Generated/MabuhayGameplay/MabuhayNavMesh.asset`. Everything under the flood's starting level is marked not
     walkable, so it covers only the dry land (about 28 ha). Nothing walks on it yet.
10. **Roadsides**: `RoadsideBuilder` (`Roads/Roadside`), on the finished map and on its own from `Bayanihan > Roads > Dress Roadsides`. It
    moves nothing that stands and bakes the NavMesh again.
    - **Walls** 0.3 m off the edge of every street (service lanes and up) wherever no building is within 3 m, and across gaps up to
      4 m wide between two houses' fronts: hollow blocks (some a course short, bars showing) or old roofing sheets on posts, changing every
      few bays. 2.25 m over the ground, so about 1.2 m over the starting flood on the mission route.
    - **No wall** on a street, path or stream, along a landmark or walled compound (they have their own front), near the boat,
      the hall, a resident's place or a post, or in the WalterMart and Macaria zones. The open land across Bagumbayan Street from the hall
      is Macaria's, so it stays open.
    - **Ways stay open:** a flood fill from the boat, before and after, with stand-ins for the debris jams (solid only while the game runs).
      Everybody must stay reachable by boat and swimmer, by a way as wide as it was (up to 6 m, so floating debris can be passed), from as
      easy a throw, and not more than about 15 % + 12 m longer; so must the hall and the open water of the big lots. Walls in the way are
      left out; the build prints each way's length.
    - **Kerbs:** a gutter, a worn yellow kerb and a raised sidewalk along both sides (plain concrete on service lanes), stopping where another
      street joins. Drain covers every 7–21 m, about half of them broken or gone; none where the flood hides them.
    - **Lines:** poles where a street had none for 23 m, a sagging bundle of three cables from pole to pole, coils of spare cable, and lines
      to the nearest houses.
    - **Cost:** one material (`Resources/Looks/Roadside.mat`) on one texture sheet, drawn by `Docs/Roadside/make_roadside_atlas.py`; one mesh a
      tile in `Roadside_Meshes.asset`. Kerbs, covers and lines have no colliders. Walls go at 75 m on Low, kerbs and lines at 65 m, in the fog.
11. **Greenery**: `GreeneryBuilder` (`Foliage/Greenery`, a `GrassField`), last of all, and on its own from `Bayanihan > Foliage > Refresh
    Greenery`. About 127,000 plants of 39 kinds on every open spot:
    - **Kinds:** `GreeneryPlants`, one recipe each, made of the shapes in `GreeneryMesh`: short (three lawns, paragis, makahiya, wedelia,
      daisies), medium (cogon, guinea grass, sedges, pigweed, ferns, gabi), long (talahib, tambo, cattails, napier), shrubs (gumamela,
      santan, San Francisco, bougainvillea, papaya, kamoteng kahoy, pandan, tanglad), weeds at the foot of walls and creepers over them.
    - **Where:** each kind has a range of ground above or below the flood (nothing is planted that the flood hides) and its own place in a
      slow pattern over the map, so neighbouring stands are different mixes. Lower near houses and streets, long in the open. Under 0.5 m
      before shopfronts and round landmarks on dry ground.
    - **Not there:** streets, waterways and the places `FoliageBuilder.KeepClearOf` names. WalterMart and Macaria have the new plants too (the owner's
      decision, 2026-12-23); it is the only thing the overhaul changes there.
    - **Cost:** three versions of each plant (near, middle from 24 m, far from 62 m, nearer on phones), one material
      (`Materials/Foliage/M_GrassGreenery.mat`), one draw call for each kind and version. No colliders: the boat goes over the plants,
      which lie down under it and lean away beside it (`BayanihanHull.hlsl`; the undergrowth's bananas and vines too, trees not).
    - A new plant is one line in `GreeneryPlants.All` and one method; then refresh, save the scene, and raise the count in `GreeneryPlantsTests`.

**Performance.** All the houses of both packs share one material (`Assets/Materials/BAY_HousePalette_Shared.mat`): the
180 models each carried an identical copy. Static batching therefore merges the rows. The 155 street models have a material
and three small textures each (colour 512, bumps and gloss 256), so they stand on street fronts only; on 23 December 2026 they
added about 70 MB of textures in the editor and left 5–8 % fewer objects and about as many triangles in view.
Each row unit has a cull-only
`LODGroup` (`RowBuilder.CullBelowScreenHeight`, 1.5 % of the screen's height), so far houses are not drawn. From the
boat's start, meshes in view go from 3.8M triangles and 6,175 renderers to 1.1M and 1,471 (19 Nov 2026, counted in the
editor, with the boat then starting 46 m along Bagumbayan Street). The crew now starts beside the Barangay Hall, in the denser middle
of the map: measured the same way in the editor (Game view stats, High, shadows and grass included), the new start draws about
2.7M triangles and 5.6k batches against 2.4M and 5.0k at the old one, about 12 % more. High's LOD bias was then lowered from the PC
level's 2 to 1 (`GameplayQuality.High`), which measured about 16 % fewer triangles at the hall start (2.17M to 1.83M in one session)
with no visible change in the start view, so the hall start now costs less than the old start did. On 23 December 2026 it went to
0.65 (decision 22). The editor's frame statistics
are noisy in the background, so treat these as rough. That does not count the instanced grass and plants, or the shadow passes. The last build step then cuts
the whole-map meshes (roads, lot tints, streams, plinths) into 64 m tiles (`MeshTiler`), so only the tiles in view are
drawn. On phones the GRAPHICS setting shortens the view, thins the grass and drops the houses nearer
(`GameplayQuality`): see "Running on phones" in `Docs/Project/Overview.md`.

The map is drawn at real size (`MabuhayGameplayBuilder.MapScale` = 1): houses, streets, the crew and the boat are in
proportion. The Mabuhay flood uses its own murky, see-through material (`Water_Mabuhay.mat`).

Keep in mind: the ground level is y −1 and the water y 0, but the ground rises and falls from that level
(`MapHeightField.Sample`). On the mission route it is −1. Anything shorter than about 1.2 m on flooded ground is under
water: put it on a roof or the levee, or make it debris. Tests: `MabuhayLevelTests`, `MabuhaySmokeTests`, `MabuhayPropTests`, `MabuhayGroundTests`, `MabuhayRowsTests`, `MabuhayLandmarkTests`, `MabuhayRoadsideTests`, EditMode `RoadNetworkTests`, `GreeneryPlantsTests`.

## Manila: merged for drawing

Manila (`Gameplay.unity`) is some 21,700 loose parts. **Bayanihan > Look > Merge Manila Map** (`MapMerger`) joins them by
material and area into `Assets/Art/Meshes/Manila_Merged.asset`; `MergedMap` hides the loose parts' renderers when the game
starts. Their colliders stay. **Run the menu again after changing the Manila map**, or the change will not show in Play mode.
Small things (cables, rails, posters, lettering) are left out far off, by material name (`MergedMap.Small`).
