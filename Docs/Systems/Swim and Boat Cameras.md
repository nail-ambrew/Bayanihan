# Swim and Boat Cameras

## The boat
A Cinemachine orbit behind the boat, swung by the mouse or a drag and recentred after `boatLookRecenterDelay`. Its
**Deoccluder** collides with the Default layer only and ignores the `Boat` tag, so walls pull it in but floating debris
(layer 8, Debris) does not — see [[Flood Debris]]. Its height range is set at run time from
`PlayerRescuer.boatPitchRange` (-15° to 80°, near the water to near top-down); the scene's orbit still says -10° to 45°.

- **Looking up**: the orbit always looks at the boat, so even at its lowest it looks about 13° down. Dragging on from there
  tilts the camera up (`CinemachineRecomposer`, added at run time) by up to `boatLookUp` (55°); dragging back undoes the tilt
  first. The tilt eases back with the rest of the view.
- The view does not swing back while a finger rests on the screen or a throw is being aimed.
- **At the hall** (`SimpleBoat.ShoreView`) it swings round to the hall's door instead of astern, to watch people go in: the
  pivot moves onto the boat, back a little and tilted up 8°, until the last one has been celebrated or the player drives on.
  Dragging still turns it. With Reduce Motion it cuts there and back.

## Field of view
**FOV** in settings (50 to 110, default 60) is the boat camera's lens in degrees; the swimmer's keeps its 5° more. Applied every
frame by `PlayerRescuer.ApplyFieldOfView`. The films keep their own lenses.

## The swimmer (`PlayerRescuer`)
Two views, chosen with **V** or **SWIM VIEW** in settings (`GameSettings.SwimView`, first person by default).

- **Looking up and down**: `pitchRange` = -55° (up) to 80° (down, near top-down). It used to be `pitchLimits`, -25° to 60°;
  the field was renamed so the old range saved in both gameplay scenes no longer applies. `lookSmoothing` (0.05 s) eases
  the drag or mouse on both cameras; `lookSensitivity` and the SENSITIVITY setting scale it.
- **The head is always on** — in both views and at the helm (its shadow, the view from the boat).
- **First person**: the head is measured once from the mesh (`MeasureHead`); the eye sits just outside that sphere in the
  direction of the look (`firstPersonClearance`), so no part of the head can be in view. The body turns to face the look;
  the stick strafes and backs up. Looking down stops at `firstPersonDownLimit` (55°). Below 25° the eye stops going down
  round the head and moves out in front instead, or the vest and arms would fill the view. (It was `firstPersonMaxDown`, 25°.)
- **Third person**: behind and above at `cameraDistance` (scroll to zoom), pulled in front of walls by a sphere cast that
  ignores anything with a rigidbody and the Debris layer, and kept 0.6 m above the water. Looking up, the pivot rises by up
  to `lowAngleLift` (1.2 m) so the camera stays clear of the water at a usable distance.

- The cursor is locked for mouse look, but never while the touch controls are on: there the view is turned by dragging.
- A live wire throws the swimmer about 3 m (5 m/s for 0.6 s), the same in both views. The tether draws them in at 3 m/s at most.

Tests: `RescueFlowTests` (looking up, FOV), `SwimViewTests`, `RescuerViewTests`/`MabuhayRescuerViewTests` (shared `RescuerViewChecks`), `CameraDebrisTests`.

## Starting at the helm
- A mission starts with the rescuer seated at the helm and the boat's chase camera live (`PlayerRescuer.startAboard`,
  on by default); they board a frame after `Start`, once the boat and crew are set up. E steps off as before.
- Tests of swimming begin in the water: `GameplayTestHelpers.LoadGameplay` and `MabuhayTestHelpers.LoadMabuhay` set
  `PlayerRescuer.StartAboardOverride = false`. `StartsAboardTests` checks the game's own default.
- Stepping off checks the swimmer fits beside the boat; ground well under the water (Mabuhay's flood is only 1 m deep)
  is ignored, anything standing up out of it still blocks.
