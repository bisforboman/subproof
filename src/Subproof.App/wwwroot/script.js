// Proof's list: every subtitle as in a script, shot by shot, with its problems marked in the text and noted beside it.
// Text from the file only ever goes in as text.
import { withoutTags } from './player.js';

const node = (tag, className, ...children) => {
  const e = document.createElement(tag);
  if (className) e.className = className;
  e.append(...children);
  return e;
};

// The text with what is wrong marked: what there is no time to read, what is past the line's limit, and the word where
// a problem of time is, the first or the last.
function marked(text, subtitle, problems) {
  const letters = [...withoutTags(text)], wrong = letters.map(() => ''), of = kind => problems.find(({ kind: k }) => k === kind);
  const fast = of('tooFast'), long = of('lineTooLong');
  let read = 0, column = 0;
  letters.forEach((letter, i) => {
    if (letter === '\n') return column = 0;
    column++;
    read++;
    if (fast && read > fast.limit * (subtitle.end - subtitle.start) || long && column > long.limit) wrong[i] = 'past';
  });
  const circle = (from, to) => { for (let i = from; i < to; i++) wrong[i] ||= 'word'; };
  const words = [...letters.join('').matchAll(/\S+/g)].map(m => [[...letters.join('').slice(0, m.index)].length, [...m[0]].length]);
  if (words.length && (of('startsBeforeCut') || of('startsAfterCut'))) circle(words[0][0], words[0][0] + words[0][1]);
  if (words.length && ['overlap', 'gapTooSmall', 'gapToClose', 'tooShort', 'hangsOverCut', 'tooLong', 'endsBeforeCut', 'afterTheEnd'].some(of)) circle(words.at(-1)[0], words.at(-1)[0] + words.at(-1)[1]);

  const parts = [];
  for (let i = 0, from = 0; i <= letters.length; i++) {
    if (i < letters.length && wrong[i] === wrong[from]) continue;
    const piece = letters.slice(from, i).join('');
    if (piece) parts.push(wrong[from] ? node('mark', wrong[from], piece) : piece);
    from = i;
  }
  return parts;
}

/** `item(problem)` makes a problem's own list item, with its fix; `pick(place)` is called for a subtitle picked. */
export function script({ list, item, pick, picture }) {
  let shown = [];   // [{ canvas, time }]

  function draw() {
    for (const { canvas, time } of shown) {
      const { top, bottom } = canvas.getBoundingClientRect();
      if (canvas.dataset.done || bottom < 0 || top > innerHeight) continue;
      const still = picture(time);
      if (!still) continue;
      canvas.width = still.width;
      canvas.height = still.height;
      canvas.getContext('2d').drawImage(still, 0, 0);
      canvas.dataset.done = 'yes';
    }
  }
  list.addEventListener('scroll', draw, { passive: true });

  function select(place, scroll) {
    for (const li of list.querySelectorAll('li[data-place]')) {
      const on = Number(li.dataset.place) === place;
      li.classList.toggle('on', on);
      if (on && scroll) li.scrollIntoView({ block: 'nearest' });
    }
  }

  return {
    draw,
    select,
    clear() {
      shown = [];
      list.replaceChildren();
    },
    show({ subtitles, problems, cuts, selected }) {
      const at = new Map(), before = new Map();
      for (const problem of problems) {
        const [map, key] = problem.kind === 'unreadable' ? [before, problem.p.before] : [at, problem.p.index];
        map.set(key, [...map.get(key) ?? [], problem]);
      }
      const edges = [0, ...cuts], shots = edges.map(() => node('ol'));
      let shot = 0;
      const unread = i => { for (const problem of before.get(i) ?? []) shots[shot].append(item(problem)); };
      subtitles.forEach((s, i) => {
        while (shot + 1 < edges.length && (s.start + s.end) / 2 >= edges[shot + 1]) shot++;
        unread(i);
        const mine = at.get(i) ?? [], line = node('button', 'line', ...marked(s.text || '(no text)', s, mine.map(({ kind, p }) => ({ ...p, kind }))));
        line.type = 'button';
        line.onclick = () => pick(i);
        const li = node('li', i === selected ? 'on' : '', line, node('ul', 'notes', ...mine.map(item)));
        li.dataset.place = i;
        shots[shot].append(li);
      });
      unread(subtitles.length);
      shown = [];
      list.replaceChildren(...shots.map((ol, i) => {
        const canvas = node('canvas');
        shown.push({ canvas, time: i + 1 < edges.length ? (edges[i] + edges[i + 1]) / 2 : edges[i] + 1 });
        return node('section', '', canvas, ol);
      }));
      draw();
    },
  };
}
