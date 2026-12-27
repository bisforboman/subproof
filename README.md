# Subproof

A subtitle checker for the browser that knows where the cuts are. Drop in a subtitle file, and the video if you have
it; see what is too fast, too long, overlapping or hanging over a cut; fix it beside the picture and download the
corrected file. Nothing is uploaded.

It checks the subtitles only: their timing and layout, against the text and the cuts. The video is there to show them
in place and to find the cuts; its picture and sound aren't checked.

**Status: early.** The page reads SubRip (.srt) files and lists what breaks the limits: reading speed, line length and
count, time on screen, overlaps and gaps. The limits can be changed, and
loaded from and saved to [a rules file](docs/rules.md). With the video
added, a problem is shown in it. It doesn't find the cuts or fix anything yet. [The plan](docs/plan.md), [the backlog](docs/backlog.md), and a working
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
