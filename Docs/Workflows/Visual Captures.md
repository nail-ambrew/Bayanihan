# Visual Captures

The fixed views visual work is judged by: 12 on Mabuhay, 1 on Manila, the menu, loadout and HUD, and the two films.

- **Run:** `unity cmd run_tests --mode playmode --filter VisualCaptureTests --async_tests true`, or in batch mode with
  `-runTests -testPlatform PlayMode -testFilter VisualCaptureTests`. About a minute. It never runs with the ordinary tests.
- **Output:** `Screenshots/VisualOverhaul/latest`, or the folder in the environment variable `BAYANIHAN_SHOTS`: a picture per
  view, and a CSV of triangles, draw calls, batches, SetPass calls and frame time.
- **High needs `-buildTarget OSXUniversal`, Low needs `-buildTarget Android`.** The Editor only offers the quality level of the
  platform it is on, so each run takes one of them and skips the other. Give each platform its own copy of the project. Low's pictures
  end in `_low`; its menu, loadout and HUD end in `_phone`, because they play on the phones' own default setting, Medium.
- **Compare** with `Screenshots/VisualOverhaul/before` (23 December 2026, before the overhaul).
- **Never move a view**, or old pictures stop being comparable. Add another in `Assets/Tests/PlayMode/VisualCaptureTests.cs`.
- **Numbers:** `frame_ms` is one 1600×900 render waited out to the end on the GPU, on the computer that ran it. Compare runs from
  the same computer only. It says nothing about a phone.
- **Films:** `film_menu_*` and `film_intro_*` are frames of the menu film and the flood intro. The capture jumps between times, so
  people who walk in between two of them can be missing. Play the intro to judge it.
