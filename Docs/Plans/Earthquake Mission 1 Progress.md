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

## The move to the south of the barangay (24 December 2026)

The owner asked for another part of the map, residents much further apart, and a check of the whole map. The table and the numbers above are of the first
version, on Bagumbayan and A. Mapalad Streets. Where it is now: [[Earthquake Mission]]; the choices: `DECISIONS.md` 90 to 96.

**The whole map.** `MapCheck` walks every named street. It found 27 faults on the flood's map, so on both: ground across San Jose Street at the bridge, a shop block standing on
Hebron and P. Barabat Streets, another at the end of A. Mapalad Street, slabs of sidewalk through Purificacion Street, ground through P. Barabat Street. `RoadClearer` puts them right.

**Found by the bot on the new route:**
- The vehicles stopped dead at a kerb where the street also dips: their boxes now start 0.55 m up.
- The hospital's staff stood where an ambulance has to turn round.
- A vehicle between a pole and a bystander was never offered the way back to the road.
- A parked jeepney stood in the mouth of a crossing.
- The fire truck cannot turn round in a street. It is as long as they are wide: a tip says to go on round the block.
- Mila and Kiko, hurt but not badly, had turned Red before the crew could reach them: people now get worse 1.8 times as slowly as in the first version, like the clock.

**After the art review.** Somebody who had not made them judged the pictures. Fixed: people stood ankle deep in the sidewalks (nothing solid was there), mats lay under the
lawn, Dodong lay on his wall instead of under it, the kitchen fire hardly showed on LOW, Ben's slab hung in the air, neighbours wore the residents' orange, the creek
was still the map's blue, and the live line began beside its pole. Left: the loose house wires that end in the sky.

**Checked there.** The bot saves all ten; the last two are handed over at 927 s of the 1,080. Worst view beside every resident, during the aftershock: Low 171,770
triangles and 504 draw calls, Medium 698,985 and 1,772; High not measured. Frame times on a real phone are not measured either. The flood's bot still saves its ten on the
repaired map (282 s, 1,510 points); in one of three runs it missed Lito, who drifts, while other tests ran beside it. A bot run can also fail on an error that is not the
game's: the AI Assistant package's helper closes itself after three minutes and says so as an error. Run it again.

## Light, sizes and buttons (25 December 2026)

The owner asked for effects and a filter of the earthquake's own, at the flood's standard; for vehicles that fit the streets; and for a button that says what it does at that moment.
What there is now: [[Earthquake Mission]]; the choices: `DECISIONS.md` 101 to 108.

**What the pictures and the tests found:**
- The crew sat with their feet on the seats: every head came out of the roof, before the change of size too.
- The smaller tractor could no longer reach Dodong's wall from the street. Its reach is 7.3 m again; the joints stretch to 6.2 m, so at the very end a piece hangs up to a metre off the bucket.
- The first filter was all amber and brought the houses close to the orange kept for people. An art review by somebody who had not made it asked for less, and for more dust, birds one can see, softer shade and
  darker road holes.
- The partner stood between the player and the person to be helped, or on a roof.

**Checked there.** Worst view beside every resident, during the aftershock: Low 170,103 triangles and 508 draw calls, Medium 705,615 and 1,862. The bot saves all ten; the last two are handed over at 843 s of
the 1,080, 84 s sooner than with the big vehicles. The flood's tests and its bot pass too. The two halves of them: 278 tests, one skipped; the test of the mouse pointer needs a window and passes in one.
Not checked: High, frame times on a real phone, and the smear and grain in motion on one. The pictures of the HUD in the aftershock show coloured edges on it that the game does not have: the capture draws the HUD through the camera.

## Clues for the vehicles, and passengers (25 December 2026)

The owner asked that every vehicle's job works and is announced: debris says it needs the tractor, and a vehicle says where it is needed. And that residents can ride in the ambulance and the fire truck, not in the
tractor. What there is now: [[Earthquake Mission]], "What tells the player which vehicle to use" and "Riders"; the choices: `DECISIONS.md` 109 to 111.

**What the pictures and the tests found:**
- The marker to the next job lay behind the RADIO and LIGHT buttons. Markers and cards now keep clear of what is on the screen's edges.
- If the flood's film was taken away before its first frame, the controls stayed locked for up to a minute. It lets go now (`IntroCutscene.OnDestroy`).

**Checked there.** The bot plays the whole mission with every vehicle and saves all ten; the last is handed over at 842 s of the 1,080.

## Five new mechanics (26 December 2026)

Design: [[Earthquake Mission 1 Mechanics Prompt]]. What there is now: [[Earthquake Mission]]; the choices: `DECISIONS.md` from 112.

**Phases 1 to 3: the signs and the tag, the stepped lift, cover and the closed street.** What the pictures and the tests found:
- The rescuer's back hid the patient while a tag was given: the camera now goes to the side. The partner filled the view: they are not drawn when they stand right before the camera.
- The first rubble across the street shut out people too. It leaves a metre and a half now: people pass, the ambulance (1.67 m) does not.
- The first cover pose read as standing with a bent back. They sit back on their heels now.
- The scene builder's list of what is wrong (`!!`) is only written to the log by its menu item, not by `BuildAndSave`. Batch builds have to call the menu's method.

The test *The wall is not lifted without the Kalso nor while the ground shakes* held the old lift and was replaced by three about the steps.

**Phases 4 and 5: call and listen, and the neighbours.** What the pictures and the tests found:
- The arc that shows where a knock comes from was switched on but never drawn: it had no `CanvasRenderer`. The first test only asked whether it was switched on. It asks for the drawn mesh now.
- One end of the stretcher was carried by a small child. The three pairs are grown-ups now.
- With the buttons on the left, on a 20:9 phone, the tags and the radio lay on the minimap. The map makes room while somebody is being checked, and RADIO and LIGHT sit over CALL.
- The signs beside somebody lying at the player's feet ran off the bottom of the screen.
- The tractor has two jobs at the start, not three: nobody has reported the slab yet.

**What the art reviewer found, and what was done:** the banner said TAKE COVER to somebody still beside a wall (it says GO TO OPEN GROUND until they are there); nothing said that people can pass the closed street (a marker does); the lifting bar turned the
same green as its mark (it stays orange); ASK did not say for what (it does); the signs were hard to read on a sunlit wall (darker panels), and the live wire's distance was hidden with the map (it stays).

**The bot,** through the on-screen controls, saves all ten: last handover at 889 to 929 s with the neighbours and 896 s without, of 1,080 s (842 s before the five mechanics). It waits for them
instead of doing something else meanwhile, so it gains only seconds.

**Sentences for an expert to check** (Bureau of Fire Protection, Red Cross or the local disaster office). *Not yet checked by an expert:*
- "Walks alone: green. Needs help, but breathes and answers well: yellow. Breathing or answers are wrong: red." and the signs in `EarthquakeMissionBuilder.Signs`
- "The tags here are a simplified START: the real one also checks the pulse, counts, and has its own version for children."
- "During shaking: duck, cover and hold. Aftershocks can bring down what is already cracked."
- "Real aftershocks can come without warning."
- "Get to open ground!", "Get down and cover your head.", and at the wheel: stop in the open and stay in the vehicle
- "Trapped? Knock instead of shouting. It carries further and saves your strength."
- "A little at a time: let go in the green, and a block goes under it."
- "Delikado diyan. After you, Kuya.": neighbours without training stay away from live lines, fire and walls that are not on blocks

**Placeholders:** the icons (`QuakeIcons`), the sounds (made by a script, not yet judged by ear), and the call and the neighbours' words, which are text without a voice.

**Tests on the finished code (26 December 2026):** EditMode 507 of 507; earthquake play tests 40 of 40 and the bot; the flood's play tests and its bot, all but one skipped by design. *Pausing frees the mouse* needs a window: it fails in batch mode, as before, and passes in one.
They also found an older fault: another scene loaded before the film's first shot left the screen black for good (`IntroFlow.WatchStart`). Fixed, with a test.
