# Fire Mission 1: progress

Plan: [[Fire Mission 1 Prompt]]. Branch: `fire-mission-1`, from `earthquake-mechanics`. Newest phase last.

Before anything was changed, all 507 EditMode tests passed.

| # | Phase | State |
|---|---|---|
| 1 | Data and flow | Done |
| 2 | Shared parts opened up | Done |
| 3 | Dry scene | Done |
| 4 | The row | Done |
| 5 | Fire and water | Done |
| 6 | Rescues | Done |
| 7 | Burnt houses, street, effects, sound | In work |
| 8 | HUD, text, balance | In work |
| 9 | Performance and final checks | |

## 1. Data and flow

- New items Maskara and Bareta, with models for the packing stage; new needs, situations and sounds, all added after the last value.
- `Resources/Maps/MabuhayFireMission.asset`, made by *Bayanihan > Fire > Build Mission 1 Asset* (`FireMissionBuilder`).
- The mission card, the map choice and the loadout with five cards.
- Checked: EditMode 529 of 529; the flow, packing and selection play tests 10 of 10; both loadouts looked at.
- **Open:** LAUNCH has no scene to open until phase 3. Its test is added there.

## 2. Shared parts opened up

- `EarthquakeSceneBuilder` builds from a `Plan` (scene, folder, streets, places, lots) in steps any mission on land can use; `QuakeRoute.Plan` is the earthquake's.
- `LandAtmosphere` under `QuakeAtmosphere`, `WetTarget` under `KitchenFire`, `WaterJet` under `FireHose`, `HandoverPoint.takesAll`.
- The hydrant's place, the note on riding and the debris warning come from the mission asset.
- Checked: the rebuilt earthquake scene has the same objects, names and places (0 of 4929 differ); its 40 play tests pass; EditMode 529 of 529.

## 3. Dry scene

- `MabuhayFire.unity`, made by *Bayanihan > Fire > Build Mission 1 Scene* (`FireSceneBuilder`); every place is a number in `FireRoute`.
- No water, rain, boat or tractor. The hall takes every tag. The footpath makes 80 m of the road's 285 m.
- Checked: everybody and the hall joined on foot, both vehicles drive their ways, `MapCheck` finds nothing.

## 4. The row

- `FireRow`: three units with rooms and furniture, 1.1 m doorways, 2.8 m ceilings. The player crouches under smoke by themselves.
- Checked: every room and the alley walked, the camera never inside anything solid.

## 5. Fire and water

- `FireUnit` (heat, smoke, burnt walls), `FireGround` (spread at 150 s, smoke, doorways), `HandLine` (the nozzle, the partner), the hydrant joined by hand.
- Checked: knocked down and put out, flares up after 45 s, spreads at 150 s and 300 s, 25 m of hose, shock at the live line.

## 6. Rescues

- Carried in the arms (`LandCase.Step.InArms`), Bimbo's `HidingPlaces`, Ana's `Restless`, the tanod's `CrowdLine`, one volunteer (`Helpers` with one person), "Nasaan si Lyka?", pieces falling off the fire, *THE FIRE* in the report.
- Checked: `FireRescueTests`, one for each resident, one for the four packs with an item missing, the crowd and the falling pieces. The 40 play tests of the earthquake passed before these changes to the shared parts; they run again in phase 9.

## 7 and 8. In work, stopped on 26 December 2026

Done and compiling, but **not yet played or looked at** in this state: sounds and `FireSoundscape`, the air, smoke, flames, wet ground (`FireAir`, `FireFilter`, `WetGround`), the street, station and hall (`FireStreet`), the HUD (`FireHud`; its EditMode tests pass), `FireBot`, the performance test and the fixed views. The scene builds with all of it.

The 23 fire and rescue play tests passed just before these were joined in. Changed since then and to be tested again: a tap on the big button leaves the cab beside the hydrant (holding connects it), Rico no longer weakens in clean air, the volunteer heeds a fire that flares up, the partner gives up what cannot be reached, the hydrant stands at M 350.6.

**Half done, not committed:** `BurntKitBuilder` with its changes to `RuinCutter` and `RuinKitBuilder` (three half burnt houses are over the triangle budget; `FireHouses` and `BurntKitTests` are not written), `FireWear` (mask, cane, towels, coughs).

**Next:** look at `Fire_views`, run the fire tests again, finish the burnt houses and `FireWear`, add the house beyond the row as the fourth `FireUnit`, then the bot, balance, performance, both old bots and the whole suites.

**Seen, not fixed:** blue slivers at the row's east edge. In the earthquake: `QuakeProps.Make` drops the mesh of a prop whose name is used twice (some belongings, a tent, mats and jugs are invisible there), and CLEAR is drawn pale on the big button.

**First run with everything joined in:** 6 of 7 play tests passed (hand line, hose length, hydrant, Rico, two of the effects). `FireEffectsTests.Water_leaves_a_puddle_and_the_smoke_thins_once_the_fire_is_out` fails (expected 1, was 0): cause not looked into. `Fire_views` runs, but `04_row_front` has its camera inside a wall and must be moved; the other pictures have not been judged.
