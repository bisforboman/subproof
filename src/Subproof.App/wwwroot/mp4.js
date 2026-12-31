// An MP4's or MOV's tables: the boxes, and from them the picture's frame rate and end.

const COMMON = [24000 / 1001, 24, 25, 30000 / 1001, 30, 48000 / 1001, 48, 50, 60000 / 1001, 60, 100, 120000 / 1001, 120];

/**
 * The picture: { rate, end }, its frames a second and when it ends, in seconds, on the film's own time. Null for each that
 * the tables don't say: another file or frames in fragments, and the rate where frames last differently long, as many
 * phones record.
 */
export async function picture(file) {
  const moov = await findMoov(file), mvhd = first(moov, 'mvhd');
  for (const trak of mvhd ? boxes(moov, 'trak') : []) {
    const media = first(trak, 'mdia'), handler = first(media, 'hdlr');
    if (!handler || name(handler, 8) !== 'vide') continue;
    const stts = first(first(first(media, 'minf'), 'stbl'), 'stts'), mdhd = first(media, 'mdhd');
    if (!stts || !mdhd) continue;
    const runs = Array.from({ length: stts.getUint32(4) }, (_, i) => ({ frames: stts.getUint32(8 + 8 * i), ticks: stts.getUint32(12 + 8 * i) }));
    if (runs.reduce((n, r) => n + r.frames, 0) < 2) continue;   // a still, such as a cover
    return { rate: frameRate(runs, scaleOf(mdhd)), end: trackEnd(first(trak, 'tkhd'), scaleOf(mvhd)) };
  }
  return { rate: null, end: null };
}

const long = view => view.getUint8(0) === 1;   // version 1 of a box, with its times in 8 bytes
const scaleOf = header => header.getUint32(long(header) ? 20 : 12);

// The track's length with its edits made: a wait before it, less what is cut from it.
function trackEnd(tkhd, scale) {
  const end = tkhd && (long(tkhd) ? Number(tkhd.getBigUint64(28)) : tkhd.getUint32(20)) / scale;
  return end > 0 && end < 1e6 ? end : null;   // all ones when it isn't known
}

function frameRate(runs, scale) {
  const all = runs.reduce((n, r) => n + r.frames, 0);
  // How long most frames last. A tick more or less is rounding: 1000 ticks a second write 23.976 as 41, 42, 42.
  const lasting = new Map();
  for (const { frames, ticks } of runs) lasting.set(ticks, (lasting.get(ticks) ?? 0) + frames);
  const [usual] = [...lasting].reduce((a, b) => b[1] > a[1] ? b : a);
  const same = runs.filter(r => Math.abs(r.ticks - usual) <= 1), frames = same.reduce((n, r) => n + r.frames, 0);
  if (frames < all * 0.95 && all - frames > 1) return null;   // the last one often lasts differently
  const rate = scale * frames / same.reduce((n, r) => n + r.frames * r.ticks, 0);
  return Number.isFinite(rate) && rate > 0 ? COMMON.find(c => Math.abs(rate / c - 1) < 0.0004) ?? rate : null;
}

/** The box that says what is in an MP4 or MOV and where, or null: another file. */
export async function findMoov(file) {
  for (let at = 0; at + 8 <= file.size;) {
    const head = new DataView(await file.slice(at, at + 16).arrayBuffer());
    let size = head.getUint32(0), skip = 8;
    if (size === 1 && head.byteLength === 16) [size, skip] = [Number(head.getBigUint64(8)), 16];
    if (size === 0) size = file.size - at;
    if (size < skip || !/^[\x20-\x7E]{4}$/.test(name(head, 4))) return null;
    if (name(head, 4) === 'moov') return size > 200e6 ? null : new DataView(await file.slice(at + skip, at + size).arrayBuffer());
    at += size;
  }
  return null;
}

export const name = (view, at) => String.fromCharCode(view.getUint8(at), view.getUint8(at + 1), view.getUint8(at + 2), view.getUint8(at + 3));

export function* boxes(view, wanted, at = 0) {
  while (at + 8 <= view.byteLength) {
    const size = view.getUint32(at) || view.byteLength - at;
    if (size < 8 || at + size > view.byteLength) return;
    if (!wanted || name(view, at + 4) === wanted) yield new DataView(view.buffer, view.byteOffset + at + 8, size - 8);
    at += size;
  }
}

export const first = (view, wanted, at) => view ? boxes(view, wanted, at).next().value ?? null : null;
