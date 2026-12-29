# Where the limits come from

The starting limits are Netflix's. They are one company's rules for its own deliveries, not a standard; use your client's.
Read in full on 2026-12-29, with the date each guide was last changed:

- **General**: [General Requirements](https://partnerhelp.netflixstudios.com/hc/en-us/articles/215758617-Timed-Text-Style-Guide-General-Requirements), 2026-07-06
- **Timing**: [Subtitle Timing Guidelines](https://partnerhelp.netflixstudios.com/hc/en-us/articles/360051554394-Timed-Text-Style-Guide-Subtitle-Timing-Guidelines), 2026-10-01
- **Templates**: [Subtitle Templates](https://partnerhelp.netflixstudios.com/hc/en-us/articles/219375728-Timed-Text-Style-Guide-Subtitle-Templates), 2026-08-14
- **Swedish**: [Swedish](https://partnerhelp.netflixstudios.com/hc/en-us/articles/216014517-Swedish-Timed-Text-Style-Guide), 2025-12-19
- **English**: [USA](https://partnerhelp.netflixstudios.com/hc/en-us/articles/217350977-English-USA-Timed-Text-Style-Guide) and
  [UK](https://partnerhelp.netflixstudios.com/hc/en-us/articles/30806198616339-English-UK-Timed-Text-Style-Guide), 2026-04-28

| Rule | Starts at | Source |
|---|---|---|
| `maxCharactersPerSecond` | 17 | Swedish, section 15, and Templates, section 23 (English templates), for adult programmes. It depends on the language and the audience: see below |
| `maxLineLength` | 42 | Swedish, section 3; English, I.2 and II.3; Templates, section 5: "for most Latin alphabet languages" |
| `maxLines` | 2 | General, section 4 |
| `minSeconds` | 5/6 | General, section 1; Templates, section 12. Timing, section 3, says "20 frames (or 4/5 sec)": 20 frames are 5/6 s at 24 a second and 4/5 s at 25 |
| `maxSeconds` | 7 | General, section 1; Templates, section 12 |
| `minGapFrames` | 2 | Timing, section 5: at any frame rate |
| `cutFrames` | 12 | Timing, section 4, but not quite as it says: see below |
| `frameRate` | 25 | None: used only where the video's own isn't known |

None of the guides says whether spaces count as characters. Subproof counts them.

## Reading speed

In characters per second, at most:

| | Adults | Children |
|---|---|---|
| Swedish | 17 | 13 |
| Swedish, for the deaf and hard of hearing | 20 | 17 |
| English | 20 | 17 |
| English templates | 17 | 15 |

## At a cut

The guide counts in half seconds: 12 frames at 24 a second, 15 at 30, 30 at 60. The first two are checked, the rest not:

1. A subtitle that crosses a cut starts at least half a second before it, or else on it.
2. It ends at least half a second after the cut, or else 2 frames before it. This is said as advice ("may"), if the
   reading speed permits.
3. Speech that starts within half a second after a cut: the subtitle starts on the cut.
4. A subtitle that would end within half a second before a cut goes on until 2 frames before it.
5. Two subtitles are 2 frames apart, or half a second or more: never 3 to 11 frames at 24 a second.

Where `cutFrames` differs from 1 and 2: it is a number of frames, the same at every frame rate, and 12 frames is still a
problem. So at 24 a second exactly half a second is reported, which the guide allows, and at 30 a second 13 and 14
frames pass, which it doesn't.
