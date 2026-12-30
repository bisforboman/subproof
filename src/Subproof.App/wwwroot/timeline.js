// The timeline under the video: the subtitles, the sound and the cuts around the moment shown, which stays in the
// middle. Dragging moves through the film, a tap goes to that moment and selects the subtitle there, whose edges can
// then be dragged.
import { cards, shotAt, strip, tint } from './looks.js';
import { RATE } from './sound.js';

const SPANS = [5, 10, 20, 40, 90, 240, 600, 1800, 7200];
const SNAP = 8, GRIP = { mouse: 7, other: 16 };   // pixels
const TOP = 16, BARS = 26;   // the times' row and the subtitles' row, in pixels

/**
 * `data()` gives { style, film (whether there is a video), subtitles, bad (a Map from each place with a problem to that
 * problem's name), cuts, peaks, selected (a place), frame, gap (seconds,
 * the shortest a subtitle can be and the space between two) }. `select(place or null)` and `retime(place, { start, end })`
 * are called for what is done here, `moved()` when a moment is gone to with no video to say so. `stills`: stills.js.
 */
export function timeline({ canvas, video, data, select, retime, moved, stills }) {
  const context = canvas.getContext('2d'), probe = document.createElement('i');
  probe.hidden = true;
  canvas.after(probe);
  let still = 0;   // the moment shown when there is no video
  let span = 20, colours = null, waiting = false, wanted = null, loudest = 1, measured = null;

  const colour = name => {
    probe.style.color = `var(--${name})`;
    return getComputedStyle(probe).color;
  };
  const length = () => Number.isFinite(video.duration) ? video.duration : data().film ? 0 : (data().subtitles ?? []).reduce((last, s) => Math.max(last, s.end), 0) + 1;
  const now = () => data().film ? wanted ?? video.currentTime : still;
  let edge = null;   // the edge being dragged: { place, side, from, x, middle, start, end, moved }

  function seek(time) {
    if (!data().film) {
      still = Math.max(0, Math.min(length(), time));
      draw();
      return moved();
    }
    wanted = Math.max(0, Math.min(length(), time));
    // One seek at a time: the newest place asked for is gone to when the one before it is reached.
    if (!video.seeking) video.currentTime = wanted;
    draw();
  }
  video.addEventListener('seeked', () => {
    if (wanted !== null && Math.abs(video.currentTime - wanted) > 0.02) video.currentTime = wanted;
    else wanted = null;
    draw();
  });

  function draw() {
    if (waiting) return;
    waiting = true;
    requestAnimationFrame(() => {
      waiting = false;
      paint();
      if (!video.paused && !video.ended) draw();
    });
  }

  function paint() {
    const width = canvas.clientWidth, height = canvas.clientHeight, scale = devicePixelRatio;
    if (!width) return;
    if (canvas.width !== Math.round(width * scale) || canvas.height !== Math.round(height * scale)) {
      canvas.width = Math.round(width * scale);
      canvas.height = Math.round(height * scale);
    }
    colours ??= Object.fromEntries(['fg', 'muted', 'line', 'panel', 'accent', 'bad', 'cue', 'bad-cue', 'cut', 'bg'].map(n => [n, colour(n)]));
    const { style, film, subtitles: all, bad, cuts, peaks, selected } = data(), from = (edge?.middle ?? now()) - span / 2, x = t => (t - from) / span * width;
    const subtitles = edge ? all?.map((s, i) => i === edge.place ? { ...s, start: edge.start, end: edge.end } : s) : all;
    context.setTransform(scale, 0, 0, scale, 0, 0);
    context.clearRect(0, 0, width, height);
    context.textBaseline = 'middle';
    const sound = (middle, half, colour) => {
      if (!peaks) return;
      // Drawn against the film's own loudest moment, so that a quiet mix is seen too.
      if (measured !== peaks) [measured, loudest] = [peaks, Math.max(0.05, peaks.reduce((a, b) => Math.max(a, b), 0))];
      context.fillStyle = colour;
      for (let px = 0; px < width; px++) {
        const a = Math.floor((from + px / width * span) * RATE), b = Math.max(a + 1, Math.floor((from + (px + 1) / width * span) * RATE));
        let peak = 0;
        for (let i = Math.max(0, a); i < Math.min(b, peaks.length); i++) peak = Math.max(peak, peaks[i]);
        const h = Math.max(peaks[a] === undefined ? 0 : 0.5, peak / loudest * half);
        context.fillRect(px, middle - h, 1, 2 * h);
      }
    };
    describe();
    colourPage(style === 'shots' ? tint(shotAt(cuts, now())) : '');
    if (style !== 'plain') {
      const view = { context, width, height, x, from, span, length: length(), now: now(), film, colours, subtitles: subtitles ?? [], bad, cuts, selected, stills, sound };
      return style === 'shots' ? cards(view) : strip(view);
    }
    context.fillStyle = colours.panel;
    context.fillRect(x(0), 0, x(length()) - x(0), height);
    context.font = '12px system-ui, sans-serif';

    context.fillStyle = colours.muted;
    const step = [1, 2, 5, 10, 30, 60, 120, 300, 600, 1800].find(s => s / span * width > 60) ?? 3600;
    for (let t = Math.max(0, Math.ceil(from / step) * step); t < Math.min(from + span, length()); t += step)
      context.fillText(`${Math.floor(t / 60)}:${String(t % 60).padStart(2, '0')}`, x(t) + 3, TOP / 2);

    // Each subtitle's time through the whole height, behind the sound: whether it comes and goes with the speech.
    (subtitles ?? []).forEach((s, i) => {
      const left = x(s.start), wide = Math.max(2, x(s.end) - left);
      if (left > width || left + wide < 0) return;
      context.fillStyle = colours[bad.has(i) ? 'bad-cue' : 'cue'];
      context.fillRect(left, TOP, wide, height - TOP);
      context.fillStyle = colours[bad.has(i) ? 'bad' : 'accent'];
      context.fillRect(left, TOP, 1, height - TOP);
      context.fillRect(left + wide - 1, TOP, 1, height - TOP);
    });

    sound((TOP + BARS + height) / 2 + 2, (height - TOP - BARS) / 2 - 4, colours.muted);

    (subtitles ?? []).forEach((s, i) => {
      const left = x(s.start), wide = Math.max(2, x(s.end) - left);
      if (left > width || left + wide < 0) return;
      const wrong = bad.has(i);
      context.fillStyle = colours[wrong ? 'bad-cue' : 'cue'];
      context.fillRect(left, TOP, wide, BARS);
      context.strokeStyle = colours[wrong ? 'bad' : 'accent'];
      context.strokeRect(left + 0.5, TOP + 0.5, Math.max(1, wide - 1), BARS - 1);
      if (wide < 24) return;
      context.save();
      context.beginPath();
      context.rect(left, TOP, wide - 4, BARS);
      context.clip();
      context.fillStyle = colours.fg;
      context.fillText(edge?.place === i ? `${(s.end - s.start).toFixed(2)} s` : `${i + 1} ${s.text.replace(/<[^>]*>|\{\\[^}]*\}/g, '').replace(/\n/g, ' ')}`, Math.max(left, 0) + 5, TOP + BARS / 2 + 1);
      context.restore();
    });

    context.fillStyle = colours.cut;
    for (const c of cuts) if (c > from && c < from + span) context.fillRect(x(c) - 1, 0, 2, height);
    context.fillStyle = colours.fg;
    context.fillRect(x(now()) - 1, 0, 2, height);

    const chosen = subtitles?.[selected];
    if (chosen) {
      context.fillStyle = colours[bad.has(selected) ? 'bad' : 'accent'];
      for (const [at, inwards] of [[x(chosen.start), 1], [x(chosen.end), -1]]) {
        context.fillRect(at - 1.5, TOP, 3, height - TOP);
        context.beginPath();
        context.roundRect(inwards > 0 ? at - 8 : at, (TOP + BARS + height) / 2 - 14, 8, 28, 3);
        context.fill();
      }
    }
  }

  // Shots' page has the colour of the shot shown.
  let page = '';
  function colourPage(colour) {
    if (colour === page) return;
    page = colour;
    document.documentElement.style.setProperty('--bg', colour);
  }

  function describe() {
    canvas.setAttribute('aria-valuemax', length().toFixed(1));
    canvas.setAttribute('aria-valuenow', now().toFixed(1));
    canvas.setAttribute('aria-valuetext', `${now().toFixed(1)} seconds`);
  }

  const timeAt = e => now() + ((e.clientX - canvas.getBoundingClientRect().left) / canvas.clientWidth - 0.5) * span;

  // The selected subtitle's edge under the pointer: 'start', 'end' or null.
  function edgeAt(e) {
    const { subtitles, selected } = data(), s = subtitles?.[selected];
    if (!s) return null;
    const far = t => Math.abs(t - timeAt(e)) / span * canvas.clientWidth;
    const side = far(s.start) < far(s.end) ? 'start' : 'end';
    return far(s[side]) <= (e.pointerType === 'mouse' ? GRIP.mouse : GRIP.other) ? side : null;
  }

  // Moves the dragged edge, to a cut or a neighbour when near one: a start on the cut, an end the gap before it.
  function moveEdge(e) {
    const { subtitles, cuts, frame, gap } = data(), { place, side } = edge, start = side === 'start';
    const time = edge.from + (e.clientX - edge.x) / canvas.clientWidth * span;
    const places = cuts.map(c => start ? c : c - gap);
    subtitles.forEach((s, i) => { if (i !== place) places.push(start ? s.end + gap : s.start - gap); });
    const nearest = places.reduce((a, b) => Math.abs(b - time) < Math.abs(a - time) ? b : a, Infinity);
    const to = Math.abs(nearest - time) / span * canvas.clientWidth <= SNAP ? nearest : time;
    edge[side] = start ? Math.max(0, Math.min(to, edge.end - frame)) : Math.max(to, edge.start + frame);
    draw();
  }

  let drag = null;
  canvas.addEventListener('pointerdown', e => {
    if (e.button) return;
    const side = edgeAt(e);
    if (side) {
      const { subtitles, selected } = data(), { start, end } = subtitles[selected];
      edge = { place: selected, side, start, end, from: side === 'start' ? start : end, x: e.clientX, middle: now(), moved: false };
      canvas.setPointerCapture(e.pointerId);
      return;
    }
    drag = { x: e.clientX, time: now(), moved: false };
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', e => {
    if (edge) {
      if (Math.abs(e.clientX - edge.x) > 3) edge.moved = true;
      if (edge.moved) moveEdge(e);
      return;
    }
    if (!drag) {
      canvas.style.cursor = edgeAt(e) ? 'ew-resize' : '';
      return;
    }
    const dx = e.clientX - drag.x;
    if (Math.abs(dx) > 4) drag.moved = true;
    if (drag.moved) seek(drag.time - dx / canvas.clientWidth * span);
  });
  canvas.addEventListener('pointerup', e => {
    if (edge) {
      const { place, start, end, moved } = edge;
      edge = null;
      if (moved) retime(place, { start, end });
      draw();
      return;
    }
    if (drag && !drag.moved) {
      const time = timeAt(e), place = (data().subtitles ?? []).findLastIndex(s => s.start <= time && time < s.end);
      select(place < 0 ? null : place);
      seek(time);
    }
    drag = null;
  });
  canvas.addEventListener('pointercancel', () => {
    drag = edge = null;
    draw();
  });
  canvas.addEventListener('keydown', e => {
    const by = { ArrowLeft: -1, ArrowRight: 1, PageDown: -span / 2, PageUp: span / 2 }[e.key];
    if (by === undefined) return;
    e.preventDefault();
    seek(now() + by);
  });
  for (const event of ['play', 'timeupdate', 'seeking', 'loadedmetadata']) video.addEventListener(event, draw);
  new ResizeObserver(draw).observe(canvas);
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => {
    colours = null;
    draw();
  });

  return {
    draw,
    now,
    seek,
    // Another style: its colours, and as much of the film as suits it.
    restyle() {
      colours = null;
      span = { plain: 20, shots: 10 }[data().style] ?? (innerWidth < 700 ? 20 : 40);
      draw();
    },
    zoom(by) {
      span = SPANS[Math.max(0, Math.min(SPANS.length - 1, SPANS.indexOf(span) + by))];
      draw();
    },
  };
}
