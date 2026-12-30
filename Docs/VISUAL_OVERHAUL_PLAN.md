# Visual overhaul plan

Order of work for the look in `ART_BIBLE.md`. Started 23 December 2026 on branch `visual-overhaul`. "Lead" is the main session: only it changes scenes and drives the Editor.

## What is wrong now (from the "before" pictures)

1. The flood looks like dry sand: opaque, matt, no reflection.
2. Nothing is wet although it pours.
3. The sky is an empty gradient.
4. Plants are neon green and louder than the residents.
5. Rain is thick white sticks.
6. Manila draws 11,434 calls, Mabuhay over 4,000 in the middle of the map.

## Tasks

| # | Task | Owner | Needs | Risk | Accepted when |
|---|---|---|---|---|---|
| 1 | Sky shader with clouds, shared with the water | Lead | | Phone cost | Clouds in every outdoor view; Low no slower |
| 2 | Water: reflection, depth colour, foam, rings; houses reflected on PC | Lead | 1 | Transparent sorting | Reads as water in all 12 views; boat tests pass |
| 3 | `Bayanihan/Surface`: wet, mud line; move world materials to it | Lead | | 1,000+ materials change shader | No pink, colliders and prefabs untouched |
| 4 | `Bayanihan/Foliage`: wind, muted colours | Lead | | Shadow mismatch | Residents louder than leaves |
| 5 | Light looks as data; weather blends them | Lead | 1 | Raincoat visibility is gameplay | Fog density unchanged; flood tests pass |
| 6 | Rain, splashes, mist, boat wake | Lead | 5 | Overdraw on phones | 40 m rule holds |
| 7 | Slice review: Bagumbayan Street, up to 3 rounds | art-reviewer | 1–6 | | Passes or logged |
| 8 | Same for Manila, menu, films, loadout | Lead | 7 | Film timing | Their tests pass |
| 9 | Characters and vehicles: same materials and wetness | animation-characters | 3 | Rig and poses | Character tests pass |
| 10 | HUD and menu pass against Figma | ui-frontend | 7 | Layout tests | UI tests pass |
| 11 | Fewer draw calls, LODs, texture compression | Lead | 8 | Wrong culling | Budgets in the bible |
| 12 | All missions played, all views compared, 10 weakest fixed twice | qa-tester, art-reviewer | all | | Done means checked, in `CLAUDE.md` |

Each batch: compile, clean Console, play what it touches, pictures from the same views, commit. A batch that breaks the game and can't be fixed quickly is reverted and logged in `DECISIONS.md`.

## Checked against the limits

- **Gameplay:** wave maths, fog density, loadout effects, hazards and timings are not touched. Only how they are drawn.
- **WalterMart and Macaria:** no object there is moved, added, removed or reshaped. They share the map's materials, and wetness is part of the global weather, so they change only with the light. Their own textures and colours stay.
- **Prefabs and scenes:** materials change shader in place, so no reference changes. Scene values go through the builders.
- **No purchases or downloads:** every new texture is generated in the project.
- **Not built:** fire, earthquake and multiplayer. Only their looks exist, as data.
