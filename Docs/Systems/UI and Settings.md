# UI and Settings

- Every screen is built in code with `UiKit` (boards, buttons, choices, sliders) and `UiTheme` (colours, sizes, radii),
  following the Figma file. Sprites exported from Figma are in `Assets/UI/Figma` (`UiAssets`).
- **Contrast**: words and icons take their colour from `UiTheme.On(fill)`, ink or white, whichever reads better: ink on every
  orange (at least 5.1:1; white is under 3.1:1), white on the reds and dark pills. Orange words on cream, paper or white are
  `OrangeBurnt` (at least 5.2:1). `HudLookTests` holds every pair at 4.5:1. The report's good and bad lines on paper are `OkInk` and `Danger`.
- **Touch size:** a control drawn smaller than 34 units (`UiTheme.MinTouch`) gets an unseen area round it with `UiKit.TouchArea`: a slider takes the finger over its
  whole row, the loadout's map buttons, a page's back arrow, a notice's button and the roster's header a little outside what is drawn.
- **HOW TO PLAY** (`MenuPages.HowToPlay`, on the main menu and the pause menu) covers the flood, the earthquake and the fire; paused in a mission on land, that
  mission's part comes first.
- `SafeArea` fits the design to phones and tablets; landscape only.
- **Motion** (`UiMotion`): buttons grow to 1.04 under a hovering pointer and shrink to 0.95 while pressed, on every
  `UiKit` button, the menu lines and the back arrows. The main menu's lines spring in one after another, its pages
  and the pause menu slide or grow in, and the dims and dialogs fade in. It runs on unscaled time, so it moves while the
  game is paused. With Reduce Motion on, nothing scales or slides: colour changes stay and everything appears at once.
  Pages still close at once (no exit animation yet).
- **Settings** (`MenuPages.Settings`, on the main menu and the pause menu), saved in PlayerPrefs by `GameSettings`:
  volume, graphics, render distance, FOV, colour grade, look speed, swim view, touch controls (auto/on/off), joystick side. The
  last rows scroll into view; `UiButtonTests` clicks every button at its centre.
- **Render distance** (`GameplayQuality.At`): AUTO is what GRAPHICS picks (140 m, 280 m, unlimited); 100, 200 or 400 m overrides it and
  closes the fog in to match, so the map fades out before it is cut. Shadows and plants stay with GRAPHICS.
- **FOV and GRAPHICS:** a lens wider than 65° raises the LOD bias as each frame is drawn (`GameplayQuality.WideView`, 1.9 times at 110°), so houses
  do not vanish close by, and only as far as the same area of the map stays in view. The budgets hold at the default 60°. At 110° they do not: up to
  1.04 M triangles on Medium and 238 k on Low (measured 2026-12-30). A stronger correction saved only 8 % and dropped houses closer by, so it was left.
- **Fog in builds:** the project keeps the exponential squared fog by hand (Graphics settings, *Fog Modes: Custom*). On *Automatic* Unity looks at the
  saved scenes, where fog is off, and builds the game without any. `GameplayQualityTests` checks it.
- Touch: `TouchControls` (joystick measured from its centre, one finger owns it until it lifts, or is gone without a word) and the action buttons; `InputHelper`
  merges touch and keys. With JOYSTICK RIGHT, LIGHT and RADIO stand over THROW and CUT, because the minimap has the left side.
  After a film the HUD takes no touches until it is fully shown, so a second tap on SKIP presses nothing (`TouchControlsTests`).
- **HUD** (`GameHud`, laid out as the Figma HUD frame, `Assets/UI/Figma/Reference/hud.png`; less text than Figma):
  - top left: four orange chips, each an icon, one word (TIME, SAFE, BOAT, SCORE) and a number; in the last minute TIME
    beats between two reds. Under them a north-up minimap (`minimapRange` 60 m: player arrow, red "!" per resident found,
    red triangle per live wire, green for the hall; on its rim only the next goal and the nearest four others) over a still map of the streets, creeks and buildings. `MinimapArt`
    draws that once, when the HUD is built, one texel a metre (no second camera), from the scene's `BarangayLayout` and the
    houses as they stand; a map without a layout (Manila) keeps the plain ground. Under it the nearest live wire as a pill ("Wire 26m", "Off 12s"); beside the
    map the roster, folded.
  - top right: pause. Right middle: the packed radio and flashlight as dark round buttons, RADIO and LIGHT. Bottom: joystick (white ring,
    orange thumb), the big button, THROW (rope; on land CALL, CHECK, HOSE or LIFT), CUT (lightning, only near a live wire), one word each.
  - **The big button says what a press does now** (`TouchControls.Name`, words and icons in `HudShortPrompt.Buttons`): on the flood RESCUE, TREAT, HELP OFF, SWIM, BOARD,
    HOLD, RELEASE; on land see [[Earthquake Mission]]. Pale and ACTION = nothing to do. Prompts call it by the same name. The joystick's thumb says STEER, SWIM, WALK or DRIVE.
  - **THROW is a stick** (`TouchButton.MakeStick`): it belongs to the finger that pressed it, shows a ring and knob while held, and
    writes `TouchInput.Aim`. How the aim works: [[Rescue Flow]].
  - between the chips and the pause button (under the chips on a narrow screen), as somebody goes in at the hall:
    "<NAME> RESCUED!" and their points (`RescueBanner`).
  - on the target: yellow brackets (green when the ring is on them), a ring, chevrons and a "THROW" pill with the rope.
  - over each resident in sight (`GameHud` "Resident cards"): a see-through card (`cardOpacity` 0.6) with a red pin,
    name and distance (the name has a light edge so it reads over the street), then where they are as an icon (drop =
    in the water, house = roof, post, planks = debris; a red "!" when critical), the items they need (red and crossed
    when not packed) and their condition bar; the triage colour runs down its edge. Only within `cardMaxDistance`
    (45 m); from `cardFadeStart` (30 m) they fade, and they shrink to `cardFarScale` (0.7). They never sit on the
    throw reticle, a resident's voice subtitle or each other: blocked, a card moves up, or sideways when there is no room under the chips.
  - with a keyboard the joystick and drag-to-look area hide; the buttons stay as clickable icons with their key on a
    badge (E, T, C, Q, F). Clicks reach them while the cursor is free (at the helm); swimming locks it for mouse look.
  - bottom middle, between the joystick and the buttons: what to do now, as an icon and a word ("Throw 10m", "Slow",
    "Cut", "Swim"). The game still writes full sentences (the classic HUD, tests and report use them);
    `HudShortPrompt` turns each into its short form, and shows any line it does not know in full
    (`HudShortPromptTests` lists every line). With touch controls a line that only repeats a lit button is left out (`HudShortPrompt.RepeatsTheButton`):
    on land any the big button is named after, on the water RESCUE, TREAT, SWIM, BOARD and CUT. Resident voice subtitles stay as they are.
  - people found but out of sight have a name and a distance only; with touch controls the nearest three, fewer with cards on show, and never over a card or another name.
  - In a fire (`FireHud`): under the pause button the homes of the row, west on the left, each with a sign, its heat and the seconds to the next spread; beside the roster the water (seconds, HYDRANT or EMPTY) at the truck, in it or with the nozzle in hand; an amber "?" on the minimap for somebody their family has asked after. Reasons why not are short there too (`HudShortPrompt.FireRules`). Only the next job (yellow) and the nearest other one are named over the view, in a word; the rest are an icon disc with the metres, and none covers a resident's card. Two worded markers never stand within 140 px of each other or beside the same people, and discs keep 12 px clear of everything and out of the minimap's column. Tests: `FireHudTests`.
  - `GameHud.ClassicLayout` (static, off) brings back the HUD from before the redesign, as a backup.
  - Sprites: `Assets/UI/Figma/HUD`, assigned by **Bayanihan > UI > Assign Figma Sprites**; placeholders listed in
    `Assets/UI/Figma/README.md`.
- **Loadout** (`LoadoutScreen`): the Dispatch box holds the whole briefing; dispatch's reports (`MissionDefinition.reports`) and the objectives scroll under it, and a fade with
  an arrow at its foot shows there is more until the end is reached.
- **PLAY** (`PlaySelection`, from the Figma Game Mode, Category and Missions frames): Game Mode (Offline /
  Multiplayer) → Category (Flood, Earthquake, Fire) → Mission (two each). Tap a card to pick it (green rim and glow),
  NEXT to go on; BACK, Esc or Android's Back go one step back, and from Game Mode back to the menu. One word per card,
  no subtitles or descriptions. The categories and missions are data: `DisasterCategory` and `MissionEntry` assets in
  `Resources/MissionSelect`, built by **Bayanihan > Missions > Build Mission Catalogue**. A mission's `scene` is what
  NEXT opens: Flood Mission 1 and Earthquake Mission 1 open the Loadout. `mapId` names a mission's own map, so the
  earthquake's loadout shows its own items and no map to choose ([[Earthquake Mission]]). An empty scene, and Multiplayer, open a
  blank page with only BACK until they are made.
  Tests: `PlaySelectionTests`.
- **Screenshot review**: `HudReview` (editor) sets the Game view to 2400x1080, 2340x1080, 1920x1080 or 2048x1536
  with a simulated notch (`SafeArea.Simulated`, a fraction of the screen); if the main play view is the Device
  Simulator it swaps it to a Game view (`HudReview.Reset` swaps it back), and can park the boat by a resident (`StageThrow`) or a live wire
  (`StageWire`), or open PLAY's screens on the main menu (`Menu("mode" | "category" | "mission" | "blank")`); capture with `unity cmd capture_game_view --source screen`. Shots go in `Screenshots/HUDReview/`.

Tests: `UiButtonTests`, `GameUiTests`, `MapChoiceFlowTests`, `UiMotionTests` (easing and Reduce Motion), `PlaySelectionTests`,
`HudShortPromptTests`, `HudLookTests` (contrast and the minimap's drawing), `TouchControlsTests` (lost fingers, SKIP, joystick on the right).
