# Rules files

The limits as a JSON file, to keep one for each client or share it. On the page: **Rules**, then **Load** or **Save**, or
drop the file on the page. [An example](rules-example.json).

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
| `frameRate` | The video's frames per second, for counting the gap | 25 |

- A rule left out keeps its starting value.
- `null` turns a check off. `frameRate` can't be null.
- A name that isn't in the table is refused, so a misspelt rule doesn't go unnoticed.
- `//` comments are allowed.
- Overlaps, and subtitles that end before they start, are always reported.
