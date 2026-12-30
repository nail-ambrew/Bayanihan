# Fire Mission 1: Unang Alarma

Ten residents of a row of three rented units and the street around it, eight minutes, one fire that spreads. The player is on foot with a partner, and drives a
fire truck and an ambulance. Everybody goes to one place, the Barangay Hall. Design and values: [[Fire Mission 1 Prompt]]. Progress and what was tried: [[Fire Mission 1 Progress]].

**To play it:** PLAY > Offline > Fire > Mission 1 > pack four items > LAUNCH.

It is the third mission on land's rules: read [[Earthquake Mission]] first. Only what is different is written here.

## Where it is played

A. Mapalad Street from the corner of Bagumbayan to its east end, and Bagumbayan as far as the hall. The crew starts at the fire station in the east, the ambulance
stands at the hall. A footpath joins the row and the hall: 80 m on foot, 285 m by road. `FireRoute` holds every place as metres along a street and to its side. It waits with two wheels over the kerb, so that all of it stays outside Macaria's 5 m.

## How it hangs together

| Part | Where | What it does |
|---|---|---|
| `FireGround` | in the scene | The fire as a whole: which unit is next and when (150 s, 300 s), what smoke and burning doorways do to the player, everybody's surroundings, who asks after whom, the report's *THE FIRE* |
| `FireUnit`, `FireRoom` | on each unit of the row | Heat, smoke, how black it is, its openings and rooms. Burning, smouldering (flares up after 45 s), out, or lost |
| `FireBody`, `FlameCard` | beside it | What can be seen of it |
| `FireHose` | the fire truck | The cannon: only when parked; its tank lasts until the hydrant is joined (`connects`) |
| `HandLine` | the fire truck | The nozzle: 25 m of hose, in the player's hands or the partner's |
| `WetTarget` | base of what water helps | `FireUnit`, `HotTank` (Celso), `HeatingWall` (Joan) |
| `JammedDoor`, `DownedLine` | obstacles | Pacing's door needs the Bareta, Liza's the power cut |
| `HidingPlaces` | in the back room | Bimbo: three places to look into, then calm him. `Conceals(id)` hides him from everything else |
| `Restless` | in the scene | Ana, who runs for the door until somebody stops her |
| `CrowdLine` | in the scene | The people who watch, the tanod and his rope |
| `Helpers` with nobody second | in the scene | The volunteer, from 100 s on; takes all Green followers at once |
| `LandCase.Step.InArms` | every resident | There is no Stretcher: whoever cannot walk is carried (`MissionDefinition.carryInArms`) |
| `FireStaging.Beyond` | in the scene | The white house west of the row: the fourth `FireUnit`, with nobody and no rooms in it |
| `FireHouses` | the builder | Which house near the row is burnt out, half burnt, scorched or sooted, the ash on the ground, and the worn footpath to the hall (paint only) |
| `FireAir`, `FireFilter`, `WetGround` | beside `FireAtmosphere` | Smoke, ash and embers; what smoke and heat do to the picture; puddles and wet walls |
| `FireSoundscape`, `FireWear` | in the scene | Sounds; masks, cloths, Celso's cane, coughs, a child's hand in the player's |
| `LooseDebris.burning` | in the scene | What falls off the row and from its ceilings, after a second of crackle and sparks |

## Rules worth knowing

- **Nobody is ever shut in.** A burning doorway only stops whoever comes from outside; the hose can always be put down; a wedged vehicle can be put back.
- **Smoke** makes the player crouch by themselves. Without the Maskara they turn back to outside the nearest door, and it counts against a clean run.
- **A missing item** locks out everybody whose row in the prompt names it, and no one else. A test checks all four.
- Water that lands within 3 m of the live line shocks. So does walking into it.
- Whoever is registered asks for the one of their household nobody has found: the map then shows where to look. A child or teenager says Lola or Lolo to an elder.
- Whoever has been carried out once is not held again by their home flaring up (`LandCase.HeldBy`).
- A roof that has given its warning stays up if the home is no longer burning when it would fall.
- Ana stops running for the door once Bimbo is out, whoever stopped her.

## Rebuilding

Never edit the scene by hand. In this order, each only when what it makes has changed:

1. **Bayanihan > Fire > Build Mission 1 Asset** (`FireMissionBuilder`): residents, items, times, texts.
2. **Bayanihan > Fire > Build Burnt Kit** (`BurntKitBuilder`): burnt houses in `Assets/Prefabs/Burnt`.
3. **Bayanihan > Fire > Build Mission 1 Scene** (`FireSceneBuilder`): from the flood's map, as the earthquake. Rebuild it after every change to that map.

Its last lines say what was placed, and name anything wrong with `!!`: a place that must be free and is not, water out of reach of the best parking.

## What to tune, and where

| What | Where |
|---|---|
| Clock, fire strength, time to spread, condition rates | `FireMissionBuilder` |
| Where anybody or anything stands | `FireRoute` |
| How fast water works, when embers flare up, when a unit is lost | `FireUnit` |
| Smoke height, crouching speed, breath without a Maskara | `FireGround` |
| When the volunteer comes, when the crowd drifts | `FireStaging`, `CrowdLine` |
