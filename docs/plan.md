# The plan

Several free pages already check an SRT for speed, overlaps and line length without uploading it. None that turned up
in a quick search (2026-12-27) mentions cuts. So: do the ordinary checks well, and win on the picture, with cuts, fixes
and context in one place.

For freelance subtitlers and small post houses doing a last check before delivery, and anyone sent a subtitle file to
approve.

## What it is not

Subproof checks subtitles. [Noga](https://github.com/bomanium/noga) checks a delivery's picture and sound (black,
loudness, dropped frames and so on) and doesn't look at subtitles. They are separate tools, and neither needs the other.
Noga could one day report subtitle problems through `Subproof.Core`, but nothing is planned.

## Steps

1. **Text only**: read SRT and WebVTT, run the checks, list the problems.
2. **Fix and save**: edit text and times, safe automatic fixes, undo, download.
3. **With the video**: player, timeline, cuts from ShotDetector, the checks against them.
4. **Launch**: a demo file, an installable page, a README saying where each limit comes from.

Not in the first version: speech recognition, sync against speech, translation; judging wording or spelling; TTML,
EBU STL, image-based or burned-in subtitles; subtitle tracks inside a video file.

## Checks and starting limits

| Check | Limit | Automatic fix |
|---|---|---|
| Reading speed | 17 characters per second | Extend it if there is room, otherwise say how much to cut |
| Line length and count | 42 characters, 2 lines | Break the line again |
| Time on screen | 5/6 s to 7 s | Extend when too short |
| Overlap and gap | 2 frames between subtitles | End the first one earlier |
| Beside a cut | 12 frames (placeholder, no source yet) | Snap to the cut |
| End of programme | Nothing after the last frame | End with the picture |

All limits adjustable. Speed, line length, duration and gap are Netflix's **as quoted in search results**, not yet read
in the guides themselves:
[general requirements](https://backlothelp.netflix.com/hc/en-us/articles/215758617),
[timing](https://backlothelp.netflix.com/hc/en-us/articles/360051554394-Timed-Text-Style-Guide-Subtitle-Timing-Guidelines),
[template](https://backlothelp.netflix.com/hc/en-us/articles/219375728). Swedish limits are not confirmed.

## How it is built

- Set up like [shotdetector-web](https://github.com/bisforboman/shotdetector-web): a static page, .NET on WebAssembly in
  a worker, GitHub Pages.
- `Subproof.Core`: reading and checking, with no browser code, so other programs can use it too.
- Cuts from ShotDetector, on the video formats shotdetector-web reads.

## How we know it is right

- Each limit names its source on the page.
- Every check has tests just inside and just outside its limit.
- Reading a file is compared with FFmpeg's reading of it.
- Subtitles nobody edited come out exactly as they went in.

## What could go wrong

- Episodes in MKV, HEVC or ProRes: no cuts or picture, text checks only.
- Finding the cuts in a full episode may be slow in a browser. Measure it before building on it.
- A wrong cut gives a wrong warning, so cuts must be removable by hand.
