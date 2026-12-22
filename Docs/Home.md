# Bayanihan — game notes

The notes that live with the Unity project (in git, shared with the team). The whole `~/Documents/Bayanihan` folder is the
Obsidian vault; this is the game's part of it. For the folder layout see [[README|the Bayanihan folder]].

## Project
- [[Overview]] — what the game is, its scenes and maps, how a mission plays.
- [[improvement-plan]] — the earlier handoff and improvement plan.

## Systems
- [[Map and Props]] — how Barangay Mabuhay is generated: layout, houses, landmarks, foliage, props, levee.
- [[Swim and Boat Cameras]] — first and third person, the head, the boat's chase camera.
- [[Flood Debris]] — wreckage, plant and household scraps, the jam, the Debris layer.
- [[UI and Settings]] — menus built in code, the settings page, touch controls.
- [[Cinematics]] — the menu loop, the loadout packing stage, the flood intro, SKIP.
- [[Audio]] — music, interface sounds, the engine, residents calling out; the volume sliders and credits.

## Workflows
- [[Rebuilding Mabuhay]] — the builders and the order they run in.
- [[Running Tests]] — EditMode and PlayMode tests from the connected Editor.
- [[Git and Version Control]] — branches, pull requests, teammates' uncommitted work.

## Data
- `Maps/` — the Mabuhay layout (GeoJSON, overrides, the fetch script, the printable SVG). See [[Maps/README|Maps]].
- `Evaluation/` — the ISO 25010 questionnaire and form.
