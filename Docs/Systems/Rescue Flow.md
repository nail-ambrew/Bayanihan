# Rescue Flow

From the throw to the hall's door. Who can be rescued how is in `Survivor` and `RescueRules`; this is what the player does.

## Aiming a line (`BoatRescue`, `RescueLine`, `ThrowReticle`)
- **Hold THROW and drag** (or hold T and move the mouse): a ring shows where the line will come down, with the arc it takes. Up is
  away from the camera; further out is further, 1.5 m to `throwRange` (12 m). **Let go to throw.**
- Letting go in the middle of the stick (or a tap) throws nothing and says how it is done. Pausing calls the throw off.
- Whoever is within `catchRadius` (1.5 m, the size of the ring) of that point catches it, if the crew can see them. The ring
  turns green and thicker, the brackets turn green and the prompt says "Let go!". What a throw needs (gear, room, speed, no live wire) is as before.
- **A miss** (`RescueLine.LaunchAt`) comes down there and is hauled back at `haulSpeed`. The gear is out until then. It comes in
  faster than the boat can drive off. It is not a *lost line*, so the score does not change.
- With the mouse the view holds still while T is held; with a finger, the other hand can still turn it.

## At the hall (`EvacuationCenter`, `SimpleBoat.HelpAshore`, `BoatPassengers`)
1. **Alongside**: the boat's centre in the zone, under 2.5 m/s. `SimpleBoat.Berth` is set, the current no longer moves the boat, and
   E / HELP OFF belongs to this. Pressed while still too fast
   (`ComingAlongside`), it does nothing rather than put the player in the water.
2. **Help off**: hold it 1 s a person. They stand, the player's character leaves the tiller and gives them both hands. Keep holding
   for the next. Letting go early sits them down again.
3. **Ashore**: over the tube, through the water, onto the porch and into the line (`Ashore`).
4. **The desk** (`RegistrationDesk`): 2 s each, one at a time. Only now are they safe and scored (`Registered`).
5. **Inside** (`EvacuationCenter.GoInside`): a wave, along the porch and in at the `door`, then switched off (not destroyed). The
   doorway is lit from when the boat comes alongside until the last one is in.
6. **Celebrated** (`RescueManager.Rescued` → `RescueBanner`): one at a time, at the top between the chips and the pause
   button so that it does not cover the door. The chime is made in code (`UiSound`).

The mission ends when the last one is registered; the report waits for the walk and the banner, 30 s at most
(`maxRegistrationWait`).

`door` is measured from the landing area, in its own directions. The default is Mabuhay's glass doors; Manila's scene has its own.
If a hall or its porch moves, look at it again (the gizmo draws it).

Tests: `RescueFlowTests`, `ThrowRescueTests`, `RegistrationTests`, `BoatPassengerTests`; `MabuhayBotTests` plays it all.
