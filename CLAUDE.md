# Subproof

A subtitle checker for the browser that knows where the cuts are. Repo: `github.com/bisforboman/subproof`, public, MIT.
It checks subtitles only, not a video's picture and sound.
What it is to be, in which order, and the limits: docs/plan.md. The work: docs/backlog.md. Decisions: docs/decisions/.

## Rules

- **Never commit customer files**, subtitles or media. Tests use small made-up subtitles.
- **Each limit names its source.** One without a source is marked as such in docs/plan.md; don't present it as a standard.
- `Subproof.Core` has no browser code and no packages of its own.
- Every check has tests just inside and just outside its limit.
- Decisions are the owner's: ask, and record question, choices and answer in `docs/decisions/YYYY-MM-DD-<what>.md`.

## Working on it

- `main` is not protected yet (docs/backlog.md, Waiting).
- Before pushing: `dotnet test Subproof.slnx` and `dotnet tool run bro format Subproof.slnx --verify-no-changes` (CI runs
  both, and builds with `-warnaserror`). Once per clone: `git config core.hooksPath .githooks`, which formats staged files.
- Code style: StyleBro, with shotdetector's conventions (`.editorconfig`). The analyzers' version
  (Directory.Packages.props) and the tool's (.config/dotnet-tools.json) move together.
- Actions pinned by commit SHA, the tag in a comment. Commit messages: what and why. Small commits.

## Layout

- `src/Subproof.Core`: `Subtitle`, `SubtitleFile` (reads and writes .srt and .vtt; what differs
  between them is in `SubRip` and `WebVtt`), `Rules` (the limits, and as a JSON file: docs/rules.md),
  `Checks` (`Run` gives the `Problem`s under them; the cuts
  are given to it).
- `src/Subproof.App`: the page. `wwwroot/` (plain HTML, CSS and JavaScript) and `Api`, the .NET it calls on browser-wasm
  (published without the wasm-tools workload). Text from a file goes into the page as text, never as HTML.
  `encoding.js` (the file's bytes as text and back), `player.js` (the video, the subtitles as its text track), `style.js` and `styles.css` (the page's other styles: Cinema, Proof, Shots;
  `looks.js` draws their timeline, `script.js` Proof's list, `stills.js` the shots' pictures), `timeline.js` (canvas; the selected
  subtitle's edges dragged), `sound.js` (the waveform; an MP4's AAC
  read on its own), `mp4.js` (an MP4's tables; the picture's frame rate and end), `cuts.js` (shotdetector-web's live worker finds the cuts: its messages are that project's internals,
  so page-check, which runs it, is what tells when they change).
- Editing: `Fixes` (Core) offers a fix only if it takes its problem away and neither makes another nor makes one worse;
  `SubtitleFile.Update` writes only what differs, `SubtitleFile.Replace` puts
  subtitles in or takes them out (and numbers the file again), with `Edits` deciding their times and text. The page's truth is the file's text (`file.text` in `app.js`): every change goes
  through `change()`, one after another, and undo is the texts before.
- `tests/Subproof.Tests`: xunit. `FFmpegTests` compares the reading with FFmpeg's; without `ffprobe` on the PATH it is
  skipped, except in CI.
- `tools/page-check`: the published page in Chrome (`dotnet publish src/Subproof.App -c Release -o out/publish`, `npm ci
  --prefix tools/page-check`, `node tools/page-check/check.cjs out/publish/wwwroot [screenshots' folder]`; `CHROME` names
  another executable).
- `.github/workflows/ci.yml`: everything above on each push and pull request; on `main` it deploys that page to GitHub Pages.
- `docs/mockups/`: the page's mockup, one self-contained HTML file with made-up content.
