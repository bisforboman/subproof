// The timeline under the video: the subtitles, the sound and the cuts around the moment shown, which stays in the
// middle. Dragging moves through the film, a tap goes to that moment.
import { RATE } from './sound.js';

const SPANS = [5, 10, 20, 40, 90, 240, 600, 1800, 7200];
const TOP = 16, BARS = 26;   // the times' row and the subtitles' row, in pixels

/** `data()` gives { subtitles, bad (a Set of places with problems), cuts, peaks }, each maybe null. */
export function timeline({ canvas, video, data }) {
  const context = canvas.getContext('2d'), probe = document.createElement('i');
  probe.hidden = true;
  canvas.after(probe);
  let span = 20, colours = null, waiting = false, wanted = null, loudest = 1, measured = null;

  const colour = name => {
    probe.style.color = `var(--${name})`;
    return getComputedStyle(probe).color;
  };
  const length = () => Number.isFinite(video.duration) ? video.duration : 0;
  const now = () => wanted ?? video.currentTime;

  function seek(time) {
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
    const { subtitles, bad, cuts, peaks } = data(), from = now() - span / 2, x = t => (t - from) / span * width;
    context.setTransform(scale, 0, 0, scale, 0, 0);
    context.clearRect(0, 0, width, height);
    context.fillStyle = colours.panel;
    context.fillRect(x(0), 0, x(length()) - x(0), height);
    context.font = '12px system-ui, sans-serif';
    context.textBaseline = 'middle';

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

    context.fillStyle = colours.muted;
    if (peaks) {
      // Drawn against the film's own loudest moment, so that a quiet mix is seen too.
      if (measured !== peaks) [measured, loudest] = [peaks, Math.max(0.05, peaks.reduce((a, b) => Math.max(a, b), 0))];
      const middle = (TOP + BARS + height) / 2 + 2, half = (height - TOP - BARS) / 2 - 4;
      for (let px = 0; px < width; px++) {
        const a = Math.floor((from + px / width * span) * RATE), b = Math.max(a + 1, Math.floor((from + (px + 1) / width * span) * RATE));
        let peak = 0;
        for (let i = Math.max(0, a); i < Math.min(b, peaks.length); i++) peak = Math.max(peak, peaks[i]);
        const h = Math.max(peaks[a] === undefined ? 0 : 0.5, peak / loudest * half);
        context.fillRect(px, middle - h, 1, 2 * h);
      }
    }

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
      context.fillText(`${i + 1} ${s.text.replace(/<[^>]*>|\{\\[^}]*\}/g, '').replace(/\n/g, ' ')}`, Math.max(left, 0) + 5, TOP + BARS / 2 + 1);
      context.restore();
    });

    context.fillStyle = colours.cut;
    for (const c of cuts) if (c > from && c < from + span) context.fillRect(x(c) - 1, 0, 2, height);
    context.fillStyle = colours.fg;
    context.fillRect(width / 2 - 1, 0, 2, height);

    canvas.setAttribute('aria-valuemax', length().toFixed(1));
    canvas.setAttribute('aria-valuenow', now().toFixed(1));
    canvas.setAttribute('aria-valuetext', `${now().toFixed(1)} seconds`);
  }

  let drag = null;
  canvas.addEventListener('pointerdown', e => {
    if (e.button) return;
    drag = { x: e.clientX, time: now(), moved: false };
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', e => {
    if (!drag) return;
    const dx = e.clientX - drag.x;
    if (Math.abs(dx) > 4) drag.moved = true;
    if (drag.moved) seek(drag.time - dx / canvas.clientWidth * span);
  });
  canvas.addEventListener('pointerup', e => {
    if (drag && !drag.moved) seek(drag.time + ((e.clientX - canvas.getBoundingClientRect().left) / canvas.clientWidth - 0.5) * span);
    drag = null;
  });
  canvas.addEventListener('pointercancel', () => { drag = null; });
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
    zoom(by) {
      span = SPANS[Math.max(0, Math.min(SPANS.length - 1, SPANS.indexOf(span) + by))];
      draw();
    },
  };
}
