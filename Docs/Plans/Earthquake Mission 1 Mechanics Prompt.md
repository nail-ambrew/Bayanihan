# Earthquake Mission 1: five mechanics that make the rescue real

You are the lead session on **Bayanihan: Disaster Rescue Game** (`Game/`, Unity 6000.3.9f1, URP). Earthquake Mission 1, *Unang Yanig*, is finished and playable. Most of its actions are
"hold the button until the bar is full". Replace five of them with small decisions a real rescuer makes: **tag, lift, take cover, listen, ask for help**.

Read first: `CLAUDE.md`, `Docs/Systems/Earthquake Mission.md`, `Docs/Plans/Earthquake Mission 1 Progress.md`, `Docs/DECISIONS.md` (69 to 111), `Docs/ART_BIBLE.md`,
`Docs/Workflows/Running Tests.md`, `Docs/Workflows/Visual Captures.md`. Facts below were checked against the project on 26 December 2026, at commit `532b898`.
If the code disagrees with this file, trust the code and log the difference.

---

## 1. How to work

**Do not ask questions, do not wait for approval between phases, and do not stop at a plan.** The one exception is under *Before you start*.

- When something is unclear, take the simplest choice that fits this file, write it in `Docs/DECISIONS.md` with the reason, and go on.
- When something fails, find the cause and fix it. If an approach fails twice, use a simpler one that still meets the acceptance check, and log it.
- Add a section to `Docs/Plans/Earthquake Mission 1 Progress.md` after every phase: done, next, open problems. If the session is interrupted, carry on from there.
- Commit at the end of each phase, one subject per commit. Every phase leaves a mission that can be played to the end, so the owner can stop after any of them.

**By running this file the owner approves**, for this mission only: the changes to mission flow, controls, HUD and report described here, the changes to scoring in section 4, and rebuilding `MabuhayEarthquake`.

**Not part of this task:** pushing, pull requests, merging, rewriting history, Unity Version Control, deleting assets, buying or downloading anything, adding packages, signing in to any account, `HQ/`.

**Before you start**
1. *Fire Mission 1* (`Docs/Plans/Fire Mission 1 Prompt.md`) changes the same files: `LandMission`, `LandCase`, `GameHud`, `HudShortPrompt`, `EarthquakeSceneBuilder`. The two must never run at the same time.
   If a branch `fire-mission-1` exists and its progress file does not say it is finished, stop and tell the owner.
2. Create the branch `earthquake-mechanics` from the current HEAD.
3. `LilitaOne SDF`, `MergeOne SDF` and `.DS_Store` may show as changed: leave them out. Leave any other uncommitted work alone and say so.
4. Run the EditMode tests once and note any that already fail (483 of 483 passed at `532b898`).

---

## 2. What the player experiences

The crew stops on J. M. Loyola Street. Something is wrong with a house, but nobody answers. The player calls: *"May tao ba diyan? Kumatok kayo!"* The partner raises a fist, the street goes quiet, and from
the left comes a faint knocking. Behind a jammed door are Ben and Kiko.

Further on, the player kneels by Dodong, watches how he breathes, and chooses the red tag. The tractor takes the weight of the wall. *A little.* Stop. The partner slides a Kalso in. *A little more.* Stop.

Then dust trickles from the eaves. The player runs for the open part of the street, gets down and covers. A wall comes down across the lane they came by. When it stops, two neighbours come over: *"Kami na
ang bubuhat."* They take the stretcher, and the player goes on to the next one.

**It succeeds when** a player can say afterwards why they did things in that order, and no mechanic feels like a quiz that stops the rescue.

---

## 3. Rules for all five

- **No new on-screen button.** On foot the THROW place is empty: it becomes CALL. Everything else is the big button, under a name that fits. The three tags are the only new thing to tap, and they show only while tagging.
- **Never stuck, nobody dies.** A mistake costs time or a mark in the report. It never locks a resident out.
- **The clock keeps running** through all of it. Nothing opens a separate screen or pauses the game.
- **Said, shown and heard.** Many phones are on silent: every sound clue also has a picture and a line of text. Tags and warnings use a word and a shape, never colour alone.
- **Taught once, in play:** one short line the first time each mechanic comes up in a mission. No tutorial screens.
- **The flood mission must play, look and score exactly as before.** Shared code gets a branch for land.
- **Time cost is counted.** The bot's last handover is at 842 s of 1,080. With all five in, it must still finish with at least 60 s left.

---

## 4. The five mechanics

### A. Real triage: look, then choose the tag

Today CHECK takes 0.8 s and the game gives the tag. Now the player reads three signs and gives it.

- **Who:** the six who are hurt or pinned: Rosing, Nida, Kiko, Mila, Dodong and Tonyo. Nico, Ben, and Lorna with Ella keep today's quick check, so the pace holds.
- **Flow:** hold CHECK. The rescuer kneels and the camera moves a little closer. Three signs appear beside the person, one each second, as an icon and two or three words. Then three tags to tap: GREEN, YELLOW, RED.

| Sign | Green | Yellow | Red |
|---|---|---|---|
| Can they walk? | Walks alone | Needs help to walk | Cannot get up |
| How do they breathe? | Normally | Normally | Too fast |
| Do they answer? | Clearly | Clearly | Slowly, confused |

- One line above the tags: *"Walks alone: green. Needs help, but breathes and answers well: yellow. Breathing or answers are wrong: red."*
- **The signs are read off the tag the game already works out** (`Survivor.Triage`) at the moment of the check, so they can never disagree with it, and somebody left waiting shows worse signs. Do not change `RescueRules`.
- **Show it on the body too:** the chest rises quicker, the head hangs, or they look at the player. Use small bone poses in `CharacterPoses`.
- Each of the six gets their own words for the signs, in the mission asset. Kiko, for example, has a broken arm and is dizzy when he stands: yellow.
- **Moving away cancels it.** Before the person is moved, CHECK is offered again and the tag can be changed.
- They can be treated before or after tagging, but **not moved without a tag**.
- Keyboard: 1, 2, 3, read through `InputHelper`. The mouse is locked during play, so clicking is not enough.

**A wrong tag:** the person goes where the player's tag sends them. The desk there finds the mistake, checks again for 8 s and then registers them. They score as a green tag (x 1; still half if they had gone critical), and the report says what
the signs were. It does not spoil a clean run.

### B. Lift a little, support a little

Only for **Dodong's wall**. Ben's slab and Tonyo's tree lie on nobody and keep today's single lift.

1. On foot, set the first Kalso (as now, hold 2 s). Without the Kalso packed he stays locked out, as now.
2. The partner stays beside the wall while the player fetches the tractor or gets in.
3. Hold LIFT: the wall rises slowly and a bar fills towards a green band. **Let go inside the band.** The partner sets a block (1.5 s, *"Kalso! One of three."*).
4. Three times. Then the wall rests on the blocks and stays there, and Dodong can be put on the Stretcher.

- **Let go too early:** it settles back onto the last block. No harm, try again.
- **Hold past the band:** it slips back onto the last block with a crack and dust. He loses 0.05 condition, and the report counts one slip.
- The band is about 0.5 s wide, with a sound and a shape change as the bar enters it. A calm player gets it first time.
- During the aftershock a wall on its blocks holds. One that is in the air stays there, as now.
- About 1.5 to 2 s of LIFT for each step.

### C. Safe spots in an aftershock

It still comes at 420 s and lasts 10 s. The warning grows from 5 to **8 s**, so there is time to act on it.

- **At the warning:** the nearest open ground gets a green ring on the road and a marker, *OPEN GROUND 9 m*. The big button becomes COVER.
- **COVER (hold):** the rescuer gets down, head low and arms over it. The partner and whoever follows do the same. With somebody on the stretcher, the crew sets it down and kneels over them. Afterwards everything goes back to what it was.
- **In a vehicle:** stop in the open and stay inside. That is the right thing to do, and the prompt says so.
- **Open ground** is anywhere more than 2.5 m from a damaged wall, a pole, a hanging wire, a `LooseDebris` spot or the place where a `Crumble` lands. The builder works these places out and checks that from everywhere on the route one can be reached
  within 18 m on foot. It names every gap with `!!`.
- **Result:** covering on open ground, nothing touches the player. Not covering, or standing under a wall: a stumble and a mark, as falling debris costs today. No condition is lost.
- **It changes the way:** one more prepared `Crumble` closes a street to vehicles, not to people. The radio says which one, the minimap shows a cross, and the vehicle clues lead round it.

**Where to close it.** The first idea is the school lane, about 120 m along `QuakeRoute.Way.School`. **Careful:** the evacuation area is in that lane at 57 m, and the fire truck cannot turn round in a street. Try it, and drive
all three vehicles out of there afterwards. If one cannot get out in 30 s, close the loop between 340 and 370 m instead and test again. Every resident and all three handover places must stay reachable by vehicle. Nothing falls while a vehicle or a person is under it: it waits until they are gone.

### D. Call and listen

- **CALL** (T, or the THROW button on foot): *"May tao ba diyan? Kumatok kayo!"* Then six seconds of listening. The partner raises a fist, neighbours stop, and wind and music go down.
- **Stand still to hear.** Moving ends the listening. Ready again after 8 s.
- **The answer** is knocking, louder the nearer it is. On screen: an arc at the edge of the view on the side it comes from, thicker when closer, and a line such as *(knocking, left, faint)*.

| Distance | What the player gets |
|---|---|
| Over 60 m | Nothing |
| 60 to 35 m | Faint, and roughly which side |
| 35 to 15 m | Clear, and the right direction |
| Under 15 m | Found, even behind a wall |

- **Hidden people:** *Ben and Kiko* behind their door, and *Nico*, who is frightened and out of sight in the alley (move him up to 10 m). Nico answers from 30 m at most: small children do not always reply. Everybody else can be seen from the street, and answers too.
- **The map no longer gives them away.** Instead of a "?" on the exact spot, the minimap shows an amber circle of 25 m that contains them, not centred on them. RADIO shrinks the nearest circle to 10 m, in place of today's exact marker.
- **Vehicles know only what has been reported.** The fire, the tree and the pinned man are in dispatch's reports. Ben's slab is not: no label over it and no tractor job until somebody is found there. The tractor then says *"Nothing more that we know of"*,
  not *"Nothing left"*. A patient nobody has found yet is shown by the circle.
- Subtitles off hides the spoken line of the call. The arc and the *(knocking)* text always show, because the game cannot be played without them.

### E. Bayanihan helpers

Three pairs of neighbours stand by on the route: near Mila on Espiritu Street, near the San Jose bridge corner, and in the lane beside the school. They wave when the crew comes near with something they can do. The big button says **ASK**.

| Job | What happens |
|---|---|
| **Carry** | They take the stretcher from the player and the partner, up to 40 m, to the back of a parked ambulance, and load it |
| **Guide** | They walk a green-tagged resident to the evacuation area, while the player goes on |
| **Clear** | Light rubble in front of Mila's gate: 10 s by hand for the crew, 4 s with helpers |

- Each pair does one job at a time and then walks back to its place.
- **They are only asked to do what is safe.** They refuse near the live line, the fire, a wall that is not on its blocks, or while the ground shakes: *"Delikado diyan. After you, Kuya."* They cover by themselves in the aftershock.
- If the way is blocked they stop, say so, and hand the person back. Nobody is ever lost: a marker and the roster say who has them.
- The mission can be finished without them. They save time, and that is their reward. The banner and the report name them: *"With help from the neighbours of Espiritu Street."*

### Scoring

No new points. The only changes: a wrong tag scores as green. A slipped lift, and not taking cover, count as marks against the clean run. The priority bonus counts only residents the player has checked.

### Report

One new section, **Decisions**, with a line for each of these that came up: tags right out of those given, and which signs were missed; how the wall was lifted; cover taken or not; people found by listening; what the neighbours did.
End each bad one with what to do next time.

---

## 5. How it fits the code

| Mechanic | Build on | Change |
|---|---|---|
| Triage | `LandCase.Assess`, `GoesTo`, `Offer` | `GoesTo` becomes the player's tag. The real one is kept for the score and the desk |
| Lift | `LiftTarget`, `LiftArm`, `Partner` | A number of steps on `LiftTarget`: 1 is today's lift, 3 is Dodong's |
| Cover | `Aftershock`, `Crumble`, `LooseDebris.IsClear`, `FootRescuer` | `WarningSeconds`, a list of open places from the builder, a cover pose |
| Listen | `LandMission.Look`, `Ping`, `JobsFor`; the minimap in `GameHud` | A listening state, search circles, `reported` on `Obstacle` |
| Helpers | `Neighbour`, `LandCase.CarriedIn` and `Bear`, `FollowPlayer` | A resident can follow somebody other than the player |

- New code goes in `Assets/Scripts/Earthquake/`. Places go in `QuakeRoute` as metres along a street, never as typed coordinates. Words go in `EarthquakeMissionBuilder`.
- The scene is built, never edited: change the builders and rerun **Build Mission 1 Asset** and **Build Mission 1 Scene**.
- WalterMart, Macaria and their 5 m buffer stay untouched.

### Traps in this codebase

1. **The tag already shows before the check.** `GameHud` colours the resident cards, the markers and the roster from `Survivor.Triage`, and the card has a condition bar. All of it must be neutral until the player has tagged them. Search for `TriageStyle.Colour`.
2. `LandCase.Assess` takes the most urgent tag of those who move together: Lorna goes by Ella's. Keep that.
3. `NeedsStretcher` comes from the person's needs and condition, not from the tag. A wrong green tag on Dodong must still ask for the Stretcher and the ambulance.
4. `LandMission.JobsFor` writes "*vehicle* first" from `Obstacle.ClearedBy`. Rubble cleared by hand has no vehicle and would say " first".
5. The big button's word comes from `HudShortPrompt.Buttons`, matched on the action's text, first match wins. Every new action needs a line there and in `LandRules`.
6. During the shaking `LandMission.Best` and `MainAction` return nothing. COVER has to get past both.
7. In the tractor the partner is out of sight, because it has one seat. For the lift he must be standing by the wall, and he must not be left behind afterwards.
8. `LiftTarget` clears itself when the piece is set down at its side. Dodong's wall now stays where it is, so *cleared* has to mean *resting on three blocks*, and he must be reachable from the open side.
9. `Roster.WasMostUrgent` counts everybody found. Now it has to be everybody checked.
10. `QuakeBot` holds one button at a time and drives by `LandMission.road`. It has to learn tags, stepped lifts, cover, calling, and the closed street. It may ask the game for a person's tag, but must press the real buttons.
11. Enums saved as numbers (`QuakeSound`, `Situation`, `PromptGlyph`) grow at the end only. `TouchAction` needs no new value.
12. Vehicles stop for people, and helpers with a stretcher are slow: they keep to the side, and `MakeWay` has to work for them too.
13. LOW is close to its limit: 170,103 triangles and 508 draw calls at worst, of 200,000 and 600. Six more neighbours count, so take six of the bystanders that are there.

---

## 6. Real-world accuracy

People may remember what this game teaches them. Keep to these, and do not add medical detail of your own.

- **Triage** is a simplified form of START, used for adults. The real one also checks the pulse, uses numbers (over 30 breaths a minute, over 2 s for colour to return) and has a separate version for children. Say in the report's advice that it is simplified. The black tag is left out: nobody dies here.
- **Lifting:** rescuers say "lift an inch, crib an inch". Never let the game show anybody reaching under a load that is not on blocks.
- **Listening:** trapped people are told to knock rather than shout, because knocking carries further and saves their strength. The very young, the weak and the unconscious may not answer.
- **Aftershocks:** outdoors, go to open ground away from walls, posts and wires. In a vehicle, stop and stay inside. **Do not teach that birds or dust announce an aftershock.** That warning is the game's, and one loading tip says: *"Real aftershocks can come without warning."*
- **Helpers:** volunteers get simple, safe jobs, under a rescuer's direction.

List every sentence that gives medical or safety advice in the final report, so the owner can have it checked by the Bureau of Fire Protection, the Red Cross or the local disaster office. Until then, call it *not yet checked by an expert*.

---

## 7. Look and sound

- Icons in the style of `QuakeIcons`: walk, breath, answer, ear, cover, helping hands. List them as placeholders.
- Tags are the size of a thumb, in reach of the right thumb, and mirrored for left-handed players. Nothing covers the person's body or face while tagging.
- The Kalso blocks grow under the wall in step with it. The gap is always visible.
- The open-ground ring uses the art bible's safety green and lies above the asphalt's paint (over 0.10 m).
- Poses from `CharacterPoses`: cover, fist raised, faster breathing. No new clips.
- Sounds made in the project, through the mixer: knocking on wood, on metal and on concrete, a block sliding in, a crack for a slip. There are no voices: calls are text only, listed as a placeholder.
- **Reduce Motion:** no camera move for the check, no pulsing arc or ring.
- Check a 20:9 phone with a notch, 16:9, and left-handed controls.

---

## 8. Phases and what each must pass

Each ends with: compiles, no new Console errors or warnings, its tests pass, pictures looked at, notes updated, the bot saves all ten, committed.

| # | Phase | Passes when |
|---|---|---|
| 1 | **Triage** | For all six, the signs match the tag at the start and after waiting. A wrong tag costs 8 s and the bonus, and still ends in SAFE. No colour gives a tag away before the check |
| 2 | **Lift** | Three good steps free Dodong. Too early costs nothing. Too long slips once and counts once. No Kalso, no lift. The slab and the tree lift as before |
| 3 | **Cover** | Open ground within 18 m of everywhere on the route. Covered there, nothing hits the player. All three vehicles still reach every place after the street closes |
| 4 | **Listen** | Ben, Kiko and Nico can be found by sound alone, and by picture alone with the sound off. Nothing points at them before that |
| 5 | **Helpers** | Each of the three jobs works, is refused where it is dangerous, and survives an aftershock, a blocked way and a restart |
| 6 | **Balance and words** | The bot has at least 60 s left, with and without helpers. Every new line is short and fits its place |
| 7 | **Final checks** | Section 9 |

If time runs short, change in this order: length of the signs, blocks and listening; helpers' places and speed; hold times elsewhere. Leave 1,080 s, 420 s, 10 s, two patients and the item rules as they are.

Use the project's agents for work that can run beside yours. `art-reviewer` judges the look and `qa-tester` the tests: never whoever made the thing. Only you change scenes, drive the Editor and commit.

---

## 9. Final checks

- **Tests to add.** EditMode: signs against tags for every resident and tag; every new action has a button word; scoring and report lines. PlayMode: one for each *Passes when* above, plus pause and restart in the middle of tagging, lifting, covering and carrying.
- **Old tests:** where one holds behaviour this file changes (for example the 5 s warning, or the "?" on the map), update it and say so in the commit.
- Run the whole EditMode suite and all earthquake tests, then the flood's tests and its bot. The flood's score must not change.
- Draw budgets beside every resident during the aftershock, on Low and Medium. High as well, if it can be run.
- Add views to `VisualCaptureTests.Earthquake_views`: tagging, the lift at step two, open ground, listening, helpers with the stretcher. Look at each one and fix the five weakest things. Do that twice.
- Docs: `Docs/Systems/Earthquake Mission.md`, `DECISIONS.md`, `UI and Settings.md`, `Audio.md`, `ASSET_CREDITS.md`.

**Not in this task:** crush injuries, gas valves, crawling, searching inside buildings, house markings, a tired crew, family reunions, Mission 2.

---

## 10. Final report

Short and honest, for someone who did not watch:
1. What is new in play, in the order a player meets it.
2. Test results as numbers, and what fails or was not run.
3. The bot's time left, before and after.
4. The list of medical and safety sentences for an expert to check.
5. Every placeholder.
6. Decisions the owner should look at, most important first.
7. What only a person can judge: is tagging tense or tedious, is the green band fair on a phone, and does the knocking lead people the right way?

Never call something working that was not run. Begin with section 1, *Before you start*, and go on through phase 7.
