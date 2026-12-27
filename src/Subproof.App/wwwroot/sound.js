// The waveform: how loud the sound is, RATE points a second, decoded by the browser. An MP4's AAC track is read on its
// own and decoded a minute at a time, so that an episode's video never has to fit in memory. Anything else is decoded
// whole, up to WHOLE bytes.

export const RATE = 100;
const WHOLE = 200e6;
const PART = 60;   // seconds
const NEAR = 32768;   // bytes

/** Resolves to { peaks, whole }: peaks[i] is the loudest sample, 0 to 1, of the i-th hundredth of a second. */
export async function readSound(file, { signal, onProgress }) {
  const track = await aacTrack(file).catch(() => null);
  signal.throwIfAborted();
  if (!track) {
    if (file.size > WHOLE) throw new Error('too large');
    const audio = await decode(await file.arrayBuffer(), 8000);
    signal.throwIfAborted();
    const peaks = new Float32Array(Math.ceil(audio.duration * RATE));
    put(peaks, audio, 0);
    return { peaks, whole: true };
  }

  const { times, offsets, sizes, end } = track;
  const peaks = new Float32Array(Math.max(1, Math.ceil(end * RATE)));
  for (let i = 0; i < sizes.length;) {
    const from = i;
    while (i < sizes.length && (i === from || times[i] < times[from] + PART)) i++;
    const audio = await decode(await frames(file, track, from, i), 16000);
    signal.throwIfAborted();
    put(peaks, audio, times[from]);
    onProgress(i / sizes.length);
  }
  return { peaks, whole: false };
}

// Frames `from` to `to`, each with its header, as one buffer. Frames near each other are read together, with what is
// between them: a read costs far more than its bytes.
async function frames(file, track, from, to) {
  const { offsets, sizes } = track, reads = [];
  let length = 0;
  for (let i = from; i < to; i++) {
    const last = reads.at(-1), end = offsets[i] + sizes[i];
    if (last && offsets[i] >= last.start && offsets[i] - last.end < NEAR) last.end = Math.max(last.end, end);
    else reads.push({ start: offsets[i], end, first: i });
    length += sizes[i] + 7;
  }
  const bytes = await Promise.all(reads.map(async r => new Uint8Array(await file.slice(r.start, r.end).arrayBuffer())));
  const out = new Uint8Array(length);
  for (let i = from, r = 0, at = 0; i < to; i++) {
    if (reads[r + 1]?.first === i) r++;
    out.set(adts(track, sizes[i]), at);
    out.set(bytes[r].subarray(offsets[i] - reads[r].start, offsets[i] - reads[r].start + sizes[i]), at + 7);
    at += sizes[i] + 7;
  }
  return out.buffer;
}

const decode = (bytes, rate) => new OfflineAudioContext(1, 1, rate).decodeAudioData(bytes);

function put(peaks, audio, start) {
  for (let c = 0; c < audio.numberOfChannels; c++) {
    const samples = audio.getChannelData(c);
    for (let i = 0; i < samples.length; i++) {
      const at = Math.floor((start + i / audio.sampleRate) * RATE), level = Math.abs(samples[i]);
      if (level > peaks[at]) peaks[at] = level;   // false outside the array too
    }
  }
}

// An AAC frame's ADTS header, which says to a decoder what the MP4 says once for the whole track.
function adts({ type, frequency, channels }, size) {
  const length = size + 7;
  return new Uint8Array([0xFF, 0xF1, (type - 1) << 6 | frequency << 2 | channels >> 2,
    (channels & 3) << 6 | length >> 11, length >> 3 & 0xFF, (length & 7) << 5 | 0x1F, 0xFC]);
}

/** Where the first AAC track's frames are in an MP4 or MOV and when each starts, or null: another file, codec or layout. */
async function aacTrack(file) {
  const moov = await findMoov(file);
  if (!moov) return null;
  for (const trak of boxes(moov, 'trak')) {
    const media = first(trak, 'mdia'), handler = media && first(media, 'hdlr');
    if (!handler || name(handler, 8) !== 'soun') continue;
    const table = first(first(media, 'minf'), 'stbl'), config = aacConfig(first(table, 'stsd'));
    const samples = config && sampleTable(table);
    if (!samples?.sizes.length) return null;   // not AAC, or its frames are in fragments
    const header = first(media, 'mdhd'), scale = header.getUint32(header.getUint8(0) === 1 ? 20 : 12);
    const shift = editShift(first(trak, 'edts'), scale, moov);
    const times = samples.ticks.map(t => t / scale + shift);
    return { ...config, ...samples, times, end: samples.length / scale + shift };
  }
  return null;
}

async function findMoov(file) {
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

const name = (view, at) => String.fromCharCode(view.getUint8(at), view.getUint8(at + 1), view.getUint8(at + 2), view.getUint8(at + 3));

function* boxes(view, wanted, at = 0) {
  while (at + 8 <= view.byteLength) {
    const size = view.getUint32(at) || view.byteLength - at;
    if (size < 8 || at + size > view.byteLength) return;
    if (!wanted || name(view, at + 4) === wanted) yield new DataView(view.buffer, view.byteOffset + at + 8, size - 8);
    at += size;
  }
}

const first = (view, wanted, at) => view ? boxes(view, wanted, at).next().value ?? null : null;

// The AudioSpecificConfig in the 'mp4a' entry's esds: the object type, the rate's index and the channels.
function aacConfig(stsd) {
  const entry = first(stsd, 'mp4a', 8);
  if (!entry) return null;
  // The entry's own fields are 28 bytes, more in QuickTime's versions 1 and 2, where esds may be inside a 'wave'.
  const from = 28 + [0, 16, 36][entry.getUint16(8)];
  const esds = first(entry, 'esds', from) ?? first(first(entry, 'wave', from), 'esds');
  if (!esds) return null;
  let at = 4;
  const descriptor = () => {
    const tag = esds.getUint8(at++);
    let size = 0, b;
    do size = size << 7 | (b = esds.getUint8(at++)) & 0x7F; while (b & 0x80);
    return { tag, size };
  };
  while (at < esds.byteLength) {
    const { tag, size } = descriptor();
    if (tag === 3) {
      const flags = esds.getUint8(at + 2);
      at += 3 + (flags & 0x80 ? 2 : 0) + (flags & 0x20 ? 2 : 0);
      if (flags & 0x40) at += 1 + esds.getUint8(at);
    } else if (tag === 4) {
      if (esds.getUint8(at) !== 0x40) return null;   // MP3 or another codec in an mp4a entry
      at += 13;
    } else if (tag === 5) {
      const bits = esds.getUint16(at), frequency = bits >> 7 & 15, channels = bits >> 3 & 15;
      let type = bits >> 11;
      if (type === 5 || type === 29) type = 2;   // HE-AAC: its core is AAC-LC, and a decoder finds the rest
      return type >= 1 && type <= 4 && frequency < 13 && channels >= 1 && channels <= 7 ? { type, frequency, channels } : null;
    } else at += size;
  }
  return null;
}

function sampleTable(table) {
  const stsz = first(table, 'stsz'), stts = first(table, 'stts'), stsc = first(table, 'stsc');
  const stco = first(table, 'stco'), co64 = first(table, 'co64'), chunks = stco ?? co64;
  if (!stsz || !stts || !stsc || !chunks) return null;
  const count = stsz.getUint32(8), same = stsz.getUint32(4);
  const sizes = Array.from({ length: count }, (_, i) => same || stsz.getUint32(12 + 4 * i));

  const ticks = [];
  let length = 0;
  for (let i = 0; i < stts.getUint32(4); i++)
    for (let n = stts.getUint32(8 + 8 * i), step = stts.getUint32(12 + 8 * i); n > 0; n--, length += step) ticks.push(length);

  const offsets = [], runs = stsc.getUint32(4);
  for (let chunk = 1, run = 0; chunk <= chunks.getUint32(4) && offsets.length < count; chunk++) {
    while (run + 1 < runs && stsc.getUint32(8 + 12 * (run + 1)) <= chunk) run++;
    let at = stco ? stco.getUint32(4 + 4 * chunk) : Number(co64.getBigUint64(8 * chunk));
    for (let n = stsc.getUint32(12 + 12 * run); n > 0 && offsets.length < count; n--) {
      offsets.push(at);
      at += sizes[offsets.length - 1];
    }
  }
  return ticks.length === count && offsets.length === count ? { sizes, ticks, offsets, length } : null;
}

// Seconds from the track's own time to the film's: a silence before it, less what is cut from its start (the encoder's).
function editShift(edts, scale, moov) {
  const elst = first(edts, 'elst'), mvhd = first(moov, 'mvhd');
  if (!elst || !mvhd) return 0;
  const long = elst.getUint8(0) === 1, film = mvhd.getUint32(mvhd.getUint8(0) === 1 ? 20 : 12);
  let wait = 0;
  for (let i = 0, at = 8; i < elst.getUint32(4); i++, at += long ? 20 : 12) {
    const lasts = long ? Number(elst.getBigUint64(at)) : elst.getUint32(at);
    const from = long ? Number(elst.getBigInt64(at + 8)) : elst.getInt32(at + 4);
    if (from >= 0) return wait - from / scale;
    wait += lasts / film;
  }
  return wait;
}
