// The page: reads the file, asks .NET (Api.cs) to check it and shows the problems. Text from the file only ever goes
// in as text, never as HTML.
import { example } from './example.js';

const $ = id => document.getElementById(id);
const FIELDS = ['maxCharactersPerSecond', 'maxLineLength', 'maxLines', 'minSeconds', 'maxSeconds', 'minGapFrames', 'frameRate'];
const KEPT = 'subproof.limits';

// A value just past its limit must not be rounded back onto it: up when it is over, down when it is under.
const over = (value, digits) => String(Math.ceil(value * 10 ** digits - 1e-6) / 10 ** digits);
const under = (value, digits) => String(Math.floor(value * 10 ** digits + 1e-6) / 10 ** digits);
const count = (n, word) => `${n} ${word}${Number(n) === 1 ? '' : 's'}`;

const KINDS = {
  endsBeforeItStarts: ['Ends before it starts', () => 'Ends when it starts, or before'],
  tooFast: ['Too fast', p => `Too fast: ${over(p.value, 1)} characters per second, at most ${p.limit}`],
  tooShort: ['Too short', p => `Too short: ${under(p.value, 3)} s on screen, at least ${under(p.limit, 3)}`],
  tooLong: ['Too long', p => `Too long: ${over(p.value, 2)} s on screen, at most ${p.limit}`],
  lineTooLong: ['Long lines', p => `Long line: ${p.value} characters, at most ${p.limit}`],
  tooManyLines: ['Too many lines', p => `Too many lines: ${p.value}, at most ${p.limit}`],
  overlap: ['Overlaps', p => `Overlaps subtitle ${p.next + 1} by ${over(p.value, 3)} s`],
  gapTooSmall: ['Small gaps', p => `Too close to subtitle ${p.next + 1}: ${count(under(p.value, 1), 'frame')} between, at least ${p.limit}`],
};

const api = (async () => {
  const { dotnet } = await import('./_framework/dotnet.js');
  const { getAssemblyExports, getConfig, runMain } = await dotnet.create();
  const exports = await getAssemblyExports(getConfig().mainAssemblyName);
  await runMain();
  return exports.Subproof.App.Api;
})();
api.catch(() => fail('The checker couldn\'t be loaded. Reload the page to try again.'));

let file = null;   // { name, text, note }
let result = null;
let only = null;   // the one kind shown, or null for all
let turn = 0;      // the newest check: an older one that finishes later is dropped

function fail(message) {
  $('status').textContent = message;
  $('status').className = 'error';
  $('result').hidden = true;
}

const clock = seconds => {
  const ms = Math.round(seconds * 1000), pad = (n, digits = 2) => String(n).padStart(digits, '0');
  return `${pad(Math.floor(ms / 3600000))}:${pad(Math.floor(ms / 60000) % 60)}:${pad(Math.floor(ms / 1000) % 60)}.${pad(ms % 1000, 3)}`;
};

function element(tag, text) {
  const e = document.createElement(tag);
  e.textContent = text;
  return e;
}

async function check() {
  if (!file || !$('form').checkValidity()) return;
  const mine = ++turn;
  $('status').className = '';
  $('status').textContent = 'Checking…';
  let answer;
  try {
    const limits = Object.fromEntries(FIELDS.map(f => [f, Number($(f).value)]));
    answer = JSON.parse((await api).Check(file.text, JSON.stringify(limits)));
  } catch {
    if (mine === turn) fail('The check failed. Reload the page to try again.');
    return;
  }
  if (mine !== turn) return;
  if (answer.error) return fail(`${file.name} isn't an SRT file this page can read. ${answer.error}`);
  if (!answer.subtitles.length) return fail(`${file.name} has no subtitles in it.`);
  $('status').textContent = '';
  result = answer;
  if (only && !result.problems.some(p => p.kind.toLowerCase() === only.toLowerCase())) only = null;
  show();
}

const kindOf = problem => problem.kind[0].toLowerCase() + problem.kind.slice(1);

function show() {
  const { subtitles, problems } = result;
  $('result').hidden = false;
  $('summary').className = problems.length ? '' : 'good';
  $('summary').textContent = problems.length ? count(problems.length, 'problem') : 'No problems found';
  $('file-line').textContent = `${file.name}, ${count(subtitles.length, 'subtitle')}. ${file.note}`;

  const totals = new Map();
  for (const p of problems) totals.set(kindOf(p), (totals.get(kindOf(p)) ?? 0) + 1);
  const chip = (kind, words) => {
    const b = element('button', words);
    b.type = 'button';
    b.setAttribute('aria-pressed', String(only === kind));
    b.onclick = () => {
      only = kind;
      show();
      [...$('kinds').children].find(c => c.getAttribute('aria-pressed') === 'true')?.focus();
    };
    return b;
  };
  $('kinds').replaceChildren(...totals.size > 1
    ? [chip(null, 'All'), ...Object.keys(KINDS).filter(k => totals.has(k)).map(k => chip(k, `${KINDS[k][0]} (${totals.get(k)})`))]
    : []);

  $('problems').replaceChildren(...problems.filter(p => !only || kindOf(p) === only).map(p => {
    const li = document.createElement('li'), s = subtitles[p.index];
    li.append(element('time', `${p.index + 1} · ${clock(s.start)}`), element('strong', KINDS[kindOf(p)][1](p)), element('p', s.text || '(no text)'));
    return li;
  }));
}

// SRT files don't say their encoding: UTF-16 has a mark, UTF-8 is recognised by being valid, and what is left is taken
// as Windows-1252, the usual one in western Europe.
function decode(bytes) {
  const [a, b] = bytes;
  if (a === 0xFF && b === 0xFE) return { text: new TextDecoder('utf-16le').decode(bytes), note: '' };
  if (a === 0xFE && b === 0xFF) return { text: new TextDecoder('utf-16be').decode(bytes), note: '' };
  try {
    return { text: new TextDecoder('utf-8', { fatal: true }).decode(bytes), note: '' };
  } catch {
    return { text: new TextDecoder('windows-1252').decode(bytes), note: 'Not UTF-8, so read as Windows-1252: check that letters such as å and é look right.' };
  }
}

async function open(picked) {
  if (!picked) return;
  if (picked.size > 20e6) return fail(`${picked.name} is too large to be a subtitle file.`);
  let bytes;
  try {
    bytes = new Uint8Array(await picked.arrayBuffer());
  } catch {
    return fail(`${picked.name} couldn't be read.`);
  }
  file = { name: picked.name, ...decode(bytes) };
  only = null;
  await check();
}

$('file').onchange = () => {
  open($('file').files[0]);
  $('file').value = '';   // so that the same file, edited, can be picked again
};
$('example').onclick = () => {
  file = { name: 'The example', text: example, note: 'Made up, with problems on purpose.' };
  only = null;
  check();
};

let depth = 0;
const files = e => e.dataTransfer?.types.includes('Files');
addEventListener('dragenter', e => { if (files(e)) { depth++; document.body.classList.add('dragging'); } });
addEventListener('dragleave', e => { if (files(e) && --depth <= 0) { depth = 0; document.body.classList.remove('dragging'); } });
addEventListener('dragover', e => { if (files(e)) e.preventDefault(); });
addEventListener('drop', e => {
  if (!files(e)) return;
  e.preventDefault();
  depth = 0;
  document.body.classList.remove('dragging');
  open(e.dataTransfer.files[0]);
});

// The limits are kept in this browser. Storage may be off; the page works without it.
try {
  const kept = JSON.parse(localStorage.getItem(KEPT) ?? '{}');
  for (const f of FIELDS) if (typeof kept[f] === 'string') $(f).value = kept[f];
} catch { /* the starting limits, then */ }
const changed = () => {
  if (!$('form').checkValidity()) return;
  try {
    localStorage.setItem(KEPT, JSON.stringify(Object.fromEntries(FIELDS.map(f => [f, $(f).value]))));
  } catch { /* not kept */ }
  check();
};
$('form').oninput = changed;
$('form').onsubmit = e => e.preventDefault();
$('form').onreset = () => setTimeout(changed);   // after the fields are back
