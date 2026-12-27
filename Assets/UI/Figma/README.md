# Figma art (file "Bayanihan UI")

Exported with `Source Assets/UI/figma_export.py` (Figma REST API, needs your own `FIGMA_TOKEN`). The script writes the
full frames to `Reference/` and every top-level layer, raw, to `Source Assets/UI/FigmaExport/` (outside Unity). The
sprites the game uses are picked from there and copied here under short names. Import settings come from
`Assets/Scripts/Editor/FigmaSpriteImporter.cs` (Sprite, no mipmaps, high-quality compression), and
**Bayanihan > UI > Assign Figma Sprites** puts the HUD ones into `Resources/UI/UiAssets`.

## Reference/ (full frames at 2x, 1704 x 786; look, don't ship)
`hud`, `icons`, `category`, `missions_1` (Mission 2 locked), `missions_2`, `missions_3`, `game_mode_1` (Offline
picked), `game_mode_2` (Multiplayer picked). `hud.png` is 1710 x 1706: the frame's own canvas is taller than the phone frame,
and the part under the game view is empty.

## HUD/ (white on transparent, tinted in code)
| File | From layer | Used for |
|---|---|---|
| `icon_clock`, `icon_shield`, `icon_boat`, `icon_trophy` | hud 21-24 | the four stat chips |
| `hud_pause` | hud 16 | the pause button's bars |
| `icon_handshake` | hud 3 | the big button when it says RESCUE, HOLD, HELP OFF or HAND OVER |
| `icon_rope` | hud 5 | THROW, the target pill, the rope need |
| `icon_radio`, `icon_flashlight` | hud 12, 14 | the item buttons |
| `hud_glow` | hud 4 | the glow behind the big button and THROW |
| `icon_lifebuoy`, `icon_firstaid` | icons 43, 44 | resident needs |
| `icon_stretcher`, `icon_wedge`, `icon_mask`, `icon_wrench`, `icon_crowbar`, `icon_wetblanket` | icons 45-51 | not used yet (fire and earthquake items) |

`icon_mask` and `icon_wrench` were exported on a black square; the importer takes their alpha from brightness.

## Category/
| File | From | Used for |
|---|---|---|
| `cat_flood`, `cat_fire`, `cat_earthquake` | Category cards 55-57, cropped to the picture | category cards |
| `mission_flood_1`, `mission_flood_2` | `missions_2` panel (flattened), cropped | Flood mission cards |
| `mode_offline`, `mode_multiplayer` | Game Mode panels (flattened), cropped | game mode cards |
| `icon_arrow_back`, `icon_arrow_next` | arrow layers | BACK / NEXT |

`cat_flood` was cut from the picked (green) card, so its sky has a faint green tint at the top.

## Baked-in text (not used; the text is drawn with TextMesh Pro instead)
In `Source Assets/UI/FigmaExport/`: `hud__hud_6_1` (POWER CUT button), `hud__hud_36_1` (target reticle with THROW),
`hud__hud_39_1` (LIVE WIRE pill), `hud__hud_40_1` (resident card), `hud__hud_42_1` (minimap with its map painted in),
`category__hud_52_1` (BAYANIHAN: DISASTER RESCUE pill), `category__hud_53_1` / `missions_*__hud_62_1` (panels with
their header), and the flattened Missions and Game Mode panels. The text layers (TIME, SAFE, FLOOD, BACK, NEXT ...)
were exported as pictures too and are ignored.

## Not in the Figma export: drawn in code (placeholders)
Each of these comes from `UiKit`'s shape helpers or a TextMesh Pro glyph. To replace one, export it from Figma as a white PNG into
`HUD/`, add a slot to `UiAssets` and to `FigmaSpriteImporter.Assign`, and use it where the stand-in is drawn.
- lightning (POWER CUT): only exists baked into the red button
- water drop, roof, post, debris (resident status), pin (resident card): `TouchControls.Glyph` shapes in
  `GameHud.TagCard`
- hazard triangle and "!" (hazard pill, minimap markers), N marker, player arrow, chevrons
- hand, magnifier, walker, arrow to a bar, way out, turning arrow, steering wheel, swimmer, carrying, ruin, wisp of smoke, tick (the big button and the joystick):
  `ActionIcons`; ambulance, fire truck, tractor, drop, lift: `QuakeIcons`
- grid (header pill), the title pill's boat, the gamepad (Game Mode header)
- pictures for the Earthquake and Fire missions: Figma has Flood missions only, so those cards reuse the category picture
