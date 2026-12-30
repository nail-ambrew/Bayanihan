# Flood Debris

- `FloatingDebris.Spawn(kind, at)` makes a piece: a rigidbody on `Buoyancy`, dragged by `FloodCurrent`. Ramming one
  faster than `strikeSpeed` is a hull strike, unless it is soft (leaves, grass, creeper, a bucket).
- Kinds: wreckage (Plank, Crate, Drum, Log), plant scraps (Branch, BananaLeaf, GrassMat, WeedRaft — from the foliage
  pack), household scraps (Bucket, from the prop pack, and RoofSheet). `DebrisField` scatters a mix; the level builder
  places the fields away from the hall. The intro film puts them away until it ends: it starts before the flood.
- Planks, crates, drums, logs and roof sheets are drawn by `DebrisMeshes` (three looks each), in the roadside texture
  sheet (`RoadsideMesh`). Their boxes, weights and float points are `DebrisProps`' and did not change with the looks.
- `DebrisBarrier` is the jam across A. Mapalad Street: solid to the boat, not to the swimmer, never hides anyone.
- **Layer 8, Debris.** Every piece and the jam are on it (`FloatingDebris.MoveToDebrisLayer`), and
  `CamerasLookPastDebris()` clears it from any camera deoccluder, so bumping debris never pulls the camera in.
- A piece wedged against a wall is pushed out at 1 m/s at most (`maxDepenetrationVelocity`), or thin sheets shoot into the air.

Tests: `HazardTests`, `CameraDebrisTests`, `MabuhayPropTests` (bucket and sheet float), EditMode `DebrisMeshesTests` (each shape fits its box).
