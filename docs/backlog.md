# Backlog

Next is in priority order. A finished item moves to `docs/backlog-done.md`.

## Next

- Loaded cuts are lost when a video is added after them, or while the finder is running
  - Why: seen on the page 2026-12-27. Adding a video clears every cut (`leaveVideo`), and loading a list during a search
    stops the search, whose "Stopped." then clears the list. Stopping also throws away the cuts found so far, perhaps
    after 20 minutes: keep them, and say how far the search came
  - Status: Next

- Read a subtitle with a blank line inside its text
  - Why: one such subtitle makes the page refuse the whole file ("Line 5: expected times"); FFmpeg reads it, seen
    2026-12-27. A block that can't be read at all should be a problem in the list, with the rest still checked
  - Status: Next

- WebVTT
  - Why: step 1 of the plan
  - Status: Next

- Compare SubRip.Parse with FFmpeg's reading of the same files
  - Why: the plan's reference for reading; blank lines inside a text and odd numbering are where readers differ
  - Status: Next

- Keep what a file has besides times and text, so that it can be written back
  - Why: the plan says subtitles nobody edited come out exactly as they went in, but reading drops the numbers, the
    positions after the times, the line endings, the byte order mark and the encoding. Everything in step 2 needs this
  - Status: Next

- Edit a subtitle's text and times, with undo, and download the file
  - Why: step 2 of the plan, and what the README promises. The limits are checked again at each change
  - Status: Next

- Automatic fixes, one at a time and all the safe ones at once
  - Why: step 2 of the plan, whose table says what each fix does. Safe is one that makes no new problem; say what was
    changed and what was left
  - Status: Next

- The video's frame rate without finding the cuts
  - Why: gaps and cuts are counted in frames, and until the cuts are found the rules' 25 is used, also for a 24 frames a
    second video with a list of cuts loaded (seen 2026-12-27). An MP4 says its rate in the tables `sound.js` reads
  - Status: Next

- Subtitles after the video's end
  - Why: with the video added, its length is known
  - Status: Next

- Find a subtitle that starts just after a cut, or ends just before one
  - Why: only subtitles that cross a cut are checked, so one 3 frames after it passes (seen 2026-12-27). The plan's
    "beside a cut" can be read as both. Its limit comes from the guides, so after or with reading them
  - Status: Next

- Find the cuts faster, and from a version of the finder that can't change under this page
  - Why: 45 minutes takes about 20 min at 640x360 and hours at 1920x1080, on one worker; shotdetector-web's own page
    splits a video across several. And its live worker's messages are its internals: page-check finds out when they
    change, but only then. Its npm package, once published, has the API for both but the splitting
  - Status: Next

- Read the style guides in full and give each limit its source
  - Why: today's limits are second-hand, and the 12 frames beside a cut are a guess (docs/plan.md)
  - Status: Next

- Step through the problems from the keyboard, and play just that subtitle
  - Why: a last check goes through every problem; now each one is a click, then play and pause. Next, previous, play this
    one again, a frame back and forward
  - Status: Next

- Mark a problem as accepted, with a note
  - Why: some are meant, and otherwise come back at each check. Kept in this browser for that file, shown apart from the
    rest, and counted in the report
  - Status: Next

- A report to save or print
  - Why: whoever approves a file must tell its maker what is wrong: the file, the rules and their source, each problem
    with its time and text, and what was accepted. Made on the device, like the rest
  - Status: Next

- All the subtitles as a list, not only those with problems
  - Why: a problem is judged by what comes before and after it. With search, and each one's speed and length
  - Status: Next

- Shift and stretch all the times
  - Why: a file made for another version is off by a fixed time, or by 25/23.976 all through; fixing that by hand is
    hopeless. Subtitles that would start before 0 are said, not cut
  - Status: Next

- Compare with an earlier version of the file
  - Why: when a corrected file comes back: which problems are gone, which are new, and what else was changed
  - Status: Next

- More text checks, each one off until turned on in the rules
  - Why: things a last check looks for that can be told without judging the wording: empty subtitles, tags not closed,
    double spaces, characters that show a wrongly read encoding, the same text twice in a row, mixed dialogue dashes
  - Status: Next

- Let the browser enforce that files stay on the device
  - Why: it is the page's main promise. A content security policy in index.html allows only the page itself and
    shotdetector-web; page-check already fails on any other request
  - Status: Next

- Run the checks in a worker
  - Why: the plan says .NET runs in one, but it runs in the page itself. Measure a 2,000-subtitle file first: only worth
    it if the page stalls, more likely once every edit checks again
  - Status: Next

- The launch: a demo with a film, an installable page that works offline, a README with each limit's source
  - Why: step 4 of the plan. The demo's film must be made for it or free to use
  - Status: Next

## Waiting

- A command-line program for checking many files
  - Why: a post house checks a whole season, or each delivery automatically. `Subproof.Core` has no browser code, so it is
    mostly a small program around it; but it isn't in the plan
  - Status: Waiting on the owner: is it part of Subproof?

- Two languages side by side
  - Why: a translation is checked against its original: missing subtitles and times that differ. Translating isn't in the
    first version, comparing isn't mentioned
  - Status: Waiting on the owner: in the plan or not?

- Protect `main`
  - Why: changes should need a pull request and a green `build`. Settings, Rules, Rulesets, New ruleset, Import a ruleset:
    `.github/rulesets/protect-main.json`. Then General: allow auto-merge, automatically delete head branches; and
    Advanced Security: Dependabot alerts and security updates. Then say so in CLAUDE.md
  - Status: Waiting on the owner, who put it off on 2026-12-27 until at a computer

- Swedish limits as a preset from the start, or later?
  - Why: depends on who the first users are; needs the Swedish guidelines read
  - Status: Waiting on the owner

- Domains and trademarks for the name
  - Why: only the package registries were checked (docs/decisions/2026-12-27-name-subproof.md)
  - Status: Waiting on the owner
