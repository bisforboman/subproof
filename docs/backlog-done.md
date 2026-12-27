# Done

- The text checks in Subproof.Core: speed, line length and count, duration, overlap and gap
  - Why: step 1 of the plan
  - Status: Done 2026-12-27 (`Checks.Run`, `Rules`, `Problem`). Tags aren't counted as characters; a millisecond of
    rounding in the file isn't a problem; the gap is in frames, 25 a second unless told, since a subtitle file doesn't
    say. Two subtitles on screen together are an overlap even when one is placed at the top

- The page, text only: drop a file, list the problems
  - Why: step 1 of the plan; the first thing anyone can use
  - Status: Done 2026-12-27 (`src/Subproof.App`, checked in Chrome by `tools/page-check`). Limits can be changed and are
    kept in the browser; a file that isn't UTF-8 or UTF-16 is read as Windows-1252, and the page says so

- Rules from a JSON file
  - Why: the owner's idea; each client and broadcaster has its own limits
  - Status: Done 2026-12-27 (`Rules`, docs/rules.md): load, save and drop on the page, a name and a source, null for a
    check turned off

- The subtitles on the video
  - Why: the owner's idea, and part of step 3 of the plan: a problem is seen in place
  - Status: Done 2026-12-27 (`wwwroot/player.js`): the browser plays the file and draws the subtitles as its own text
    track. Only what the browser plays (MP4 with H.264, WebM); nothing in the video is checked
