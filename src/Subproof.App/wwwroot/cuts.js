// The cuts: found by shotdetector-web's worker (https://github.com/bisforboman/shotdetector-web), loaded from its live
// page when asked for, or read from a list. The video is given to that worker in this browser, never sent.

const FINDER = 'https://bisforboman.github.io/shotdetector-web/worker.js';

/** Finds the cuts in `file`: { done, cancel }, done resolving to them, in seconds. `onRate` gets its frames a second first. */
export function findCuts(file, { onRate, onCut, onProgress }) {
  // A worker must come from the page's own address; elsewhere (a copy run locally) a small one of its own imports it.
  const own = new URL(FINDER).origin === location.origin;
  const url = own ? FINDER : URL.createObjectURL(new Blob([`import ${JSON.stringify(FINDER)};`], { type: 'text/javascript' }));
  const worker = new Worker(url, { type: 'module' });
  const cuts = [];
  let last = 0, stop;

  const done = new Promise((resolve, reject) => {
    const calls = new Map();
    const call = (name, ...args) => new Promise((yes, no) => {
      calls.set(++last, { yes, no });
      worker.postMessage({ type: 'call', id: last, name, args });
    });
    stop = reject;
    worker.onerror = () => reject(new Error('The cut finder couldn\'t be loaded.'));
    worker.onmessage = ({ data }) => {
      if (data.type === 'progress') onProgress(data.done, data.expected);
      else if (data.type === 'shot') {
        // A shot starts at each cut, the first one at the film's start.
        if (data.shot.shot > 1) onCut(cuts[cuts.push(seconds(data.shot.startTimecode)) - 1]);
      } else if (data.type === 'result') calls.get(data.id)?.yes(data.value);
      else if (data.type === 'error') calls.get(data.id)?.no(new Error(data.message));
    };
    (async () => {
      const { frameRate } = JSON.parse(await call('Open', file));
      onRate(frameRate.num / frameRate.den);
      const { shots } = JSON.parse(await call('Detect', '{}'));
      resolve(shots.slice(1).map(s => seconds(s.startTimecode)));
    })().catch(reject);
  }).finally(() => {
    worker.terminate();
    if (!own) URL.revokeObjectURL(url);
  });
  return { done, cancel: () => stop(new DOMException('Stopped', 'AbortError')) };
}

const seconds = time => time.split(':').reduce((total, part) => total * 60 + Number(part), 0);

/** A list of cuts, one a line, in seconds or as 00:00:06.400 (Subtitle Edit's .shotchanges), or null if it isn't one. */
export function parseCuts(text) {
  const lines = text.replace(/^\uFEFF/, '').split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  if (!lines.length || !lines.every(l => /^(\d+:){0,2}\d+([.,]\d+)?$/.test(l))) return null;
  return [...new Set(lines.map(l => seconds(l.replace(',', '.'))))].filter(c => c > 0).sort((a, b) => a - b);
}

export const writeCuts = cuts => cuts.map(c => c.toFixed(3)).join('\n') + '\n';
