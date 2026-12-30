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
| 7 | Burnt houses, street, effects, sound | Done |
| 8 | HUD, text, balance | Done |
| 9 | Performance and final checks | Done, except on a real phone |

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

## 7. Burnt houses, street, effects, people: done

24 burnt prefabs (6 burnt out, 5 half burnt, 13 scorched) from `Bayanihan > Fire > Build Burnt Kit`, stood by `FireHouses`, with ash on the ground and soot on all within 60 m; the street, station and hall (`FireStreet`); air, smoke, flames, wet ground (`FireAir`, `FireFilter`, `WetGround`); sounds; masks, cane, cloths, coughs (`FireWear`); the white house as the fourth home the fire can take. Seen in `Fire_views`. EditMode: `BurntKitTests`, `FirePoseTests`. Fixed on the way: a kerb held back whoever walked slowly.

## 8. HUD, sound and review: done

Two rounds of art review, by an agent that built none of it. Fixed: rooms too dark on a phone, flames that hung in the air, a jet nobody saw, hard soot edges, plants on the
footpath, job markers over people, the mask in front of the camera, the camera inside a burnt shack. The crew wears turnout gear, and the partner a black helmet
([[People]]: the new cast came in at the same time, at the owner's request).

## 9. Performance and final checks

Run on 2026-12-30, after the bug hunt over the whole game (decisions 176 to 189).

- **EditMode:** 679 of 679.
- **PlayMode:** the full run gave 393 of 399, 5 failed, 1 skipped (it reads a file that is only in the project). The five, all fixed and passing since: Nico
  stood inside a house (two tests), the volunteer stepped aside to where nobody can walk, and two tests were wrong themselves (one stood in a wall, one took
  the Editor's phone simulator for a touchscreen; that one needs a window, and is skipped without). The map and film they touched were rebuilt, and
  their groups ran again: earthquake 43 of 43, fire 35 of 35, film and menu 46 of 46.
- **Playthroughs by the bot:** the fire, all ten saved with 45 s to spare; the earthquake twice (both of the test's cases), all ten with a minute to spare; the flood.
- **Frame, at worst, at the default 60 degrees** (triangles / draw calls; budgets High 2.0 M / 3,500, Medium 800 k / 2,300, Low 200 k / 600):

| Map | Low | Medium | High |
|---|---|---|---|
| Mabuhay, fire | 185,961 / 342 | 738,805 / 1,193 | 1,611,213 / 1,886 |
| Mabuhay, earthquake | 173,607 / 483 | 706,436 / 1,760 | 1,787,310 / 3,143 |
| Mabuhay, flood | 184,932 / 398 | 595,050 / 1,313 | 1,403,541 / 2,289 |
| Manila | 164,547 / 475 | 414,049 / 987 | 636,539 / 1,462 |

- **Over budget:** with FOV set to 110, up to 238 k on Low and 1.04 M on Medium ([[UI and Settings]]).
- **Not checked:** frame rate, heat and memory on a real phone; signing in with a real account; how the mission feels to a person.
