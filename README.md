# Subproof

A subtitle checker for the browser that knows where the cuts are. Drop in a subtitle file, and the video if you have
it; see what is too fast, too long, overlapping or hanging over a cut; fix it beside the picture and download the
corrected file. Nothing is uploaded.

It checks the subtitles only: their timing and layout, against the text and the cuts. The video is there to show them
in place and to find the cuts; its picture and sound aren't checked. For those there is
[Noga](https://github.com/bomanium/noga), a separate tool.

**Status: just started.** There is no page to use yet. `src/Subproof.Core` reads SubRip (.srt) files; the checks come
next. [The plan](docs/plan.md), [the backlog](docs/backlog.md), and a working
[mockup of the page](docs/mockups/2026-12-27-first-page.html) (download it and open it in a browser).

## Building

Needs the .NET 10 SDK.

```
dotnet test Subproof.slnx
```

## Licence

MIT ([LICENSE](LICENSE)).
