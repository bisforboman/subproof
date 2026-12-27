# Done

- The text checks in Subproof.Core: speed, line length and count, duration, overlap and gap
  - Why: step 1 of the plan
  - Status: Done 2026-12-27 (`Checks.Run`, `Limits`, `Problem`). Tags aren't counted as characters; a millisecond of
    rounding in the file isn't a problem; the gap is in frames, 25 a second unless told, since a subtitle file doesn't
    say. Two subtitles on screen together are an overlap even when one is placed at the top
