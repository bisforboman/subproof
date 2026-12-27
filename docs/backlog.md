# Backlog

Next is in priority order. A finished item moves to `docs/backlog-done.md`.

## Next

- Say how much to cut from a subtitle that is too fast and has no room
  - Why: it has no automatic fix, so a person shortens it and wants to know by how much
  - Status: Next

- Add, delete, split and merge subtitles
  - Why: the editor changes only the ones there are
  - Status: Next

- WebVTT
  - Why: step 1 of the plan
  - Status: Next

- Compare SubRip.Parse with FFmpeg's reading of the same files
  - Why: the plan's reference for reading; blank lines inside a text and odd numbering are where readers differ
  - Status: Next

- Subtitles after the video's end
  - Why: with the video added, its length is known
  - Status: Next

- Find the cuts faster, and from a version of the finder that can't change under this page
  - Why: 45 minutes takes about 20 min at 640x360 and hours at 1920x1080, on one worker; shotdetector-web's own page
    splits a video across several. And its live worker's messages are its internals: page-check finds out when they
    change, but only then. Its npm package, once published, has the API for both but the splitting
  - Status: Next

- Read the style guides in full and give each limit its source
  - Why: today's limits are second-hand, and the 12 frames beside a cut are a guess (docs/plan.md)
  - Status: Next

## Waiting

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
