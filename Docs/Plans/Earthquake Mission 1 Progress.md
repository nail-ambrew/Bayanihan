# Earthquake Mission 1: progress

Spec: [[Earthquake Mission 1 Prompt]]. How it works: [[Earthquake Mission]]. Branch `earthquake-mission-1`.

**Before:** commit `d713c0e` holds everything that was uncommitted. EditMode then: 411 of 411 passed, so no old failure is to be told apart from this work.

| Phase | State | Notes |
|---|---|---|
| 1 Data and flow | done | Mission asset, item list, catalogue, loadout. `EarthquakeFlowTests` goes from the menu to the mission and back to the flood |
| 2 Dry scene | done | `EarthquakeSceneBuilder`. 19.8 MB; every station, the hall, the field and the exit are joined on foot |
| 3 On foot | done | `FootRescuer` and the partner; the whole route is run by a test |
| 4 Vehicles | done | Ambulance, fire truck, tractor. Each drives from the hall to its furthest job; a wedged one can be put back |
| 5 Rescues | done | Fire, slab, wall, tree and line, stretcher, escort, handover, desk, report |
| 6 Ruins and street | done | 316 houses within 60 m: 15 % standing, 44 % cracked, 26 % broken, 12 % collapsed. Nothing in the protected areas |
| 7 Aftershock and effects | done | At 240 s for 10 s; vehicles pause, nobody is cut off, calm with Reduce Motion |
| 8 HUD, text, balance | done | The bot saves all ten in 509 s of the 600 s, in real time and with real joystick and button input |
| 9 Performance, final checks | done | See below |

## Performance (worst view beside every resident, during the aftershock, all three vehicles near)

| Preset | Triangles | Budget | Draw calls | Budget |
|---|---|---|---|---|
| Low | 177,085 | 200,000 | 447 | 600 |
| Medium | 665,112 | 800,000 | 1,487 | 2,300 |
| High | not measured | 2,000,000 | not measured | 3,500 |

Frame times on a real phone are not measured.

## The two looks at the pictures

1. *Art reviewer:* street damage buried under the asphalt; the two Red residents sunk into the ground; the court in marker orange; a tractor hiding the first view; Ben's door behind a pole and a neighbour.
   Also: a cable hanging from the sky, a hidden hospital sign, marks on top of each other on the minimap, grass in the tents, smoke in dots, and five views over LOW's budget. All fixed.
2. *Second look:* the court's concrete was smeared, the smoke still blotchy, the flagpoles orange, the hospital sign half behind a fence, two views just over LOW's budget. All fixed.

## Found by the bot at the end

- Somebody who follows the crew stops where they are when it drives off. In the middle of the street that held the ambulance for good: they now step aside (`LandCase.MakeWay`).
- A neighbour stood in the turn of the connecting street. The builder now names anybody who stands in the vehicles' way.
