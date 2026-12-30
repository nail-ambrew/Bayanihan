# Art bible

How Bayanihan looks, and the numbers a piece of work is checked against. Tasks and order: `VISUAL_OVERHAUL_PLAN.md`.
Values marked **(target)** are goals; the measured ones are in `Screenshots/VisualOverhaul/`.

## Pillars

1. **A real barangay, simplified.** Mid-poly shapes with real proportions and real materials: hollow block, GI sheet, grilles. Detail is in the shape and the colour, not in big textures.
2. **Everything is wet.** The storm shows on every surface: darker walls, shiny roofs, a mud line above the flood. Water always reads as water.
3. **People are the brightest thing.** Residents, hazards and objectives own the saturated colours. The world stays muted.
4. **Heavy sky, low warm sun.** The storm breaks in the southwest: a low sun rakes in under a dark front, against cool blue shade. Warm skin, vests, lamps and UI on top of it.
5. **Runs on a phone.** Every effect has a cheap version, and the cheap version is designed, not left over.

## Palette

| Use | Hex |
|---|---|
| Flood, shallow / deep / foam | `#745737` / `#5A4226` / `#CFC6B0` |
| Storm sky, top / horizon / fog | `#35414F` / `#8E9BA4` / `#7E8E99`, lit `#FFB068` towards the sun |
| Clear sky, top / horizon | `#3F7FB5` / `#C9DDE3` |
| Hollow block / plaster / road | `#A9A498` / `#C9C2B2` / `#4A4B4C` |
| GI roof, new / rusted / painted green / painted red | `#8C9194` / `#8A5136` / `#4F6B58` / `#8E4A3C` |
| Painted walls | `#D8C7A3` `#9DB8A5` `#8FA9B8` `#D9A583` |
| Leaves, dark / mid / light / straw | `#2F4A2C` / `#4E6B35` / `#7C8B45` / `#A8985E` |
| **Reserved:** resident and rescuer orange | `#F09A47` |
| **Reserved:** danger (live wire, fire) | `#BF1928` |
| **Reserved:** objective | `#FFC21A` |
| **Reserved:** safe, evacuation | `#8EE36A` |

Reserved colours are never used at that strength on scenery. World colours stay under 60% saturation. UI colours are in `UiTheme.cs`.

## Budgets by asset

| Asset | Triangles | Texture |
|---|---|---|
| Landmark | 15,000 | 1024, one material |
| Street house or shop | 6,000 | 1024, one material |
| Row house (fills the map) | 800 | shared palette |
| Resident, rescuer | 8,000 near, 3,000 and 1,100 further off | one 2048 for everybody |
| Jeepney, tricycle, boat | 8,000 | flat materials or 1024 |
| Tree | 1,500 | flat materials |
| Shrub, or a 3 m patch of grass or weeds | 1,600 near, 600 from 24 m, 300 from 62 m | one shared palette |
| Street prop | 500 | flat materials |

About 128 pixels a metre on what the player passes within 5 m, 64 beyond. ASTC on phones, with mipmaps.

## Materials

- World surfaces use `Bayanihan/Surface`, plants `Bayanihan/Foliage`, the flood `Bayanihan/FloodWater`, the sky `Bayanihan/Sky`. All four take the weather from shared global values, so a new map or mission is wet and lit without any setup.
- The first two keep URP Lit's property names: a material can go back to Lit by changing its shader.
- Dry smoothness: walls 0.1, road 0.2, painted metal 0.35, GI sheet 0.45. Rain adds the rest. Metallic only on bare metal.
- People use the same shader with `_BAYANIHAN_PERSON` (`PeopleLook` swaps it in when a character is made): more light in the
  shade, a warm edge, no mud and no cap on their colours.
- The low sun shows in the shaders too: leaves glow against it, edges catch it, ripples throw a little light on walls just
  above the flood, and some window panes shine as if a lamp were on. The models' glass is found by its smoothness (over 0.75).
- No pure black or white: keep base colours between 0.04 and 0.85.
- No real brand names on signs.

## Light presets

Assets in `Assets/Art/Resources/Looks`. `TyphoonWeather` blends from its calm look to its storm look.

| Look | Sun | Sky | Fog | Used by |
|---|---|---|---|---|
| Clear | warm white, 38° | blue, few clouds | thin, pale | calm side of the storm |
| Storm | dim, pale gold, 25° | full dark cover | grey-blue | storm at its worst |
| Flood | gold, strong, 19° | dark front, broken and bright towards the sun | blue-grey, gold towards the sun | the flood missions |
| Dusk | low orange | purple top, orange horizon | warm | ready, not used yet |
| Fire | pale gold, dim | grey-brown smoke | brown-grey | the fire missions |
| Earthquake | pale gold through dust, 26° | broken grey cloud, tan horizon | grey-tan, gold towards the sun | the earthquake missions |

`sunHeight` and `sunBearing` turn the scene's sun; `haze` is how much of the fog, cloud and water towards the sun it lights.
Every shader fogs with `BayanihanFogColor`, so nothing shows as a line at the horizon. Lit materials get one fog colour, set
each frame for the way the camera looks.

The player's COLOR setting (`ColorGrade`) sits on top: DEFAULT, VIBRANT, or STORMY, the darkest. All three push the shadows cool
and the lights warm.

The earthquake lays a filter of its own over that (`QuakeFilter`): drained colours so that orange stays the people's, a dark brown vignette, light grain. A dust wave
washes it out for a while, and the aftershock makes it darker and harder, as strongly as it shakes. It never flashes. Reduce Motion takes the smear at the edges away; Low has no grain, smear or haze banks.

## Water

- Colour from depth, murky within 1.4 m. The road shows faintly near the camera.
- Reflects the sky everywhere, and the houses too on PC. Reflection is what stops it looking like sand.
- Phones on Medium keep the foam and soft edge, but have no mirrored houses. Low has neither, so it gets more sky and darker silt to say it is water.
- Foam only where water meets something, and behind the boat. Rain rings follow the storm.
- **None inside the boat.** `BoatHull` gives the shaders the deck's outline each frame, and `BayanihanHull.hlsl` keeps the flood, foam, splashes
  and the live wire's red water out of it, however the boat leans. Anything new that lies on the flood uses `ProceduralArt.OnWater`
  (`Bayanihan/OnWater`), not `Unlit`.
- Waves stay low and simple: the boat's handling depends on them. **The wave maths is gameplay; art does not change it.**

## Effects

- Rain is thin and faint, denser far away than near. It never hides a resident within 40 m.
- Splashes, mist and spray are soft and pale; smoke is grey-brown, dust is tan.
- An aftershock shows in what moves: birds up at the warning, grit off the eaves, dust out of the road, wires swinging. The camera shake is the least of it, and off with Reduce Motion.
- Fire is pale in the middle and orange only at its tips. Smoke hangs under ceilings down to 1.2 m, and leaves the floor clear to see by. Near the fire the picture loses colour; it does not turn orange.
- What burned is charcoal and grey ash, one shared material (`Bayanihan/Charred`), and it shows which way the wind went.
- Lightning goes through `FlashLimiter`: at most three flashes a second, none with Reduce Motion.
  Each flash draws a bolt in the sky ahead of the player; the sky itself brightens only a little, so the bolt shows.
- A light that wavers (live wire, menu film's sparks) uses `FlashLimiter.Waver`: at most two gentle peaks a second, steady with
  Reduce Motion, still while paused.

## Interface

- Icons with one-word labels, as in the team's "Bayanihan UI" Figma file. Orange chips, cream cards, dark pills.
- Text at least 4.5:1 against what is behind it: ink on orange, white on dark (`UiTheme.On` picks). Colour is never the only sign: every state also has an icon or a word.

## Readability, in every look

1. A resident at 40 m is found in a still picture within two seconds: warm colour, marker, clear outline.
2. A live wire shows its red water and its sparks from 25 m.
3. The objective marker never sits on a background of its own colour.
4. Fog hides distance, never the next thing to do.
5. Anything see-through that must show over the flood (sparks, cables, markers, foam) needs a render queue after the water's
   3000. Without one the flood paints over it, and it seems to vanish.
6. Pale bars and icons sit on a dark track, never straight on cream.

## Performance budgets

Measured with the capture tool, 1600 x 900. The Editor adds overhead, so the comparison with "before" matters more than the milliseconds.

| | Triangles | Draw calls | Frame |
|---|---|---|---|
| PC, High | 2.0 M | 3,500 (target) | no slower than before, 16.7 ms in a build (target) |
| Phone, Medium (where phones start) | 800,000 | 2,300 | no slower than before; measure on a real phone |
| Phone, Low | 200,000 | 600 | no slower than before, 33 ms on a phone (target) |

`DrawBudgetTests` holds the triangles and draw calls beside every resident on both maps, looking six ways. At worst on 23 December 2026:
High 1,804,000 / 2,863, Medium 767,000 / 1,610, Low 195,000 / 569. With the mid-poly people and all three missions, on 28 December 2026:
High 1,814,000 / 3,147, Medium 742,000 / 1,776, Low 186,000 / 475. The low sun casts long shadows: they reach 70 m on PC and 30 m
on phones (`m_ShadowDistance` of the two pipeline assets).

Memory for textures on a phone: 300 MB (target).

## What we learned from other games

Looks were studied, nothing was copied. "Adopt" and "avoid" are our own judgement. Several pages say little about light or UI: gaps are named.

| Game | What the source says | Adopt | Avoid |
|---|---|---|---|
| [Sea of Thieves](https://history.siggraph.org/wp-content/uploads/2022/09/2018-Talks-Ang_The-Technical-Art-of-Sea-of-Thieves.pdf) | Blends deep and scattered water colour by view and sun; foam where objects cut the surface, more in storms; clouds avoid ray marching | Two water colours, contact foam, storm-driven foam, cheap clouds | Simulated ocean: too heavy for phones |
| [DREDGE](https://unity.com/resources/crafting-dredge-cozy-atmospheric-horror) | Low-poly with modelled edges; tiny shared gradient textures; steep waves were dropped because they threw the boat; custom fog | Shared palettes, simple waves, fog as mood | Steep waves, big textures close up |
| [Sable](https://www.gamedeveloper.com/marketing/how-shedworks-refined-the-art-of-sable-in-pursuit-of-readability) | Shadows show where things stand; distance fog helped readability most, tuned by area | Fog and shadow as depth cues | Outlines and fully flat shading |
| [Alba](https://ustwogames.co.uk/news/the-environment-art-of-alba-a-wildlife-adventure/) | Mobile open world: simple shapes, solid colours, gradients and decals to save texture space | Solid colour plus gradient | Texture-heavy props |
| [Submerged: Hidden Depths](https://www.androidcentral.com/submerged-hidden-depths-stadia-review) | Reviewers praise the water's movement and distant shadows, and find light up close weaker; [some places look bland](https://www.gamespew.com/2022/03/submerged-hidden-depths-review/) | Landmarks above the water to steer by | Empty stretches between landmarks |
| [RiME](https://80.lv/articles/how-to-build-stylized-water-shader-design-implementation-for-nimue) | Its water fakes the angle effect with a faint image instead of real reflection | Cheap sky reflection on phones | Opaque water, which here looks like sand |
| [Flotsam](https://www.pcgamer.com/build-a-driftwood-city-in-the-beautiful-blue-world-of-flotsam) | Cel-shaded, bright colours in a flooded world | A hopeful mood in a disaster | Cel shading, cartoon people |
| [Embr](https://blog.playstation.com/?p=354019) | Bright cartoon firefighting where fire spreads as the enemy | Hazards as the loudest colour | Comedy tone |

**Barangay features** come first from the team's own reference photos and the maps in `Docs/Maps`. Public sources add:
[sari-sari stores](https://en.wikipedia.org/wiki/Sari-sari_store) with a barred or screened window, goods in jars, a bench and a sign, usually part of the home;
[tricycles](https://en.wikipedia.org/wiki/Motorized_tricycle_(Philippines)) with painted, locally built sidecars closed with plastic in the rain;
[2009's Ondoy flood](https://en.wikipedia.org/wiki/Typhoon_Ketsana): waist-deep to over 3 m, mud everywhere, people on roofs, rubber boats, no power.
No good written source was found for grilles, gates and hanging wires; the photos cover them.
