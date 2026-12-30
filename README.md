# Subproof

A subtitle checker for the browser that knows where the cuts are. Drop in a subtitle file, and the video if you have
it; see what is too fast, too long, overlapping or hanging over a cut; fix it beside the picture and download the
corrected file. Nothing is uploaded.

It checks the subtitles only: their timing and layout, against the text and the cuts. The video is there to show them
in place and to find the cuts; its picture and sound aren't checked.

**Status: early.** The page reads SubRip (.srt) and WebVTT (.vtt) files and lists what breaks the limits: reading speed, line length and
count, time on screen, overlaps and gaps. The limits can be changed, and
loaded from and saved to [a rules file](docs/rules.md). With the video
added, a problem is shown in it. A timeline under it
has the sound's waveform and the cuts, and subtitles that slip over a cut are found. Problems
with a safe fix are fixed one at a time or all at once, the rest by hand: the text, or the times by dragging a
subtitle's edges on the timeline. Subtitles are added, deleted, split and merged too. Undo, then download the corrected file; what isn't changed stays as it was in the file.

The page comes in four styles, chosen at its top: Plain, Cinema, Proof and Shots.

The cuts are found by [shotdetector-web](https://github.com/bisforboman/shotdetector-web), loaded from its live page when
asked for; the video is read in the browser and never sent. [The plan](docs/plan.md), [the backlog](docs/backlog.md), and a working
[mockup of the page](docs/mockups/2026-12-27-first-page.html) (download it and open it in a browser).

## Building

Needs the .NET 10 SDK.

```
dotnet test Subproof.slnx
dotnet run --project src/Subproof.App
```

The second serves the page on this machine and prints its address.

## Licence

MIT ([LICENSE](LICENSE)).
