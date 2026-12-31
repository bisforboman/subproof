// The page: reads the file, asks .NET (Api.cs) to check it and shows the problems. Text from the file only ever goes
// in as text, never as HTML.
import { example } from './example.js';
import { decode, encode } from './encoding.js';
import { player, withoutTags } from './player.js';
import { findCuts, parseCuts, writeCuts } from './cuts.js';
import { picture } from './mp4.js';
import { script } from './script.js';
import { readSound } from './sound.js';
import { stills } from './stills.js';
import { timeline } from './timeline.js';

const $ = id => document.getElementById(id);
const WORDS = ['name', 'source'];
const FIELDS = [...WORDS, 'maxCharactersPerSecond', 'maxLineLength', 'maxLines', 'minSeconds', 'maxSeconds', 'minGapFrames', 'cutLimit', 'cutUnit', 'frameRate'];
const EXAMPLE = 'The example';
const KEPT = 'subproof.limits', STYLE = 'subproof.style';
const style = () => document.documentElement.dataset.style, plain = () => style() === 'plain';

// A value just past its limit must not be rounded back onto it: up when it is over, down when it is under.
const over = (value, digits) => String(Math.ceil(value * 10 ** digits - 1e-6) / 10 ** digits);
const under = (value, digits) => String(Math.floor(value * 10 ** digits + 1e-6) / 10 ** digits);
const count = (n, word) => `${n} ${word}${Number(n) === 1 ? '' : 's'}`;

// How far from a cut: in frames, which is how it is mended, and in seconds too where the limit is.
const fromCut = p => count(Math.round(p.value / frame() * 10) / 10, 'frame') + ($('cutUnit').value === 'seconds' ? ` (${under(p.value, 2)} s)` : '');

const KINDS = {
  unreadable: ['Can\'t be read', p => `Not checked: no times that can be read on line ${p.line}, such as ${result.times}`],
  oddTimes: ['Odd times', () => 'Times not written as 00:00:00,000: some players may not read them'],
  noBlankLine: ['No blank line', () => 'No blank line before it: some players may show its number and times as text'],
  noText: ['No text', () => 'No text'],
  endsBeforeItStarts: ['Ends before it starts', () => 'Ends when it starts, or before'],
  tooFast: ['Too fast', (p, fix) => `Too fast: ${over(p.value, 1)} characters per second, at most ${p.limit}${fix || p.excess == null ? '' : `. Cut ${count(p.excess, 'character')}, or make room for it to stay longer`}`],
  tooShort: ['Too short', p => `Too short: ${under(p.value, 3)} s on screen, at least ${under(p.limit, 3)}`],
  tooLong: ['Too long', p => `Too long: ${over(p.value, 2)} s on screen, at most ${p.limit}`],
  lineTooLong: ['Long lines', p => `Long line: ${p.value} characters, at most ${p.limit}`],
  tooManyLines: ['Too many lines', p => `Too many lines: ${p.value}, at most ${p.limit}`],
  overlap: ['Overlaps', p => `Overlaps subtitle ${p.next + 1} by ${over(p.value, 3)} s`],
  gapTooSmall: ['Small gaps', p => `Too close to subtitle ${p.next + 1}: ${count(under(p.value, 1), 'frame')} between, at least ${p.limit}`],
  hangsOverCut: ['Over a cut', p => `Hangs over a cut by ${fromCut(p)}`],
  afterTheEnd: ['After the end', (p, fix, s) => s.start >= p.limit ? `Not shown: the video ends before it, at ${clock(p.limit)}` : `Still on screen when the video ends, ${over(p.value - p.limit, 3)} s too long`],
  startsBeforeCut: ['Before a cut', p => `Starts ${fromCut(p)} before a cut`],
  startsAfterCut: ['After a cut', p => `Starts ${fromCut(p)} after a cut`],
  endsBeforeCut: ['Ends before a cut', p => `Ends ${fromCut(p)} before a cut`],
};

const api = (async () => {
  const { dotnet } = await import('./_framework/dotnet.js');
  const { getAssemblyExports, getConfig, runMain } = await dotnet.create();
  const exports = await getAssemblyExports(getConfig().mainAssemblyName);
  await runMain();
  return exports.Subproof.App.Api;
})();
api.catch(() => fail('The checker couldn\'t be loaded. Reload the page to try again.'));

let file = null;   // { name, text, encoding, note, saved (the text as opened or last downloaded), original, past: [{ text, typed, selected }] }
let selected = null;   // the place of the subtitle in the editor
let result = null;
let only = null;   // the one kind shown, or null for all
const video = player({
  video: $('video'),
  changed(name, problem) {
    if (name) {
      early = false;
      line.draw();
    } else {
      film = rate = pictureEnd = null;
      pictures.close();
    }
    $('video-name').textContent = name ?? '';
    $('video-error').textContent = problem ?? '';
    if (result) {
      show();
      check();   // to its end, or no longer to it
    } else arrange();
    if (name && !plain() && selected !== null) showSubtitle(selected);
  },
});
const pictures = stills(() => {
  line.draw();
  list.draw();
});
const line = timeline({
  canvas: $('timeline'),
  video: $('video'),
  data: () => ({ style: style(), film: !!video.name(), subtitles: result?.subtitles, bad: wrong, cuts, peaks, selected, frame: frame(), gap: Number($('minGapFrames').value) * frame() }),
  select: pickSubtitle,
  moved: () => follow(),
  stills: pictures,
  retime: (place, times) => edit(place, times, `Subtitle ${place + 1} is now ${clock(times.start)} to ${clock(times.end)}.`),
});
const list = script({
  list: $('script'),
  item: problemItem,
  pick(place) {
    pickSubtitle(place);
    showSubtitle(place);
  },
  picture: time => video.name() ? pictures.at(time) : null,
});
let wrong = new Map();   // the places with a problem, and the first one's name
let cuts = [];      // seconds
let early = false;  // whether they were loaded before a video that plays: they are for the one that comes
let rate = null;    // the video's frames a second, from its tables or from the search for its cuts; undefined while they are read
let pictureEnd = null; // when the video's picture ends, in seconds, if its tables say
let peaks = null;   // the waveform (sound.js)
let finding = null; // the search for the cuts going on
let sound = null;   // the reading of the sound: an AbortController
let film = null;    // the video's file
let fresh = false;  // whether nothing is gone to yet in the file opened: its first problem is, by whichever check finds one
let turn = 0;      // the newest check: an older one that finishes later is dropped

// When the video ends, in seconds, or -1. The browser's length is the sound's where that is longer than the picture.
function ending() {
  const length = video.name() ? $('video').duration : NaN;
  return Number.isFinite(length) && length > 0 ? Math.min(length, pictureEnd ?? length) : -1;
}

const frame = () => 1 / (rate || Number($('frameRate').value) || 25);   // seconds

function fail(message) {
  result = null;
  wrong = new Map();
  pickSubtitle(null);
  arrange();
  line.draw();
  video.subtitles([]);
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

// A new element each time, so that the styles which show it only for a moment show it again.
const say = words => $('edit-note').replaceChildren(...words ? [element('span', words)] : []);

async function check() {
  if (!file || !$('form').checkValidity()) return;
  const mine = ++turn;
  $('status').className = '';
  $('status').textContent = 'Checking…';
  let answer;
  try {
    const rules = await readRules();
    if (mine !== turn) return;
    if (!rules) return fail('Not checked: the rules need a correction.');
    answer = JSON.parse((await api).Check(file.text, inForce(rules), cuts, ending()));
  } catch {
    if (mine === turn) fail('The check failed. Reload the page to try again.');
    return;
  }
  if (mine !== turn) return;
  if (answer.error) return fail(`${file.name} isn't an SRT or WebVTT file this page can read. ${answer.error}`);
  if (!answer.subtitles.length) return fail(`${file.name} has no subtitles in it.`);
  $('status').textContent = '';
  result = answer;
  wrong = new Map(result.problems.toReversed().map(p => [p.index, KINDS[kindOf(p)][0]]));
  video.subtitles(result.subtitles);
  if (only && !all().some(({ p }) => kindOf(p) === only)) only = null;
  show();
  if (fresh && !plain() && selected === null && $('video').paused) step(1);
}

// The video's own frame rate, once known, rather than the one in the rules.
const inForce = rules => rate ? JSON.stringify({ ...JSON.parse(rules), frameRate: rate }) : rules;

const kindOf = problem => problem.kind[0].toLowerCase() + problem.kind.slice(1);

// Every problem with its fix, if it has one, and what couldn't be read, in the file's order.
const all = () => [
  ...result.unreadable.map(u => ({ p: { ...u, kind: 'unreadable' }, at: u.before - 0.5 })),
  ...result.problems.map((p, i) => ({ p, fix: result.fixes[i], at: p.index })),
].sort((a, b) => a.at - b.at);

function show() {
  arrange();
  line.draw();
  const { subtitles, fixes } = result, problems = all(), fixable = fixes.filter(Boolean).length;
  $('result').hidden = false;
  $('summary').className = problems.length ? '' : 'good';
  $('summary').textContent = problems.length ? count(problems.length, 'problem') : 'No problems found';
  $('file-line').replaceChildren(element('b', file.name), element('span', `, ${count(subtitles.length, 'subtitle')}. Rules: ${$('rules-name').textContent}. ${cuts.length ? `${count(cuts.length, 'cut')}. ` : ''}${rate ? `${+rate.toFixed(3)} frames per second, from the video. ` : rate === null && video.name() ? `${$('frameRate').value} frames per second, from the rules: the video's isn't known until its cuts are found. ` : ''}`), element(file.name === EXAMPLE ? 'span' : 'em', file.note));

  $('fix-all').hidden = !fixable;
  $('fix-all').textContent = fixable === problems.length ? `Fix all (${fixable})` : `Fix ${fixable} of ${problems.length}`;
  $('fix-all').dataset.count = fixable;
  $('undo').disabled = $('editor-undo').disabled = !file.past.length;
  $('download').disabled = file.text === file.original;
  showEditor();

  const totals = new Map();
  for (const { p } of problems) totals.set(kindOf(p), (totals.get(kindOf(p)) ?? 0) + 1);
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

  const items = problems.map(({ p, fix }) => ({ p, fix, kind: kindOf(p) }));
  $('problems').replaceChildren(...items.filter(({ kind }) => !only || kind === only).map(problemItem));
  if (style() === 'proof') list.show({ subtitles, problems: items, cuts, selected });
  showPlace();
}

function problemItem({ p, fix }) {
  const { subtitles } = result;
  const li = document.createElement('li');
  if (kindOf(p) === 'unreadable') {
    li.dataset.line = p.line;
    li.classList.toggle('shown', unread === p.line);
    li.append(element('span', `Line ${p.line}`), problem(p), element('p', p.text));
    return li;
  }
  const s = subtitles[p.index], when = document.createElement('button');
  li.dataset.place = p.index;
  li.classList.toggle('shown', p.index === selected);
  when.type = 'button';
  when.append(element('time', `${p.index + 1} · ${clock(s.start)}`));
  when.setAttribute('aria-label', video.name() ? `Show subtitle ${p.index + 1} in the video, at ${clock(s.start)}` : `Edit subtitle ${p.index + 1}, at ${clock(s.start)}`);
  when.onclick = () => {
    pickSubtitle(p.index);
    showSubtitle(p.index, p);
  };
  li.append(when, problem(p, fix), element('p', s.text || '(no text)'));
  if (fix) {
    // Two are about how the file is written; the subtitle stays as it is.
    const rewrite = {
      oddTimes: { words: `Fix: write ${clock(s.start)} --> ${clock(s.end)}`.replaceAll('.', ','), make: (net, text) => net.WriteTimes(text, p.index) },
      noBlankLine: { words: 'Fix: add the blank line', make: (net, text) => net.AddBlankLine(text, p.index) },
    }[kindOf(p)];
    const b = element('button', rewrite ? rewrite.words : fix.text !== s.text ? 'Fix: break the lines again' : fix.start !== s.start ? `Fix: start at ${clock(fix.start)}` : `Fix: end at ${clock(fix.end)}`);
    b.type = 'button';
    b.className = 'aside fix';
    b.title = 'Fix';
    b.onclick = () => {
      const fixed = `Subtitle ${p.index + 1} fixed.`;
      if (!rewrite) edit(p.index, fix, fixed);
      else if (!rearranging) change(rewrite.make, fixed);
      $('summary').focus({ preventScroll: true });   // the button goes with its problem
    };
    li.append(b);
  }
  if (p.cut != null) {
    const no = element('button', 'Not a cut');
    no.type = 'button';
    no.className = 'aside';
    no.onclick = () => setCuts(cuts.filter(c => c !== p.cut));
    li.append(no);
  }
  return li;
}

// What is wrong, in full, and in a word or two with its number for the styles that show it on the picture.
function problem(p, fix) {
  const e = element('strong', KINDS[kindOf(p)][1](p, fix, result.subtitles[p.index])), kind = kindOf(p);
  const number = { tooFast: () => over(p.value, 1), tooShort: () => `${under(p.value, 2)} s`, tooLong: () => `${over(p.value, 1)} s`, lineTooLong: () => p.value, tooManyLines: () => p.value }[kind]?.();
  e.dataset.short = ({ lineTooLong: 'Long line', gapTooSmall: 'Small gap' }[kind] ?? KINDS[kind][0]) + (number === undefined ? '' : ` ${number}`);
  return e;
}

// Where a problem is seen: an overlap where the second subtitle comes in, one hanging over a cut after the cut.
let aimed = null;   // the place last gone to, and the moment
function showSubtitle(place, p = result.problems.find(p => p.index === place)) {
  const { subtitles } = result, s = subtitles[place], kind = p && kindOf(p);
  const start = kind === 'overlap' ? subtitles[p.next].start : kind === 'hangsOverCut' ? p.cut : s.start;
  const end = kind === 'overlap' ? Math.min(s.end, subtitles[p.next].end) : s.end;
  aimed = { place, start };
  if (video.name()) video.show({ start, end });
  else if (!plain()) line.seek(start + Math.max(0, Math.min(0.05, (end - start) / 2)));
}

// Editing. The file's text is what is edited, so that all that isn't changed stays as it was; changes are made one after
// another, since each needs the text the one before it left.
let editing = Promise.resolve();

function change(make, what, then) {
  const mine = file;
  editing = editing.then(async () => {
    if (mine !== file || !result) return;
    const text = await make(await api, file.text), last = file.past.at(-1), typed = what?.typing;
    if (text === file.text) return;
    // Typing in one subtitle is undone as one change.
    if (typed === undefined || last?.typed !== typed) file.past.push({ text: file.text, typed, selected });
    file.text = text;
    then?.();
    say(typeof what === 'string' ? what : '');
    await check();
  }).catch(() => { say('That change couldn\'t be made.'); });
  return editing;
}

// `changes`: any of { start, end, text }; the rest is as the subtitle is when its turn comes.
function edit(place, changes, what) {
  if (rearranging) return editing;   // the place may be another's in a moment
  return change((net, text) => {
    const s = { ...result.subtitles[place], ...changes };
    return net.Edit(text, place, s.start, s.end, s.text);
  }, what);
}

// Adding, splitting, merging and deleting move the subtitles after them to other places, so until one is done nothing
// else is taken: a second press would be about another subtitle than the one it was meant for.
let rearranging = false;

async function rearrange(make, what) {
  if (rearranging || !result) return false;
  keepWords();
  rearranging = true;
  $('editor').inert = $('problems').inert = true;
  let place = null;
  try {
    await change(async (net, text) => {
      const answer = JSON.parse(await make(net, text, inForce(await readRules())));
      if (answer.error) {
        say($('editor-title').textContent = answer.error);
        return text;
      }
      place = answer.place;
      return answer.text;
    }, what, () => { selected = place; });
  } finally {
    rearranging = false;
    $('editor').inert = $('problems').inert = false;
  }
  return place !== null;
}

const playhead = () => video.name() ? $('video').currentTime : -1;

async function add(at) {
  if (await rearrange((net, text, rules) => net.Add(text, rules, at()), 'Added. Write its text.')) $('words').focus();
}
$('add-here').onclick = () => add(playhead);
$('add-after').onclick = () => {
  const place = selected;
  add(() => result.subtitles[place].end);
};
$('split').onclick = async () => {
  const place = selected, words = $('words'), caret = words.dataset.used === String(place) ? words.selectionStart : -1;
  if (await rearrange((net, text, rules) => net.Split(text, place, rules, cuts, caret, playhead()), `Subtitle ${place + 1} is now two.`)) $('split').focus();
};
$('merge').onclick = async () => {
  const place = selected;
  if (await rearrange((net, text, rules) => net.Merge(text, place, rules), `Subtitles ${place + 1} and ${place + 2} are now one.`)) $('merge').focus();
};
$('delete').onclick = async () => {
  const place = selected;
  if (await rearrange((net, text) => net.Remove(text, place), `Subtitle ${place + 1} deleted.`)) $('delete').focus();
};

function pickSubtitle(place) {
  if (place !== selected) keepWords();
  selected = place;
  unread = null;
  if (place !== null) {
    spot = place;
    fresh = false;
  }
  for (const li of $('problems').children) li.classList.toggle('shown', place !== null && Number(li.dataset.place) === place);
  if (style() === 'proof') list.select(place, true);
  showPlace();
  showEditor();
  line.draw();
}

function showEditor() {
  const s = result?.subtitles[selected];
  $('editor').hidden = $('play-this').disabled = !s;
  showTrack();
  if (!s) return;
  $('editor-title').textContent = `Subtitle ${selected + 1}`;
  $('start-time').textContent = clock(s.start);
  $('end-time').textContent = clock(s.end);
  $('merge').disabled = selected === result.subtitles.length - 1;
  $('delete').disabled = result.subtitles.length === 1;
  const visible = [...withoutTags(s.text).split('\n').map(l => l.trim()).join('')].length;
  $('figures').textContent = s.end > s.start ? `${(s.end - s.start).toFixed(2)} s, ${(visible / (s.end - s.start)).toFixed(1)} characters/s` : '';
  if (document.activeElement !== $('words') || $('words').dataset.place !== String(selected)) $('words').value = s.text;
  $('words').dataset.place = selected;
}
// Where the text is split: where the cursor was put, if it was.
$('words').onfocus = () => { $('words').dataset.used = $('words').dataset.place; };

// What is scrolled to, a button reached with Tab too, stops clear of the video above and the editor below.
const covered = new ResizeObserver(() => {
  document.documentElement.style.scrollPadding = `${$('player').offsetHeight + 8}px 0 ${$('editor').offsetHeight + 8}px`;
});
covered.observe($('player'));
covered.observe($('editor'));

// Typing is kept shortly after it stops, or at once when something else is done.
let typing = null;
function keepWords() {
  if (typing === null) return;
  clearTimeout(typing);
  typing = null;
  const place = Number($('words').dataset.place);
  edit(place, { text: $('words').value }, { typing: place });
}
$('words').oninput = () => {
  clearTimeout(typing);
  typing = setTimeout(keepWords, 400);
};
$('words').onblur = keepWords;
$('editor-close').onclick = () => pickSubtitle(null);
for (const b of document.querySelectorAll('[data-edge]')) {
  b.onclick = () => {
    keepWords();
    const place = selected, side = b.dataset.edge, by = Number(b.dataset.frames) * frame();
    change((net, text) => {
      const s = { ...result.subtitles[place] }, to = Math.max(0, s[side] + by);
      if (side === 'start' ? to >= s.end && s.end > s.start : to <= s.start) return text;   // it would end before it starts
      s[side] = to;
      return net.Edit(text, place, s.start, s.end, s.text);
    });
  };
}

$('fix-all').onclick = async () => {
  keepWords();
  await editing;
  if (!result) return;
  const before = all().length;
  await change(async (net, text) => net.FixAll(text, inForce(await readRules()), cuts, ending()));
  if (!result) return;
  const left = all().length;
  say(`${count(before - left, 'problem')} fixed.${left ? ` ${left} left for you to decide.` : ''}`);
  $('summary').focus({ preventScroll: true });
};
$('undo').onclick = $('editor-undo').onclick = async () => {
  keepWords();
  await editing;
  if (rearranging || !file?.past.length) return;
  const last = file.past.pop();
  file.text = last.text;
  if (selected !== null) selected = last.selected;
  say('Undone.');
  $('words').blur();
  await check();
};
$('download').onclick = async () => {
  keepWords();
  await editing;
  const { bytes, missing } = encode(file.text, file.encoding);
  const [, name, type = '.srt'] = file.name === EXAMPLE ? ['', 'example'] : file.name.match(/^(.*?)(\.srt|\.vtt)?$/i);
  download(bytes, `${name}.fixed${type}`, isVtt(file.text) ? 'text/vtt' : 'application/x-subrip');
  file.saved = file.text;
  if (missing.length) say(`Downloaded as UTF-8, since ${file.encoding.name} doesn't have ${missing.join(' ')}`);
};

const unsaved = () => file && file.text !== file.saved;
addEventListener('beforeunload', e => { if (unsaved()) e.preventDefault(); });

// Puts another file in place of the one open, unless its changes would be lost and are wanted.
async function replaceFile(next) {
  keepWords();
  await editing;
  if (unsaved() && !confirm(`Your changes to ${file.name} aren't downloaded. Open ${next.name} without them?`)) return;
  file = { original: next.text, ...next, saved: next.text, past: [] };
  only = null;
  say('');
  pickSubtitle(null);
  spot = -1;
  fresh = true;
  await check();
}

// The styles other than the plain one: the subtitle at the moment shown is the one edited, on the picture, and the
// problems are gone through one at a time.
let spot = -1;        // where in the file the last one gone to is: a place, or between two for what couldn't be read
let unread = null;    // the line of the one shown that couldn't be read

function arrange() {
  const name = video.name(), open = !!(name || result);
  document.body.classList.toggle('open', open);
  document.body.classList.toggle('film', !!name);
  $('player').hidden = plain() ? !name : !open;
  $('video').hidden = $('tools').hidden = $('play').hidden = $('play-this').hidden = !name;
  $('video').controls = plain();
  // With the editor's buttons, or beside Play where that is on the page.
  if (plain()) $('split').before($('play-this'));
  else $('play').after($('play-this'));
}

// The browser's own subtitles, or the editor's on the picture in their place.
function showTrack() {
  $('video').textTracks[0].mode = !plain() && $('video').paused && !$('editor').hidden ? 'hidden' : 'showing';
}

const spots = () => result ? [...new Set(all().filter(({ p }) => !only || kindOf(p) === only).map(({ at }) => at))] : [];

function showPlace() {
  const at = spots(), i = at.indexOf(spot);
  $('place').textContent = !result ? '' : !at.length ? '✓' : i < 0 ? at.length : `${i + 1} / ${at.length}`;
  $('previous').disabled = $('next').disabled = !at.length;
}

function step(by) {
  const at = spots();
  if (!at.length) return;
  fresh = false;
  $('video').pause();
  const to = by > 0 ? at.find(a => a > spot) ?? at[0] : at.findLast(a => a < spot) ?? at.at(-1);
  const seen = () => { if (plain()) document.querySelector('#problems li.shown')?.scrollIntoView({ block: 'nearest' }); };
  if (Number.isInteger(to)) {
    pickSubtitle(to);
    showSubtitle(to, result.problems.find(p => p.index === to && (!only || kindOf(p) === only)));
    seen();
    return;
  }
  pickSubtitle(null);
  spot = to;
  unread = all().find(a => a.at === to).p.line;
  for (const li of document.querySelectorAll('li[data-line]')) {
    li.classList.toggle('shown', Number(li.dataset.line) === unread);
    if (style() === 'proof' && li.classList.contains('shown')) li.scrollIntoView({ block: 'nearest' });
  }
  showPlace();
  seen();
}

function follow() {
  if (plain() || !result || rearranging || !$('video').paused) return;
  const time = line.now(), here = s => s && s.start - 0.02 <= time && time < s.end + 0.02;
  if (here(result.subtitles[selected]) || aimed && aimed.place === selected && Math.abs(aimed.start - time) < 0.1) return;
  const place = result.subtitles.findLastIndex(s => s.start <= time && time < s.end);
  if (place >= 0 || selected !== null) pickSubtitle(place < 0 ? null : place);
}
$('video').addEventListener('seeked', follow);
for (const event of ['play', 'pause']) {
  $('video').addEventListener(event, () => {
    const playing = !$('video').paused;
    if (playing) keepWords();
    document.body.classList.toggle('playing', playing);
    $('play').title = playing ? 'Pause' : 'Play';
    $('play').setAttribute('aria-label', $('play').title);
    follow();
    showTrack();
  });
}
const playOrPause = () => $('video').paused ? $('video').play().catch(() => {}) : $('video').pause();
$('play').onclick = playOrPause;

async function playThis() {
  keepWords();
  await editing;
  const s = result?.subtitles[selected];
  if (s && s.end > s.start && video.name()) video.play(s);
}
$('play-this').onclick = playThis;

// To the middle of a frame, where rounding can't make it the one beside it.
function byFrame(by) {
  $('video').pause();
  const at = Math.max(0, Math.floor(line.now() / frame() + 0.01) + by);
  line.seek(Math.min((at + 0.5) * frame(), $('video').duration || 0));
}
$('previous').onclick = () => step(-1);
$('next').onclick = () => step(1);
addEventListener('keydown', e => {
  if (!result || rearranging || e.ctrlKey || e.metaKey || e.altKey || e.target.closest('input, textarea, select')) return;
  const key = e.key.toLowerCase(), own = e.target.closest('canvas, summary, video');   // they have arrows or space of their own
  if ((key === 'arrowright' || key === 'arrowleft') && !own) step(key === 'arrowright' ? 1 : -1);
  else if (!video.name()) return;
  // In the plain style space scrolls the page until a subtitle is chosen.
  else if (key === ' ' && !own && !e.target.closest('button, a') && !(plain() && selected === null)) playOrPause();
  else if (key === 'r' && selected !== null) { if (!e.repeat) playThis(); }
  else if (key === ',' || key === '.') byFrame(key === '.' ? 1 : -1);
  else return;
  e.preventDefault();
});

// The problem is shown above the text, however many lines that has.
new ResizeObserver(() => document.documentElement.style.setProperty('--words', `${$('words').offsetHeight}px`)).observe($('words'));
addEventListener('click', e => { if (!plain() && !$('rules').contains(e.target)) $('rules').open = false; });

function restyle() {
  only = null;
  list.clear();
  $('rules').open = false;
  arrange();
  line.restyle();
  if (result) show();
  if (!plain() && result && selected === null) {
    follow();
    if (selected === null) step(1);
  }
  showTrack();
}
document.querySelector(`#styles [value=${style()}]`).checked = true;
$('styles').onchange = e => {
  document.documentElement.dataset.style = e.target.value;
  try {
    localStorage.setItem(STYLE, e.target.value);
  } catch { /* not kept */ }
  restyle();
};
restyle();

const isVtt = text => /^WEBVTT(?:[ \t\r\n]|$)/.test(text);

async function open(picked) {
  if (!picked) return;
  if (picked.size > 20e6) return fail(`${picked.name} is too large to be a subtitle file.`);
  let bytes;
  try {
    bytes = new Uint8Array(await picked.arrayBuffer());
  } catch {
    return fail(`${picked.name} couldn't be read.`);
  }
  const { text, encoding } = decode(bytes);
  const next = { name: picked.name, text, encoding, note: encoding.name === 'Windows-1252' ? 'Not UTF-8, so read as Windows-1252: check that letters such as å and é look right.' : '' };
  if (isVtt(text) && encoding.name !== 'UTF-8') {
    next.note = `WebVTT has to be UTF-8, and this file is ${encoding.name}: check that letters such as å and é look right. The download is UTF-8.`;
    next.encoding = { name: 'UTF-8', mark: false };
    next.original = null;   // so that it can be downloaded as it is
  } else if (!isVtt(text) && /\.vtt$/i.test(picked.name)) next.note += ' Checked as SRT: a WebVTT file has to begin with WEBVTT, and players refuse this one.';
  await replaceFile(next);
}

// Files dropped or picked: rules (.json) first, so that subtitles with them are checked under them.
async function take(files) {
  const all = [...files], json = f => /\.json$/i.test(f.name);
  const media = f => /^(video|audio)\//.test(f.type) || /\.(mp4|m4v|mov|webm|mkv|avi|mxf|ts|mp3|m4a|wav)$/i.test(f.name);
  const list = f => /\.shotchanges$/i.test(f.name);
  const rules = all.find(json), picked = all.find(media), shots = all.find(list), subtitles = all.find(f => !json(f) && !media(f) && !list(f));
  if (picked) openVideo(picked);
  if (shots) await openCuts(shots);
  if (rules) await openRules(rules);
  if (subtitles) await open(subtitles);
}

$('file').onchange = () => {
  take($('file').files);
  $('file').value = '';   // so that the same file, edited, can be picked again
};
$('add-video').onclick = () => $('video-file').click();
$('video-file').onchange = () => {
  const [picked] = $('video-file').files;
  if (picked) openVideo(picked);
  $('video-file').value = '';
};
$('remove-video').onclick = () => {
  leaveVideo();
  video.close();
};

// What is known about a video goes with it.
function leaveVideo() {
  finding?.cancel();
  sound?.abort();
  finding = sound = film = peaks = null;
  $('sound-note').textContent = '';
  rate = pictureEnd = null;
  if (!early) setCuts([]);
}

function openVideo(picked) {
  leaveVideo();
  film = picked;
  rate = undefined;
  video.open(picked);
  pictures.open(picked);
  listen(picked);
  measure(picked);
}

async function measure(picked) {
  const read = await picture(picked).catch(() => ({ rate: null, end: null }));
  if (picked !== film) return;   // another video
  pictureEnd = read.end;
  if (rate === undefined) rate = read.rate;   // the search for the cuts may have been first
  line.draw();
  await check();
}

async function listen(picked) {
  const mine = sound = new AbortController();
  $('sound-note').textContent = 'Reading the sound…';
  try {
    const read = await readSound(picked, {
      signal: mine.signal,
      onProgress: done => { $('sound-note').textContent = `Reading the sound… ${Math.floor(done * 100)}%`; },
    });
    if (mine !== sound) return;
    peaks = read.peaks;
    $('sound-note').textContent = '';
    line.draw();
  } catch {
    if (mine === sound) $('sound-note').textContent = 'No waveform: the file has no sound, or none this page can read.';
  }
}

function setCuts(list, note = '') {
  cuts = list;
  $('cuts-note').textContent = note;
  $('save-cuts').hidden = !cuts.length;
  line.draw();
  check();
}

async function openCuts(picked) {
  const list = picked.size < 1e6 ? parseCuts(await picked.text()) : null;
  if (!list) $('video-error').textContent = `${picked.name} isn't a list of cuts: one time a line, in seconds.`;
  else {
    finding?.cancel();
    finding = null;   // so that the search stopped leaves this list alone
    early = !video.name();
    setCuts(list, `${count(list.length, 'cut')} from ${picked.name}.`);
  }
}

$('find-cuts').onclick = async () => {
  const started = performance.now(), found = [], before = cuts;
  let percent = 0;
  const mine = finding = findCuts(film, {
    onRate(perSecond) {
      if (mine === finding) rate = perSecond;
    },
    onCut(cut) {
      found.push(cut);
      if (mine === finding) {
        cuts = found;
        line.draw();
      }
    },
    onProgress(done, expected) {
      if (mine !== finding) return;
      const spent = (performance.now() - started) / 1000, left = expected > done && spent > 5 ? spent / done * (expected - done) : null;
      percent = Math.min(99, Math.floor(done / expected * 100));
      $('cuts-note').textContent = `Finding the cuts… ${percent}%` +
        (left === null ? '' : left < 60 ? ', less than a minute left' : `, about ${Math.ceil(left / 60)} min left`) +
        (left > 600 ? '. A small copy of the video, 640 pixels wide, is several times faster.' : '');
    },
  });
  cuts = [];
  $('find-cuts').hidden = true;
  $('stop-cuts').hidden = false;
  $('cuts-note').textContent = 'Loading the cut finder…';
  try {
    const all = await mine.done;
    if (mine !== finding) return;
    setCuts(all, all.length ? `${count(all.length, 'cut')} found.` : 'No cuts found.');
  } catch (e) {
    if (mine !== finding) return;
    // What was found so far is kept, unless there were more before: a list, or a search that came further.
    const more = found.length > before.length;
    setCuts(more ? found : before, (e.name === 'AbortError' ? `Stopped at ${percent}%.` : `The search failed at ${percent}%. ${e.message}`) +
      (more ? ` ${count(found.length, 'cut')} found up to there.` : before.length ? ` The ${count(before.length, 'cut')} from before ${before.length === 1 ? 'is' : 'are'} kept.` : ''));
  } finally {
    if (mine === finding || finding === null) {
      finding = null;
      $('find-cuts').hidden = false;
      $('stop-cuts').hidden = true;
    }
  }
};
$('stop-cuts').onclick = () => finding?.cancel();
$('save-cuts').onclick = () => download(writeCuts(cuts), `${(film?.name ?? 'cuts').replace(/\.[^.]*$/, '')}.shotchanges`, 'text/plain');
$('closer').onclick = () => line.zoom(-1);
$('wider').onclick = () => line.zoom(1);

function download(content, name, type) {
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([content], { type }));
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 10000);
}

$('example').onclick = () => replaceFile({ name: EXAMPLE, text: example, encoding: { name: 'UTF-8', mark: false }, note: 'Made up, with problems on purpose.' });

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
  take(e.dataTransfer.files);
});

// The rules: the form's fields are the ones in force, kept in this browser. `loaded` is the file they came from, to say
// when they have been changed since; without one they are compared with the starting rules, the fields' own defaults.
const STARTING = Object.fromEntries(FIELDS.map(f => [f, f === 'cutUnit' ? 'seconds' : $(f).defaultValue]));
const fields = () => Object.fromEntries(FIELDS.map(f => [f, $(f).value.trim()]));
function fill(values) {
  for (const f of FIELDS) $(f).value = values[f] ?? '';
  turned = null;
  unitChosen();
}
// Whole frames, or any part of a second.
function unitChosen() {
  $('cutLimit').step = $('cutUnit').value === 'frames' ? '1' : 'any';
  $('cutLimit').min = $('cutUnit').value === 'frames' ? '1' : '0.001';
}
let loaded = null;
let turned = null;   // the limit at a cut last counted the other way, { from, to }

function nameRules() {
  const now = fields(), from = loaded ?? STARTING;
  const changed = FIELDS.some(f => f !== 'name' && f !== 'source' && now[f] !== from[f]);
  $('rules-name').textContent = (now.name || (loaded ? 'unnamed' : 'starting rules')) + (changed ? ', changed' : '');
}

// The fields as a rules file's text (docs/rules.md): an empty field is a check turned off.
function rulesText() {
  const now = fields();
  return JSON.stringify(Object.fromEntries(FIELDS
    .filter(f => f !== 'cutUnit' && (now[f] || !WORDS.includes(f)))
    .map(f => [f !== 'cutLimit' ? f : now.cutUnit === 'frames' ? 'cutFrames' : 'cutSeconds', WORDS.includes(f) ? now[f] : now[f] === '' ? null : Number(now[f])])));
}

// The rules in force as a file's text, or null, saying what is wrong with them.
async function readRules(text = rulesText(), from = '') {
  const answer = JSON.parse((await api).ReadRules(text));
  $('rules-error').textContent = answer.error ? from + answer.error : '';
  if (answer.error) $('rules').open = true;
  return answer.rules;
}

async function rulesChanged() {
  nameRules();
  if (!$('form').checkValidity()) return;
  try {
    localStorage.setItem(KEPT, JSON.stringify({ ...fields(), loaded }));
  } catch { /* not kept */ }
  await check();
}

// 5/6 is shown as 0.83333, not with all its decimals.
const shown = v => v == null ? '' : String(typeof v === 'number' && !Number.isInteger(v) ? Number(v.toPrecision(5)) : v);

async function openRules(picked) {
  if (picked.size > 1e6) {
    $('rules').open = true;
    $('rules-error').textContent = `${picked.name} is too large to be a rules file.`;
    return;
  }
  const rules = await readRules(await picked.text(), `${picked.name} wasn't loaded. `);
  if (!rules) return;
  const values = JSON.parse(rules);
  values.cutLimit = values.cutFrames ?? values.cutSeconds;
  values.cutUnit = values.cutFrames == null ? 'seconds' : 'frames';
  fill(Object.fromEntries(FIELDS.map(f => [f, shown(values[f])])));
  loaded = fields();
  await rulesChanged();
}

try {
  const kept = JSON.parse(localStorage.getItem(KEPT) ?? '{}');
  // Kept before the limit at a cut could be in seconds. 12 frames without a rules file was the start, not a choice.
  for (const old of [kept, kept.loaded]) {
    if (typeof old?.cutFrames === 'string' && !('cutLimit' in old) && (kept.loaded || old.cutFrames !== '12')) Object.assign(old, { cutLimit: old.cutFrames, cutUnit: 'frames' });
  }
  for (const f of FIELDS) if (typeof kept[f] === 'string') $(f).value = kept[f];
  unitChosen();
  if (kept.loaded && FIELDS.every(f => typeof kept.loaded[f] === 'string')) loaded = kept.loaded;
} catch { /* the starting rules, then */ }
nameRules();

$('form').oninput = rulesChanged;
// The limit stays as it is, counted the other way: in whole frames no fewer than the seconds. Changed back at once, it is
// what it was.
$('cutUnit').oninput = () => {
  const now = $('cutLimit').value, frames = $('cutUnit').value === 'frames';
  const to = !now ? '' : turned?.to === now ? turned.from : shown(frames ? Math.max(1, Math.ceil(now / frame() - 1e-3)) : now * frame());
  turned = { from: now, to };
  unitChosen();
  $('cutLimit').value = to;
};   // and then the form's own
$('form').onsubmit = e => e.preventDefault();
$('form').onreset = () => setTimeout(() => {   // after the fields are back
  loaded = turned = null;
  unitChosen();
  rulesChanged();
});
$('load').onclick = () => $('rules-file').click();
$('rules-file').onchange = async () => {
  const [picked] = $('rules-file').files;
  $('rules-file').value = '';
  if (picked) await openRules(picked);
};
$('save').onclick = async () => {
  if (!$('form').reportValidity()) return;
  const text = await readRules();
  if (!text) return;
  download(text, `${$('name').value.trim().replace(/[^\p{L}\p{N}]+/gu, '-').replace(/^-|-$/g, '') || 'subproof'}.rules.json`, 'application/json');
};
