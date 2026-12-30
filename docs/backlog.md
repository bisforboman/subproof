# Backlog

Next is in priority order. A finished item moves to `docs/backlog-done.md`.

## Next

- Subtitles after the video's end
  - Why: with the video added, its length is known
  - Status: Next

- Find a subtitle that starts just after a cut, or ends just before one
  - Why: only subtitles that cross a cut are checked, so one 3 frames after it passes (seen 2026-12-27). The plan's
    "beside a cut" can be read as both. Netflix: within half a second, start on the cut and end 2 frames before it
    (docs/limits.md)
  - Status: Next

- Count the limit at a cut in seconds, as its source does
  - Why: Netflix's is half a second, and exactly that is allowed; `cutFrames` is 12 at any frame rate, and 12 is reported
    (docs/limits.md)
  - Status: Waiting on the owner: it changes a rule in the rules file

- Gaps that are neither 2 frames nor half a second
  - Why: Netflix has gaps of 3 to 11 frames at 24 a second closed to 2 (docs/limits.md); only shorter ones are found
  - Status: Next

- Find the cuts faster, and from a version of the finder that can't change under this page
  - Why: 45 minutes takes about 20 min at 640x360 and hours at 1920x1080, on one worker; shotdetector-web's own page
    splits a video across several. And its live worker's messages are its internals: page-check finds out when they
    change, but only then. Its npm package, once published, has the API for both but the splitting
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
  - Why: things a last check looks for that can be told without judging the wording: tags not closed, double
    spaces, characters that show a wrongly read encoding, the same text twice in a row, mixed dialogue dashes
  - Status: Next

- Let the browser enforce that files stay on the device
  - Why: it is the page's main promise. A content security policy in index.html allows only the page itself and
    shotdetector-web; page-check already fails on any other request
  - Status: Next

- Run the checks in a worker
  - Why: the plan says .NET runs in one, but it runs in the page itself, which stands still meanwhile: an edit takes 0.5 s
    in an episode of 1,000 subtitles and 700 cuts (docs/backlog-done.md)
  - Status: Next

- The launch: a demo with a film, an installable page that works offline, a README with each limit's source
  - Why: step 4 of the plan. The demo's film must be made for it or free to use
  - Status: Next

## Waiting

- Which of the page's styles to keep
  - Why: four are there to be compared (docs/decisions/2026-12-30-styles.md); each one kept is one more to test at every
    change
  - Status: Waiting on the owner

- Protect `main`
  - Why: changes should need a pull request and a green `build`. Settings, Rules, Rulesets, New ruleset, Import a ruleset:
    `.github/rulesets/protect-main.json`. Then General: allow auto-merge, automatically delete head branches; and
    Advanced Security: Dependabot alerts and security updates. Then say so in CLAUDE.md
  - Status: Waiting on the owner, who put it off on 2026-12-27 until at a computer

- Swedish limits as a preset from the start, or later?
  - Why: depends on who the first users are; Netflix's Swedish limits are read and are the
    starting ones (docs/limits.md); Swedish broadcasters' guidelines aren't
  - Status: Waiting on the owner

- Domains and trademarks for the name
  - Why: only the package registries were checked (docs/decisions/2026-12-27-name-subproof.md)
  - Status: Waiting on the owner

## Suggestions

Not in the plan, and not decided on.

- A command-line program for checking many files
  - Why: a post house checks a whole season, or each delivery automatically. `Subproof.Core` has no browser code, so it is
    mostly a small program around it; but it isn't in the plan
  - Status: Suggestion

- Two languages side by side
  - Why: a translation is checked against its original: missing subtitles and times that differ. Translating isn't in the
    first version, comparing isn't mentioned
  - Status: Suggestion
