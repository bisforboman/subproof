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

- The timeline: waveform, cuts, and the checks against the cuts
  - Why: the owner's idea, and step 3 of the plan
  - Status: Done 2026-12-27 (`wwwroot/timeline.js`, `sound.js`, `cuts.js`; `Checks.Run`'s cuts, `Rules.CutFrames`). The
    cuts are found by shotdetector-web's live worker, in the visitor's browser, or read from a .shotchanges file; a wrong
    one is removed from its problem ("Not a cut")

- Measure how long shotdetector-web takes to find the cuts in a 45-minute video
  - Why: decides whether finding cuts in the browser is realistic for an episode
  - Status: Done 2026-12-27, on 12 s of noisy test pictures in headless Chromium on 4 cores: 50 frames a second at
    640x360, 15 at 1280x720, 6 at 1920x1080. 45 minutes at 25 a second would be 23 min, 75 min and 3 h. Realistic with
    a small copy. The same file's sound takes 14 s

- Fix and download
  - Why: step 2 of the plan
  - Status: Done 2026-12-27 (`Fixes`, `SubRip.Update`; the page's editor, Fix, Fix all, Undo, Download, and edges dragged on
    the timeline, which go to a cut or a neighbour when near). On a made-up episode of 1,000 subtitles and 700 cuts an
    edit takes 0.5 s and Fix all 0.7 s

- Add, delete, split and merge subtitles
  - Why: the editor changed only the ones there were
  - Status: Done 2026-12-27 (`Edits`, `SubRip.Replace`). The file's numbers follow. A subtitle without text is a problem

- Keep the cuts that were loaded or found
  - Why: a list loaded before its video, or during a search, was lost, and stopping a search threw away what it had found
  - Status: Done 2026-12-27. A list loaded before any video that plays stays for the one that comes; another video
    after that clears it. A search that is stopped or fails keeps what it found, or the cuts from before if those are more

- Read a subtitle with a blank line inside its text
  - Why: one such subtitle made the page refuse the whole file; FFmpeg reads it
  - Status: Done 2026-12-28 (`SubRip.Parse`, `SubRip.Unreadable`). Text after a blank line belongs to the subtitle before
    it, and the blank line counts as a line, so it is usually found as too many lines; FFmpeg drops it. What has times
    that can't be read, or comes before the first subtitle, is in the list by its line, isn't checked and stays in the
    file; FFmpeg takes such times for the text of the subtitle before. A block that has lost its times altogether is
    still read as that text, as FFmpeg does

- Say how much to cut from a subtitle that is too fast and has no room
  - Why: it has no automatic fix, so a person shortens it and wants to know by how much
  - Status: Done 2026-12-28 (`Problem.Excess`): the fewest characters, for the time it is on screen now. Not said where
    there is a fix, nor where the time is too short for even one character

- Download in the encoding the file came in
  - Why: the plan says subtitles nobody edited come out exactly as they went in, but the download was always UTF-8 without
    a byte order mark, and mixed line endings became one kind
  - Status: Done 2026-12-28 (`wwwroot/encoding.js`, `SubRip`). The mark and each line's own ending stay; what is added
    gets the file's usual ending. Text with a character Windows-1252 doesn't have is downloaded as UTF-8, and the page
    says so

- WebVTT
  - Why: step 1 of the plan
  - Status: Done 2026-12-28 (`SubtitleFile`, `WebVtt`). Known by its first word, not its name. Read as a browser does,
    which page-check compares with Chrome's own reading: what players leave out, such as text after a blank line or
    times with a comma, is in the list. The header, styles, comments, settings and cues' names stay in the file; the video
    shows the settings, not the styles or regions. Cues are numbered again only where all their names are numbers. &amp;
    is edited as &. The download is always UTF-8, as the format has to be. Two voices are never joined on a line

- Compare SubtitleFile.Parse with FFmpeg's reading of the same files
  - Why: the plan's reference for reading; blank lines inside a text and odd numbering are where readers differ
  - Status: Done 2026-12-28 (`FFmpegTests`, which runs ffprobe). It found four faults in ours, now mended: a SubRip
    subtitle with no blank line before it was read as the text of the one before; a number such as "2." made what follows
    unreadable; \r\r\n put a blank line after every line; and a form feed or a Unicode line separator was taken for a
    line's end. The differences left are on purpose and stand in the tests, each with its reason. 00:00:01,5,
    which FFmpeg takes for 5 ms, is listed as unreadable

- Read SubRip times that can only mean one time, and say they aren't written in the usual way
  - Why: 0:0:1,000 and 00:00:60,000 left their subtitles unchecked (docs/decisions/2026-12-28-odd-times.md)
  - Status: Done 2026-12-28 (`SubtitleFile.OddTimes`, `WriteOddTimes`). The fix writes the same times the usual way;
    where nobody makes it, they stay as they are in the file

- Say where the blank line between two SubRip subtitles is missing
  - Why: both are read, as FFmpeg does, but some players may show the second one's number and times as text
  - Status: Done 2026-12-29 (`SubtitleFile.MissingBlankLines`, `AddBlankLines`), always on, with a fix that puts the line
    in. Not for WebVTT, where the times are enough to begin the next one

- The video's frame rate without finding the cuts
  - Why: gaps and cuts are counted in frames, and until the cuts were found the rules' 25 was used, also for a 24 frames a
    second video with a list of cuts loaded
  - Status: Done 2026-12-28 (`wwwroot/mp4.js`): read from an MP4's or MOV's tables when the video is added. Where they
    don't say one (WebM, an MP4 in fragments, frames that last differently long) the rules' is used, and the page says so

- Subtitles after the video's end
  - Why: with the video added, its length is known
  - Status: Done 2026-12-29 (`ProblemKind.AfterTheEnd`), always on when there is a video. The end is the picture's, from an
    MP4's or MOV's tables, since the sound may be longer; from others it is the browser's length of the file. The fix ends
    the subtitle with the picture; one that starts after it has none

- Find a subtitle that starts just after a cut, or ends just before one
  - Why: only subtitles that cross a cut were checked, so one 3 frames after it passed (seen 2026-12-27)
  - Status: Done 2026-12-30 (`ProblemKind.StartsAfterCut`, `EndsBeforeCut`), under the same limit. The fix starts it on the
    cut, or ends it the gap before. Only the nearest cut counts

- Count the limit at a cut in seconds, as its source does
  - Why: Netflix's is half a second, and exactly that is allowed; `cutFrames` was 12 at any frame rate, and 12 was reported
  - Status: Done 2026-12-30 (docs/decisions/2026-12-30-limit-at-a-cut.md): `Rules.CutSeconds`, or `CutFrames` instead

- Tell times that can't be read from text with an arrow or a clock in it
  - Why: after a blank line "go --> there" and "10:30:00 is when" were listed as unreadable, and without one before it
    "00:00:03,000 -> 00:00:04,000" was taken for the text of the subtitle before, with nothing said
  - Status: Done 2026-12-29 (`SubRip.LikeTimes`): the same rule with and without the blank line

- Read the style guides in full and give each limit its source
  - Why: the limits were second-hand, and the 12 frames beside a cut were a guess
  - Status: Done 2026-12-29 (docs/limits.md, linked from the page). All the starting limits are in Netflix's guides, but the
    one at a cut is half a second there. What else the guides say about cuts and gaps is in the backlog

- Step through the problems from the keyboard, and play just that subtitle
  - Why: a last check goes through every problem, and each one was a click, then play and pause
  - Status: Done 2026-12-31, in every style: the arrows go through the problems (only those shown, where some are), space
    plays, R or its button plays just the subtitle, comma and full stop go a frame. In the plain style space
    scrolls the page until a subtitle is chosen
