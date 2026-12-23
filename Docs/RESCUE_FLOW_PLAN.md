# Rescue flow, aiming, camera and view settings: plan

Written 24 December 2026, before the work. Asked for by the owner: a fuller registration (help people off the boat, see them
go inside, celebrate each one), a rope that is aimed, a view that can be dragged further up and down, and FOV and render
distance in the settings.

## What was wrong or missing

| Asked for | What the game did |
|---|---|
| Registration in more detail | The boat emptied itself on arrival; people stood on the porch for the rest of the mission |
| Aim the rope | THROW always hit: the nearest person in reach was chosen and the line followed them |
| Drag the view further up and down | The boat's camera always points at the boat, so at its lowest it still looked about 13° *down*: the horizon, roofs and sky could never be centred. The swimmer's first person stopped at 25° down |
| FOV, render distance | Neither was a setting |

## Phases

**1. Looking up and down.** At the helm: when the camera reaches the bottom of its orbit, a further drag tilts it up
(Cinemachine's own Recomposer), to about 45° above the horizon; it eases back with the rest. First person: look down to 55°,
the eye moving forward so the head and vest stay out of the picture.
*Check:* a drag up at the helm lifts the view above the horizon; the first-person body checks still pass at the new limit.

**2. View settings.** FIELD OF VIEW, a slider in degrees, on both cameras. RENDER DISTANCE: AUTO (what GRAPHICS picks), 100 m,
200 m, 400 m, with the fog closed in to match so the map fades out instead of being cut off.
*Check:* both change the picture at once from the pause menu; defaults leave it exactly as it was.

**3. Aimed throw.** THROW is a stick: hold, drag to put a ring on the water, let go to throw. Direction and distance follow the
thumb. With keyboard and mouse: hold T, move the mouse, let go. The ring turns green, and the prompt says so, when somebody
would catch it. A miss splashes down and is hauled back; it costs time, not score. A quick tap, or a drag back to the middle, throws nothing.
*Check:* on target is caught; off target is not; a tap throws nothing; the whole mission can still be finished.

**4. Helping people off.** Alongside the hall the boat is held against the current. Hold RESCUE (E) to help each person off, one
at a time; they get up, step ashore, register at the desk, wave, and walk in at the hall's door. The camera turns to watch.
*Check:* nobody leaves without help; each goes in after being registered, and only then; nobody blocks the end of the mission.

**5. The celebration.** As each person goes in: their name, RESCUED!, their points, confetti and a short
chime. No movement with Reduce Motion. The report waits for the last one.
*Check:* one per person, in order, never lost when several go in together.

**6. Checking.** New tests for every phase, the old suites, the bot playing the whole mission, pictures looked at, and a review by
someone who did not write it.

## Not changed
Scoring, the desk's 2 seconds a person, who can be thrown to and from how far, WalterMart and Macaria. The only scene saved is Manila's
(`Gameplay.unity`), for where its hall's door is.
