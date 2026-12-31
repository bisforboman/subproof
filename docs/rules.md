# Rules files

The limits as a JSON file, to keep one for each client or share it. On the page: **Rules**, then **Load** or **Save**, or
drop the file on the page. [An example](rules-example.json). Where the starting values come from: [limits.md](limits.md).

| Rule | Is | Starts at |
|---|---|---|
| `name` | What the rules are called | |
| `source` | Where the numbers come from | |
| `maxCharactersPerSecond` | Reading speed, spaces counted | 17 |
| `maxLineLength` | Characters in a line, spaces counted | 42 |
| `maxLines` | Lines in a subtitle | 2 |
| `minSeconds` | Shortest time on screen | 5/6 |
| `maxSeconds` | Longest time on screen | 7 |
| `minGapFrames` | Frames between two subtitles | 2 |
| `closeGapSeconds` | A gap between two subtitles shorter than this, in seconds, is closed to `minGapFrames` | 0.5 |
| `cutSeconds` | How near a cut a subtitle may start or end, in seconds, unless it starts on the cut or ends `minGapFrames` or less before it | 0.5 |
| `cutFrames` | The same in frames, for a guide that counts in them: instead of `cutSeconds`, not with it | |
| `frameRate` | The video's frames per second, for counting gaps and cuts. The video's own is used instead where it is known: from an MP4 or MOV at once, from others once their cuts are found | 25 |

- A rule left out keeps its starting value.
- `null` turns a check off. `frameRate` can't be null.
- Exactly at a limit is allowed.
- A file with only `cutFrames` is counted in frames, so `"cutFrames": null` turns the checks at a cut off, too.
- A name that isn't in the table is refused, so a misspelt rule doesn't go unnoticed.
- `//` comments are allowed.
- Always reported: overlaps, subtitles that end before they start, with the video added those on screen after its end,
  and in SubRip a missing blank line between two subtitles and times not written in the usual way (`0:0:1,000`,
  `00:00:60,000`).
