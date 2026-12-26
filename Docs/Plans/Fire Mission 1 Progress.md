# Fire Mission 1: progress

Plan: [[Fire Mission 1 Prompt]]. Branch: `fire-mission-1`, from `earthquake-mechanics`. Newest phase last.

Before anything was changed, all 507 EditMode tests passed.

| # | Phase | State |
|---|---|---|
| 1 | Data and flow | Done |
| 2 | Shared parts opened up | Done |
| 3 | Dry scene | Next |
| 4 | The row | |
| 5 | Fire and water | |
| 6 | Rescues | |
| 7 | Burnt houses, street, effects, sound | |
| 8 | HUD, text, balance | |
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
