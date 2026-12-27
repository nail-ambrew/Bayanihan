# Visual Captures

The fixed views visual work is judged by: 12 on Mabuhay, 1 on Manila, the menu, loadout and HUD, the other screens (`page_*`), and the two films.

- **The fire:** `Fire_views` (while the middle home burns, inside under the smoke, and after) `Fire_people` (what they wear and do, close by) and `Fire_screens` (its HUD on a phone).
- **Run:** `unity cmd run_tests --mode playmode --filter VisualCaptureTests --async_tests true`, or in batch mode with
  `-runTests -testPlatform PlayMode -testFilter VisualCaptureTests`. About a minute. It never runs with the ordinary tests.
- **Colours:** always DEFAULT; `BAYANIHAN_COLOR=1` takes VIBRANT, `2` STORMY.
- **Other phones:** `BAYANIHAN_SIZE=2000x900` is a long one; `BAYANIHAN_NOTCH=1` adds a notch and a home bar and puts the joystick on the right.
- **Output:** `Screenshots/VisualOverhaul/latest`, or the folder in the environment variable `BAYANIHAN_SHOTS`: a picture per
  view, and a CSV of triangles, draw calls, batches, SetPass calls and frame time.
- **High needs `-buildTarget OSXUniversal`, Medium and Low need `-buildTarget Android`.** The Editor only offers the quality level of the
  platform it is on, so each run takes its own and skips the rest. Give each platform its own copy of the project. Low's pictures
  end in `_low`; the phone's screens end in `_phone` and are taken on Medium, where phones start. Medium's views are only counted.
- **Compare** with `Screenshots/VisualOverhaul/before` (23 December 2026, before the overhaul).
- **Never move a view**, or old pictures stop being comparable. Add another in `Assets/Tests/PlayMode/VisualCaptureTests.cs`.
- **Numbers:** `frame_ms` is one 1600×900 render waited out to the end on the GPU, on the computer that ran it. Compare runs from
  the same computer only. It says nothing about a phone.
- **Never open the Account scene here.** It signs in as whoever used the game last on this computer.
- **Films:** `film_menu_*` and `film_intro_*` are frames of the menu film and the flood intro. The capture jumps between times, so
  people who walk in between two of them can be missing. Play the intro to judge it.
