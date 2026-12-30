# The limit at a cut, in seconds or in frames

Asked on 2026-12-30. Netflix's limit at a cut is half a second, and exactly that is allowed. Subproof's was 12 frames at any
frame rate, and 12 was reported.

Choices:

1. Seconds instead of frames, with rules files already saved still read.
2. **Either, chosen on the page and in the rules file** (the owner's idea, then recommended): guides count in both ways.

Answer: **2, with seconds as the start**: half a second.

- A rules file has `cutSeconds` or `cutFrames`; one that sets both is refused. A saved one with `cutFrames` is still read.
- Exactly the limit is allowed in both. So a saved file with `cutFrames: 12` no longer reports 12 frames.
- On the page the number is turned into the other unit at the frame rate in use, to whole frames no fewer than the
  seconds: half a second is 13 frames at 25 a second.
- A browser that had kept the old starting 12 frames, with no rules file loaded, gets the new start: nobody chose the 12.
- The other limits keep their units: nobody has asked for more.
