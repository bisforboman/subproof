// How the timeline is drawn in the styles other than the plain one. `view` is what timeline.js gives them: the canvas'
// context and size, x(seconds) in pixels, and what there is to draw.
const TINTS = ['#f08a6b', '#7fb7d9', '#e8b85f', '#74c2a8', '#b7a0e6', '#8fa6ea', '#f19ab5'];
export const tint = shot => TINTS[shot % TINTS.length];
export const shotAt = (cuts, time) => cuts.filter(c => c <= time + 0.001).length;

const INK = '#17131c';
const clean = text => text.replace(/<[^>]*>|\{\\[^}]*\}/g, '');

function* shotsIn({ cuts, length, from, span }) {
  const edges = [0, ...cuts.filter(c => c < length), length];
  for (let i = 0; i < edges.length - 1; i++) if (edges[i + 1] > from && edges[i] < from + span) yield { i, start: edges[i], end: edges[i + 1] };
}

function box(context, left, top, width, height, radius, colour) {
  context.fillStyle = colour;
  context.beginPath();
  context.roundRect(left, top, width, height, Math.min(radius, width / 2));
  context.fill();
}

function grips(view, top, height, colour) {
  const s = view.subtitles[view.selected];
  if (s) for (const at of [s.start, s.end]) box(view.context, view.x(at) - 3, top, 6, height, 3, colour);
}

/** Cinema and Proof: the subtitles over the sound, and the film as a strip of its shots, parted at the cuts. */
export function strip(view) {
  const { context, width, height, x, colours, subtitles, bad, selected, stills, sound } = view;
  const film = view.film ? Math.round(height * 0.48) : 0, bars = Math.round(height * (film ? 0.26 : 0.5)), top = height - film;
  sound(bars + (top - bars) / 2, (top - bars) / 2 - 3, colours.muted);

  const tile = film * stills.ratio(), seconds = tile / width * view.span;
  if (film) for (const { start, end } of shotsIn(view)) {
    const left = x(start) + 1, right = x(end) - 1;
    context.save();
    context.beginPath();
    context.roundRect(left, top, Math.max(1, right - left), film, Math.min(6, Math.max(1, right - left) / 2));
    context.clip();
    context.fillStyle = colours.line;
    context.fillRect(left, top, right - left, film);
    for (let n = Math.max(0, Math.floor(-left / tile)); left + n * tile < Math.min(right, width); n++) {
      // Not right beside the next cut, where the picture may be the next shot's.
      const picture = stills.at(end - start < seconds ? (start + end) / 2 : Math.min(start + (n + 0.5) * seconds, end - 0.2));
      if (picture) context.drawImage(picture, left + n * tile, top, tile, film);
    }
    context.restore();
  }

  subtitles.forEach((s, i) => {
    const left = x(s.start), wide = Math.max(3, x(s.end) - left);
    if (left > width || left + wide < 0) return;
    context.globalAlpha = i === selected || bad.has(i) ? 1 : 0.45;
    box(context, left, 4, wide, bars - 6, 5, bad.has(i) ? colours.bad : colours.muted);
    context.globalAlpha = 1;
    if (i !== selected) return;
    context.strokeStyle = colours.fg;
    context.lineWidth = 2;
    context.stroke();
    context.lineWidth = 1;
  });
  grips(view, 2, bars - 2, colours.fg);
  context.fillStyle = colours.fg;
  context.fillRect(x(view.now) - 1, 0, 2, height);
}

/** Shots: each shot a colour of its own, each subtitle a card as wide as its time, dark when it has a problem. */
export function cards(view) {
  const { context, width, height, x, subtitles, bad, selected, sound } = view;
  for (const { i, start, end } of shotsIn(view)) {
    context.fillStyle = tint(i);
    context.fillRect(x(start), 0, x(end) - x(start), height);
  }
  sound(height - 30, 24, '#17131c55');
  context.fillStyle = INK;
  context.fillRect(x(view.now) - 1.5, 0, 3, height);

  const top = 34, tall = height - top - 74, size = 17, line = 21;
  const card = i => {
    const s = subtitles[i], left = x(s.start), wide = Math.max(4, x(s.end) - left), y = top + (i % 2) * 14, wrong = bad.has(i);
    if (left > width || left + wide < 0) return;
    if (i === selected) box(context, left - 4, y - 4, wide + 8, tall + 8, 17, '#fff');
    box(context, left, y, wide, tall, 14, wrong ? INK : '#fff');
    if (i === selected && !wrong) {
      context.strokeStyle = INK;
      context.lineWidth = 2;
      context.stroke();
      context.lineWidth = 1;
    }
    if (wrong) {
      context.font = '700 14px system-ui, sans-serif';
      context.fillStyle = INK;
      if (context.measureText(bad.get(i)).width < wide + 40) context.fillText(bad.get(i), left + 4, y - 14);
    }
    if (wide < 30) return;
    context.save();
    context.beginPath();
    context.rect(left, y, wide - 6, tall - 4);
    context.clip();
    context.font = `700 ${size}px system-ui, sans-serif`;
    context.fillStyle = wrong ? '#fff' : INK;
    let row = y + 22;
    for (const words of clean(s.text).split('\n').map(l => l.split(' '))) {
      let now = '';
      for (const word of words) {
        if (now && context.measureText(`${now} ${word}`).width > wide - 24) {
          context.fillText(now, left + 12, row);
          row += line;
          now = word;
        } else now = now ? `${now} ${word}` : word;
      }
      context.fillText(now, left + 12, row);
      row += line;
    }
    context.restore();
  };
  subtitles.forEach((_, i) => { if (i !== selected) card(i); });
  if (subtitles[selected]) {
    card(selected);
    grips(view, top + (selected % 2) * 14 + tall / 2 - 18, 36, bad.has(selected) ? '#fff' : INK);
  }
}
