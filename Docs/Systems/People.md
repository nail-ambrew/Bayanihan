# People

Everybody on the maps, in the films and in the crew comes out of one model: `Assets/3D Models/People/bayanihan_people.glb`, with
`people.json` beside it (height, age, build, stride, where the mouth is). Code: `Assets/Scripts/Characters`. The library,
`Resources/CharacterLibrary.asset`, says who is who.

## The cast

| Ids | Who |
|---|---|
| C01 to C06 | Children: school uniforms, PE uniform, play clothes |
| C07 to C12 | Teenagers: high-school uniforms, hoodies, caps |
| C13 to C20 | Adults: sando, polo, market vendor, blouse |
| C25 to C30 | Elders |
| C39 | Pregnant mother (Mila) |
| C40, C41 | Barangay tanod, barangay health worker |
| C42 to C46 | Construction worker, tricycle driver, office worker, teacher, caregiver in scrubs |
| C47 to C50 | Young mother in a daster, woman in a hijab, security guard, delivery rider |
| C21 to C24 | The crew of four, dressed for the **flood**: helmet and life vest |
| C31 to C34 | The same four for an **earthquake**: white or coloured hard hat, reflective jacket, red pack |
| C35 to C38 | The same four for a **fire**: turnout coat and trousers, fire helmet, boots |

Ask for the crew by their flood ids: `CharacterLibrary.FindFor("C24")` hands out the outfit of the mission that is being played,
also on the loadout screen. Nobody appears twice in a street: `QuakeStreet.Folk`, the staging builders and the mission builders hold
who stands where.

## The model

- Three meshes a person: about 7,400, 2,200 and 800 triangles; `CharacterRig` puts them under a `LODGroup`. One 2048 texture for
  everybody, which is full: a 51st person needs a new layout of it.
- A skeleton of 25 bones, with seven clips each: two idles, talk, walk, run, float, swim. All other poses are laid over them in
  code (`CharacterPoses`): treating, carrying, the tiller, sitting, the hose, crouching. Seats and hands are worked out from each
  person's own measurements, never from a fixed height.
- Steps follow the speed over the ground (`CharacterAnimator`), so feet do not slide.
- Neighbours without a job stroll, talk and step aside (`Neighbour`); see [[Earthquake Mission]].

## Changing somebody

The model is made by scripts in `../Source Assets/Characters` (outside git): `cast.py` says who wears what, `people_*.py` make the
body, head, clothes and paint, `clips.py` the movement.

1. `/Applications/Blender.app/Contents/MacOS/Blender -b -P make_characters.py`, about a minute. It writes the `.glb` and `people.json`.
2. In Unity, *Bayanihan > Rebuild Character Library*.
3. Run `PeopleModelTests` and `CharacterMotionTests` (Edit Mode), `NeighbourTests`, `BoatPassengerTests` and `DrawBudgetTests` (Play Mode).

The older models (`Assets/3D Models/*.glb`) are still in the project, unused by the missions.
