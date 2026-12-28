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

## 7. Burnt houses, street, effects, people: done

24 burnt prefabs (6 burnt out, 5 half burnt, 13 scorched) from `Bayanihan > Fire > Build Burnt Kit`, stood by `FireHouses`, with ash on the ground and soot on all within 60 m; the street, station and hall (`FireStreet`); air, smoke, flames, wet ground (`FireAir`, `FireFilter`, `WetGround`); sounds; masks, cane, cloths, coughs (`FireWear`); the white house as the fourth home the fire can take. Seen in `Fire_views`. EditMode: `BurntKitTests`, `FirePoseTests`. Fixed on the way: a kerb held back whoever walked slowly.

## 8. HUD, sound and review: done

Two rounds of art review, by an agent that built none of it. Fixed: rooms too dark on a phone, flames that hung in the air, a jet nobody saw, hard soot edges, plants on the
footpath, job markers over people, the mask in front of the camera, the camera inside a burnt shack. The crew wears turnout gear, and the partner a black helmet
([[People]]: the new cast came in at the same time, at the owner's request).
