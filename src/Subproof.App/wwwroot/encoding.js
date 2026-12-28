// A subtitle file's bytes as text and back, in the encoding it came in: `encoding` is its name and whether it
// began with a byte order mark. The mark isn't left in the text, since it doesn't come back from .NET.
const UTF8 = 'UTF-8', UTF16LE = 'UTF-16LE', UTF16BE = 'UTF-16BE', WINDOWS = 'Windows-1252';

// SRT files don't say their encoding: UTF-16 has a mark, UTF-8 is recognised by being valid, and what is left is taken
// as Windows-1252, the usual one in western Europe.
export function decode(bytes) {
  const [a, b, c] = bytes;
  const as = (name, mark, fatal = false) => ({ text: new TextDecoder(name, { fatal }).decode(bytes), encoding: { name, mark } });
  if (a === 0xFF && b === 0xFE) return as(UTF16LE, true);
  if (a === 0xFE && b === 0xFF) return as(UTF16BE, true);
  try {
    return as(UTF8, a === 0xEF && b === 0xBB && c === 0xBF, true);
  } catch {
    return as(WINDOWS, false);
  }
}

// Every byte is a character in the browsers' Windows-1252, so the way back is that table turned round.
const windows = new Map([...new TextDecoder(WINDOWS).decode(Uint8Array.from({ length: 256 }, (_, i) => i))].map((c, i) => [c, i]));

// The text's bytes, or as UTF-8 when it has characters the encoding hasn't: `missing`, each once.
export function encode(words, { name, mark }) {
  const text = (mark ? '\uFEFF' : '') + words;
  if (name === UTF16LE || name === UTF16BE) {
    const view = new DataView(new ArrayBuffer(text.length * 2));
    for (let i = 0; i < text.length; i++) view.setUint16(i * 2, text.charCodeAt(i), name === UTF16LE);
    return { bytes: view.buffer, missing: [] };
  }
  const missing = name === WINDOWS ? [...new Set(text)].filter(c => !windows.has(c)) : [];
  if (name !== WINDOWS || missing.length) return { bytes: new TextEncoder().encode(text), missing };
  return { bytes: Uint8Array.from(text, c => windows.get(c)), missing };
}
