# Rebuilding Mabuhay

Change the builder, then rebuild — never edit `MabuhayGameplay.unity` by hand.

| Menu (`Bayanihan >`) | When |
|---|---|
| Rebuild Barangay Layout | the GeoJSON or overrides changed |
| Make Placeholder Prefabs | house or landmark models changed |
| Foliage > Import Pack | the foliage pack changed (also adds the low-poly trees) |
| Props > Import Packs | a prop pack in `Assets/3D Models` changed |
| Buildings > Import Building Kit | the building models changed (rerun `make_buildings.py`, copy the GLBs to `Assets/3D Models/Buildings`) |
| Roads > Import RoadKit | the RoadKit changed (`Source Assets/RoadKit.zip` → `Assets/3D Models/RoadKit`) |
| Asset Output > Import New And Changed | models arrived in `Source Assets/Asset Output` (see below) |
| Asset Output > Import And Rebuild Mabuhay | the same, then the whole map, then the map sheet |
| Asset Output > Write Map Sheet | to see what is on the map now (`Source Assets/Map Layout`) |
| **Build Mabuhay Gameplay Scene** | everything else: map and streets, the rows of houses and shops, level, murky water, street furniture, walls, foliage, props, then the terrain (everything is draped over the real elevation), the roadsides, and last the greenery, in that order, then saves |
| (outside Unity) `python3 -I Docs/Maps/fetch_mabuhay_elevation.py` | to refresh the elevation (`--offline` rebuilds from `Docs/Maps/raw`) |
| Roads > Dress Roadsides | only the walls, kerbs, drain covers and lines along the streets, on the open scene (save it afterwards) |
| Foliage > Refresh Greenery | only the grass, weeds, shrubs and creepers of the open ground, on the open scene (save it afterwards) |
| (outside Unity) `python3 Docs/Roadside/make_roadside_atlas.py` | to redraw their texture sheet |
| Props > Place On Open Map | only the props, on the open scene |

From the Unity MCP or the `unity` CLI: `MabuhayGameplayBuilder.BuildAndSave(false)` in an eval does the same as the menu. The
build takes over a minute, longer than the CLI's 5 s eval limit, so queue it with `EditorApplication.delayCall` and have it
write its result to a file. Afterwards run
`MabuhayLevelTests`, `MabuhayRowsTests`, `MabuhaySmokeTests` and `MabuhayPropTests` (see [[Running Tests]]).

## Models from the 3D Asset Creator

`Source Assets/Asset Output` is a link to the 3D Asset Creator's `output/` folder (it is outside this repository, so each
computer needs its own link). `OutputAssetImporter` copies each new or changed asset to `Assets/3D Models/From Output`,
sets up its textures, URP materials and prefab, and puts it on the map by the `asset.json` beside it:

- `residential` or `commercial`: one more model for the rows. Where the street photos show it is in
  `Docs/Maps/mabuhay-street-plan.json`, a copy of the Asset Creator's `street_plan/street_plan.json`: copy it again when that changes;
- `landmark`: that landmark's own model, put before the old entry in the placeholder library, which stays;
- `building`: an ordinary building's own model, in place of its plain block or houses;
- `placed`: stands at the spots it lists (`PlacedAssetBuilder`, `BarangayMock/Placed Assets`), and the row units in the way go;
- `none`: in the project, off the map.

An asset that breaks a rule (too heavy, wrong size, inside WalterMart or Macaria, on a mission street) is refused with the
reason in `Source Assets/Asset_Output_Report.md`. A landmark inside a protected zone can be given a new model only if its
layout id is added to `OutputAssetImporter.OpenInsideProtected`. The full rules are in the Asset Creator's
`MAP_MASTER_PROMPT.md`. Tests: `OutputAssetImporterTests`.
