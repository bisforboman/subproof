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

- `main` is protected: changes go in by pull request, with CI's `build` check green. Auto-merge is available and merged
  branches are deleted.
- Before pushing: `dotnet test Subproof.slnx` and `dotnet tool run bro format Subproof.slnx --verify-no-changes` (CI runs
  both, and builds with `-warnaserror`). Once per clone: `git config core.hooksPath .githooks`, which formats staged files.
- Code style: StyleBro, with shotdetector's conventions (`.editorconfig`). The analyzers' version
  (Directory.Packages.props) and the tool's (.config/dotnet-tools.json) move together.
- Actions pinned by commit SHA, the tag in a comment. Commit messages: what and why. Small commits.

## Layout

- `src/Subproof.Core`: `Subtitle`, `SubRip` (reads .srt), `Checks` (`Run` gives the `Problem`s under `Limits`; the checks that
  need no video).
- `tests/Subproof.Tests`: xunit.
- `docs/mockups/`: the page's mockup, one self-contained HTML file with made-up content.
