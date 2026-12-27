# Backlog

Next is in priority order. A finished item moves to `docs/backlog-done.md`.

## Next

- WebVTT
  - Why: step 1 of the plan
  - Status: Next

- Compare SubRip.Parse with FFmpeg's reading of the same files
  - Why: the plan's reference for reading; blank lines inside a text and odd numbering are where readers differ
  - Status: Next

- Measure how long shotdetector-web takes to find the cuts in a 45-minute video
  - Why: decides whether finding cuts in the browser is realistic for an episode
  - Status: Next

- Subtitles after the video's end, and its frame rate
  - Why: with the video added, both could be read from it instead of asked for
  - Status: Next

- Read the style guides in full and give each limit its source
  - Why: today's limits are second-hand, and the 12 frames beside a cut are a guess (docs/plan.md)
  - Status: Next

## Waiting

- Turn on GitHub Pages
  - Why: ci.yml deploys the page from `main` once it is on; until then its deploy job is skipped. Settings, Pages, Source:
    GitHub Actions, then run CI again
  - Status: Waiting on the owner (repository settings)

- Protect `main`
  - Why: changes should need a pull request and a green `build`. Settings, Rules, Rulesets, New ruleset, Import a ruleset:
    `.github/rulesets/protect-main.json`. Then General: allow auto-merge, automatically delete head branches; and
    Advanced Security: Dependabot alerts and security updates. Then say so in CLAUDE.md
  - Status: Waiting on the owner, who put it off on 2026-12-27 until at a computer

- Import a cut list first, or find the cuts in the first release?
  - Why: importing one (shotdetector-web exports them) gets the release out sooner, at an extra step for the user
  - Status: Waiting on the owner

- Swedish limits as a preset from the start, or later?
  - Why: depends on who the first users are; needs the Swedish guidelines read
  - Status: Waiting on the owner

- Domains and trademarks for the name
  - Why: only the package registries were checked (docs/decisions/2026-12-27-name-subproof.md)
  - Status: Waiting on the owner
