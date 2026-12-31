// The published page in Chromium, served under a path as on GitHub Pages: node check.cjs <wwwroot> [screenshots' folder]
// Needs ffmpeg on the PATH, for a made-up video. CHROME names the browser's executable; without it, the installed Google Chrome is used.
const assert = require('node:assert/strict');
const { createServer } = require('node:http');
const { readFile } = require('node:fs/promises');
const { execFileSync } = require('node:child_process');
const { mkdtemp, rm } = require('node:fs/promises');
const { tmpdir } = require('node:os');
const path = require('node:path');
const { chromium } = require('playwright-core');

const [root, shots] = process.argv.slice(2).map(p => path.resolve(p));
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.wasm': 'application/wasm', '.json': 'application/json', '.woff2': 'font/woff2' };

const server = createServer(async (request, response) => {
  const name = decodeURIComponent(new URL(request.url, 'http://x').pathname).replace(/^\/subproof\//, '') || 'index.html';
  const file = path.join(root, name);
  try {
    if (!file.startsWith(root + path.sep)) throw new Error('outside');
    const body = await readFile(file);
    response.writeHead(200, { 'content-type': TYPES[path.extname(file)] ?? 'application/octet-stream' }).end(body);
  } catch {
    response.writeHead(404).end();
  }
});

const srt = text => Buffer.from(`1\n00:00:01,000 --> 00:00:03,000\n${text}\n`);

(async () => {
  await new Promise(done => server.listen(0, '127.0.0.1', done));
  const folder = await mkdtemp(path.join(tmpdir(), 'subproof-'));
  const film = path.join(folder, 'film.mp4'), wav = path.join(folder, 'sound.wav');
  execFileSync('ffmpeg', ['-v', 'error', '-f', 'lavfi', '-i', 'color=0x7a2030:s=320x180:r=25:d=6.4', '-f', 'lavfi', '-i', 'color=0x204a7a:s=320x180:r=25:d=26.96', '-f', 'lavfi', '-i', 'color=0x2f6a3a:s=320x180:r=25:d=6.64',
    // A tone from the first to the third second of every four; cuts at 6.4 and 33.36 s.
    '-f', 'lavfi', '-i', 'sine=f=440:d=40', '-filter_complex', "[0][1][2]concat=n=3[v];[3]volume='between(mod(t,4),1,3)':eval=frame,asplit[a][b]",
    '-map', '[v]', '-map', '[a]', '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '25', '-pix_fmt', 'yuv420p', '-c:a', 'aac', film, '-map', '[b]', wav]);
  // Films of other rates, and with none to tell: 23.976 also with times in milliseconds.
  const made = (file, ...args) => {
    execFileSync('ffmpeg', ['-v', 'error', '-f', 'lavfi', '-i', 'color=0x7a2030:s=64x64:r=24000/1001:d=4', ...args, '-pix_fmt', 'yuv420p', path.join(folder, file)]);
    return path.join(folder, file);
  };
  const h264 = ['-c:v', 'libx264', '-preset', 'ultrafast'];
  const rates = [
    [film, 25, 40],
    [made('ntsc.mp4', ...h264), 23.976, 4],
    [made('milliseconds.mov', ...h264, '-video_track_timescale', '1000'), 23.976, 4],
    [made('24.mp4', '-r', '24', ...h264), 24, 4],
    [made('odd.mp4', '-r', '12.5', ...h264), 12.5, 4.16],
    [made('varying.mp4', '-vf', "select='not(mod(n,3))+gt(n,48)'", '-fps_mode', 'vfr', ...h264), null, 4],
    [made('fragments.mp4', ...h264, '-movflags', 'frag_keyframe+empty_moov'), null, null],
    [made('film.webm', '-c:v', 'libvpx'), null, null],
    // Sound a second longer than the picture, which waits half a second.
    [made('longer.mp4', '-itsoffset', '0.52', '-f', 'lavfi', '-i', 'color=0x204a7a:s=64x64:r=25:d=3.48', '-f', 'lavfi', '-i', 'sine=d=5', '-map', '1:v', '-map', '2:a', '-fps_mode', 'passthrough', ...h264, '-c:a', 'aac'), 25, 4],
    [wav, null, null],
  ];
  const url = `http://127.0.0.1:${server.address().port}/subproof/`;
  const browser = await chromium.launch(process.env.CHROME ? { executablePath: process.env.CHROME } : { channel: 'chrome' });
  try {
    for (const [width, colorScheme] of [[1100, 'light'], [390, 'dark']]) {
      const page = await browser.newPage({ viewport: { width, height: 800 }, colorScheme });
      const errors = [];
      page.on('pageerror', e => errors.push(e.message));
      page.on('response', r => { if (r.status() >= 400) errors.push(`${r.status()} ${r.url()}`); });
      page.on('request', r => { if (!r.url().startsWith(url) && !r.url().startsWith('https://bisforboman.github.io/shotdetector-web/') && !/^(data|blob):/.test(r.url())) errors.push(`left the page: ${r.url()}`); });
      const summary = page.locator('#summary'), problems = page.locator('#problems strong');
      const pick = async (name, buffer) => page.setInputFiles('#file', { name, mimeType: 'application/x-subrip', buffer });

      await page.goto(url);
      await page.click('#example');
      await summary.filter({ hasText: '5 problems' }).waitFor();
      assert.deepEqual(await problems.allTextContents(), [
        'Overlaps subtitle 4 by 0.4 s',
        'Too fast: 36.9 characters per second, at most 17',
        'Long line: 45 characters, at most 42',
        'Too short: 0.52 s on screen, at least 0.833',
        'Too close to subtitle 10: 1 frame between, at least 2',
      ]);
      assert.equal(await page.locator('#problems time').first().textContent(), '3 · 00:00:07.200');
      if (shots) await page.screenshot({ path: path.join(shots, `page-${width}.png`), fullPage: true });
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true, 'the page scrolls sideways');

      await page.getByRole('button', { name: 'Too fast (1)' }).click();
      assert.equal(await problems.count(), 1);

      // A rule changed is checked at once, and kept for the next visit.
      await page.click('summary');
      await page.fill('#maxCharactersPerSecond', '40');
      await summary.filter({ hasText: '4 problems' }).waitFor();
      await page.reload();
      assert.equal(await page.inputValue('#maxCharactersPerSecond'), '40');
      assert.equal(await page.textContent('#rules-name'), 'starting rules, changed');
      await page.click('summary');
      await page.getByRole('button', { name: 'Back to the starting rules' }).click();
      await page.waitForFunction(() => document.getElementById('maxCharactersPerSecond').value === '17');

      // A rules file: loaded, named, kept, changed, saved and refused.
      const load = (name, text) => page.setInputFiles('#rules-file', { name, mimeType: 'application/json', buffer: Buffer.from(text) });
      await page.click('#example');
      await summary.filter({ hasText: '5 problems' }).waitFor();
      await load('client.json', await readFile(path.join(__dirname, '../../docs/rules-example.json'), 'utf8'));
      await page.locator('#rules-name', { hasText: /^Example client$/ }).waitFor();
      await page.locator('#problems strong', { hasText: 'at most 15' }).first().waitFor();
      assert.match(await page.textContent('#file-line'), /Rules: Example client\./);
      if (shots) await page.screenshot({ path: path.join(shots, `rules-${width}.png`), fullPage: true });
      await page.reload();
      assert.equal(await page.textContent('#rules-name'), 'Example client');
      assert.equal(await page.inputValue('#maxSeconds'), '');
      await page.click('summary');
      await page.fill('#maxLines', '');
      assert.equal(await page.textContent('#rules-name'), 'Example client, changed');
      const [saved] = await Promise.all([page.waitForEvent('download'), page.click('#save')]);
      assert.equal(saved.suggestedFilename(), 'Example-client.rules.json');
      const written = JSON.parse(await readFile(await saved.path(), 'utf8'));
      assert.deepEqual([written.name, written.maxLines, written.maxLineLength, written.frameRate], ['Example client', null, 37, 24]);
      await load('typo.json', '{ "maxLineLenght": 30 }');
      await page.locator('#rules-error', { hasText: 'typo.json wasn\'t loaded. "maxLineLenght" isn\'t a rule' }).waitFor();
      assert.equal(await page.inputValue('#maxLineLength'), '37');
      await page.fill('#minSeconds', '9');
      await page.fill('#maxSeconds', '8');
      await page.click('#example');
      await page.locator('#status.error', { hasText: 'the rules need a correction' }).waitFor();
      await page.getByRole('button', { name: 'Back to the starting rules' }).click();
      await page.locator('#rules-name', { hasText: /^starting rules$/ }).waitFor();
      await summary.filter({ hasText: '5 problems' }).waitFor();

      // The limit at a cut, in seconds or in frames; what this browser kept from before it could be either.
      const cut = () => page.evaluate(() => ['cutLimit', 'cutUnit'].map(id => document.getElementById(id).value));
      const reopened = async values => {
        await page.evaluate(v => {
          const now = JSON.parse(localStorage.getItem('subproof.limits')), { cutLimit, cutUnit, ...old } = now;
          localStorage.setItem('subproof.limits', JSON.stringify({ ...old, ...v, loaded: v.loaded ? { ...old, ...v.loaded } : null }));
        }, values);
        await page.reload();
        return [...await cut(), await page.textContent('#rules-name')];
      };
      assert.deepEqual(await cut(), ['0.5', 'seconds']);
      await page.selectOption('#cutUnit', 'frames');
      assert.deepEqual(await cut(), ['13', 'frames']);   // 12.5 at 25 a second
      await page.selectOption('#cutUnit', 'seconds');
      assert.deepEqual(await cut(), ['0.5', 'seconds']);
      await page.selectOption('#cutUnit', 'frames');
      await page.fill('#cutLimit', '12');
      const [inFrames] = await Promise.all([page.waitForEvent('download'), page.click('#save')]);
      const either = JSON.parse(await readFile(await inFrames.path(), 'utf8'));
      assert.deepEqual([either.cutFrames, 'cutSeconds' in either], [12, false]);
      await page.selectOption('#cutUnit', 'seconds');
      assert.deepEqual(await cut(), ['0.48', 'seconds']);
      await load('frames.json', '{ "name": "Frames", "cutFrames": 10 }');
      await page.locator('#rules-name', { hasText: /^Frames$/ }).waitFor();
      assert.deepEqual(await cut(), ['10', 'frames']);
      await page.reload();
      assert.deepEqual(await cut(), ['10', 'frames']);
      await page.click('summary');
      await page.getByRole('button', { name: 'Back to the starting rules' }).click();
      await page.locator('#rules-name', { hasText: /^starting rules$/ }).waitFor();
      assert.deepEqual(await reopened({ cutFrames: '12' }), ['0.5', 'seconds', 'starting rules']);
      assert.deepEqual(await reopened({ cutFrames: '10' }), ['10', 'frames', 'starting rules, changed']);
      assert.deepEqual(await reopened({ name: 'Old', cutFrames: '12', loaded: { name: 'Old', cutFrames: '12' } }), ['12', 'frames', 'Old']);
      await page.click('summary');
      await page.getByRole('button', { name: 'Back to the starting rules' }).click();
      await page.locator('#rules-name', { hasText: /^starting rules$/ }).waitFor();
      assert.deepEqual(await cut(), ['0.5', 'seconds']);
      await page.click('#example');
      await summary.filter({ hasText: '5 problems' }).waitFor();

      // The video: a problem picked is shown in it, with its subtitle; what can't be played is said.
      const jump = async (n, cues) => {
        await page.getByRole('button', { name: `Show subtitle ${n} in the video` }).first().click();
        await page.waitForFunction(want => {
          const v = document.getElementById('video');
          return !v.seeking && JSON.stringify([...v.textTracks[0].activeCues].map(c => c.text)) === want;
        }, JSON.stringify(cues));
      };
      await page.setInputFiles('#video-file', film);
      await page.locator('#video-name', { hasText: 'film.mp4' }).waitFor();
      await jump(5, ['My grandmother kept it under\nthe third step for forty years.']);
      if (shots) await page.locator('#player').screenshot({ path: path.join(shots, `video-${width}.png`) });
      await jump(3, ['Did you bring the key?', 'I thought you had it.']);
      await jump(9, ["<i>That's not the wind.</i>"]);
      if (shots) await page.screenshot({ path: path.join(shots, `player-${width}.png`) });
      assert.equal(await page.locator('#player').evaluate(e => e.getBoundingClientRect().top >= -1), true, 'the video is out of sight');

      // The sound: an MP4's own track and another file whole give the same, loud where the tone is.
      const levels = await (async () => {
        await page.evaluate(() => { const i = document.createElement('input'); i.type = 'file'; i.id = 'probe'; i.multiple = true; document.body.append(i); });
        await page.setInputFiles('#probe', [film, wav]);
        return page.evaluate(async () => {
          const { readSound } = await import('./sound.js');
          const files = [...document.getElementById('probe').files];
          document.getElementById('probe').remove();
          return Promise.all(files.map(async f => {
            const { peaks, whole } = await readSound(f, { signal: new AbortController().signal, onProgress() {} });
            const at = t => Math.max(...peaks.slice(t * 100 - 5, t * 100 + 5)) > 0.02;
            return { whole, seconds: Math.round(peaks.length / 100), loud: [0.5, 1.1, 2, 2.9, 3.1, 5.1, 6.9, 7.1, 37.1, 39.1].map(at) };
          }));
        });
      })();
      const loud = [false, true, true, true, false, true, true, false, true, false];
      assert.deepEqual(levels, [{ whole: false, seconds: 40, loud }, { whole: true, seconds: 40, loud }]);
      await page.waitForFunction(() => document.getElementById('sound-note').textContent === '');

      // The frame rate and the picture's end, from the file's tables.
      await page.evaluate(() => { const i = document.createElement('input'); i.type = 'file'; i.id = 'probe'; i.multiple = true; document.body.append(i); });
      await page.setInputFiles('#probe', rates.map(([f]) => f));
      assert.deepEqual(await page.evaluate(async () => {
        const { picture } = await import('./mp4.js');
        const files = [...document.getElementById('probe').files];
        document.getElementById('probe').remove();
        return Promise.all(files.map(async f => { const { rate, end } = await picture(f); return [rate && +rate.toFixed(3), end && +end.toFixed(2)]; }));
      }), rates.map(([, ...known]) => known));

      // The timeline: a tap a quarter from its left edge goes 5 s back at the 20 s it starts with, a drag moves through.
      await jump(9, ["<i>That's not the wind.</i>"]);
      const time = () => page.evaluate(() => document.getElementById('video').currentTime), box = await page.locator('#timeline').boundingBox();
      const near = (want, what) => page.waitForFunction(w => !document.getElementById('video').seeking && Math.abs(document.getElementById('video').currentTime - w) < 0.2, want, { timeout: 5000 })
        .catch(async () => assert.fail(`${what}: at ${await time()}, not ${want}`));
      await page.mouse.click(box.x + box.width / 4, box.y + 60);
      await near(28.25, 'a tap');
      await page.mouse.move(box.x + box.width / 2, box.y + 60);
      await page.mouse.down();
      await page.mouse.move(box.x + box.width / 4, box.y + 60, { steps: 5 });
      await page.mouse.up();
      await near(33.25, 'a drag');

      // Subtitle 9 is shaded down through the sound, the empty time before it isn't.
      const shade = seconds => page.evaluate(at => {
        const c = document.getElementById('timeline'), v = document.getElementById('video');
        const px = Math.round(((at - v.currentTime) / 20 + 0.5) * c.width);
        return [...c.getContext('2d').getImageData(px, c.height - 3, 1, 1).data].join();
      }, seconds);
      assert.equal(await shade(33.8), await shade(35.5));
      assert.notEqual(await shade(35.5), await shade(30));

      // The cuts, found by shotdetector-web's live worker: this is also the check that it still answers as it did.
      await page.click('#find-cuts');
      await page.locator('#cuts-note', { hasText: '2 cuts found.' }).waitFor({ timeout: 60000 });
      await summary.filter({ hasText: '7 problems' }).waitFor();
      assert.deepEqual((await problems.allTextContents()).filter(t => /cut/.test(t)), ['Hangs over a cut by 6 frames (0.24 s)', 'Starts 4 frames (0.16 s) before a cut']);
      assert.match(await page.textContent('#file-line'), /2 cuts\. 25 frames per second, from the video\./);
      if (shots) {
        await jump(2, ['Then we have\ntwenty minutes.']);
        await page.screenshot({ path: path.join(shots, `cuts-${width}.png`) });
      }
      const [list] = await Promise.all([page.waitForEvent('download'), page.click('#save-cuts')]);
      assert.equal(list.suggestedFilename(), 'film.shotchanges');
      assert.equal(await readFile(await list.path(), 'utf8'), '6.400\n33.360\n');
      await page.getByRole('button', { name: 'Not a cut' }).first().click();
      await summary.filter({ hasText: '6 problems' }).waitFor();
      await page.setInputFiles('#file', { name: 'film.shotchanges', mimeType: 'text/plain', buffer: Buffer.from('6.400\n00:00:33.360\n') });
      await summary.filter({ hasText: '7 problems' }).waitFor();

      // The selected subtitle's edges are dragged; near a cut they go to it.
      const times = async () => [await page.textContent('#start-time'), await page.textContent('#end-time')];
      const drag = async (from, to) => {
        const at = await page.evaluate(() => document.getElementById('video').currentTime), b = await page.locator('#timeline').boundingBox();
        const x = t => b.x + ((t - at) / 20 + 0.5) * b.width;
        await page.mouse.move(x(from), b.y + 80);
        await page.mouse.down();
        await page.mouse.move(x(to), b.y + 80, { steps: 4 });
        await page.mouse.up();
      };
      await page.evaluate(() => scrollTo(0, 0));
      await page.getByRole('button', { name: 'Show subtitle 2 in the video' }).click();
      await near(6.45, 'subtitle 2 over its cut');
      assert.deepEqual(await times(), ['00:00:04.000', '00:00:06.640']);
      if (shots) await page.screenshot({ path: path.join(shots, `editor-${width}.png`) });
      await drag(6.64, 6.3);
      await page.locator('#end-time', { hasText: '00:00:06.320' }).waitFor();
      await summary.filter({ hasText: '6 problems' }).waitFor();
      await drag(4, 5);
      await page.waitForFunction(() => /^00:00:0(4.9|5.0)/.test(document.getElementById('start-time').textContent));
      await page.click('#undo');
      await page.locator('#start-time', { hasText: '00:00:04.000' }).waitFor();
      await page.click('#undo');
      await summary.filter({ hasText: '7 problems' }).waitFor();
      assert.equal(await page.isDisabled('#undo'), true);
      assert.equal(await page.isDisabled('#download'), true);

      // By hand: a frame at a time, and the text, which is undone as one change.
      await page.getByRole('button', { name: 'End one frame earlier' }).click();
      await page.locator('#end-time', { hasText: '00:00:06.600' }).waitFor();
      await page.click('#words');
      await page.keyboard.press('End');
      await page.keyboard.type(' Or', { delay: 20 });
      await page.waitForTimeout(600);
      await page.keyboard.type(' ten.', { delay: 20 });
      await page.click('#editor-close');
      await page.waitForFunction(() => [...document.getElementById('video').textTracks[0].cues].some(c => c.text.includes(' Or ten.')));
      await page.click('#undo');
      await page.waitForFunction(() => ![...document.getElementById('video').textTracks[0].cues].some(c => c.text.includes(' Or')));

      // Split over its cut, merged again; one added and written, one deleted; every one undone.
      const count = n => page.waitForFunction(want => document.getElementById('file-line').textContent.includes(`${want} subtitles`), n);
      const cues = () => page.evaluate(() => [...document.getElementById('video').textTracks[0].cues].map(c => c.text));
      await page.getByRole('button', { name: 'Show subtitle 2 in the video' }).click();
      const wrote = await times();
      await page.click('#split');
      await count(11);
      assert.deepEqual((await cues()).slice(1, 3), ['Then we have', 'twenty minutes.']);
      await page.click('#merge');
      await count(10);
      assert.deepEqual(await times(), wrote);
      assert.equal((await cues())[1], 'Then we have\ntwenty minutes.');
      await page.click('#editor-undo');
      await count(11);
      await page.click('#editor-undo');
      await count(10);
      await page.locator('#editor-title', { hasText: /^Subtitle 2$/ }).waitFor();
      await page.click('#delete');
      await count(9);
      assert.equal(await page.inputValue('#words'), 'Did you bring the key?');
      await page.click('#editor-undo');
      await count(10);
      await page.evaluate(() => { document.getElementById('video').currentTime = 29; });
      await near(29, 'a seek');
      await page.click('#add-here');
      await count(11);
      assert.deepEqual(await times(), ['00:00:29.000', '00:00:31.000']);
      await page.locator('#problems strong', { hasText: 'No text' }).waitFor();
      await page.keyboard.type('Wait.');
      await page.waitForFunction(() => [...document.getElementById('video').textTracks[0].cues].some(c => c.text === 'Wait.'));
      if (shots) await page.screenshot({ path: path.join(shots, `added-${width}.png`) });
      await page.click('#editor-undo');
      await page.locator('#problems strong', { hasText: 'No text' }).waitFor();
      await page.click('#editor-undo');
      await count(10);

      // One fix, then all, and the download.
      await page.getByRole('button', { name: 'Fix: end at 00:00:06.320' }).click();
      await summary.filter({ hasText: '6 problems' }).waitFor();
      await page.click('#fix-all');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.equal(await page.textContent('#edit-note'), '6 problems fixed.');
      if (shots) await page.screenshot({ path: path.join(shots, `fixed-${width}.png`) });
      const [srtFile] = await Promise.all([page.waitForEvent('download'), page.click('#download')]);
      assert.equal(srtFile.suggestedFilename(), 'example.fixed.srt');
      const corrected = await readFile(await srtFile.path(), 'utf8');
      assert.match(corrected, /^1\n00:00:01,200 --> 00:00:03,600\nThe ferry leaves at six\.\n\n2\n00:00:04,000 --> 00:00:06,320\nThen we have\ntwenty minutes\.\n\n3\n00:00:07,200 --> 00:00:09,520\n/);
      assert.match(corrected, /\n9\n00:00:33,360 --> 00:00:35,960\n<i>That's not the wind\.<\/i>\n/);

      // Another file doesn't take changes away that aren't downloaded, without asking.
      await page.click('#undo');
      await summary.filter({ hasText: '6 problems' }).waitFor();
      const asked = [];
      const answer = yes => page.once('dialog', d => { asked.push(d.message()); return yes ? d.accept() : d.dismiss(); });
      answer(false);
      await pick('tags.srt', srt('No.'));
      await page.waitForTimeout(300);
      assert.match(await page.textContent('#file-line'), /^The example/);
      assert.match(asked[0], /aren't downloaded/);
      answer(true);

      await pick('tags.srt', srt('{\\an8}<font color="red">2 < 3 &amp; <b>5</b></font> <img>'));
      await page.waitForFunction(() => document.getElementById('video').textTracks[0].cues.length === 1);
      assert.deepEqual(await page.evaluate(() => { const c = document.getElementById('video').textTracks[0].cues[0]; return [c.text, c.line]; }), ['2 &lt; 3 &amp;amp; <b>5</b> &lt;img&gt;', 0]);
      await page.setInputFiles('#video-file', { name: 'film.mxf', mimeType: 'application/mxf', buffer: Buffer.from('not a video') });
      await page.locator('#video-error', { hasText: "can't play film.mxf" }).waitFor();
      assert.equal(await page.isVisible('#player'), false);
      await page.setInputFiles('#video-file', film);
      await page.click('#remove-video');
      assert.equal(await page.isVisible('#player'), false);
      assert.equal(await page.textContent('#video-error'), '');

      // Cuts aren't lost: loaded before a video, also one that can't be played, or during a search, or found before it is
      // stopped. The finder is a stand-in here, which finds one cut, 40% in, and goes no further.
      const note = page.locator('#cuts-note'), cutsAre = n => page.locator('#file-line', { hasText: ` ${n} cut` }).waitFor();
      const loadCuts = text => page.setInputFiles('#file', { name: 'list.shotchanges', mimeType: 'text/plain', buffer: Buffer.from(text) });
      await pick('good.srt', srt('Yes.'));
      await loadCuts('6.4\n33.36\n');
      await cutsAre(2);
      await page.setInputFiles('#video-file', { name: 'film.mxf', mimeType: 'application/mxf', buffer: Buffer.from('not a video') });
      await page.locator('#video-error', { hasText: "can't play film.mxf" }).waitFor();
      await page.setInputFiles('#video-file', film);
      await page.locator('#video-name', { hasText: 'film.mp4' }).waitFor();
      await cutsAre(2);
      assert.equal(await note.textContent(), '2 cuts from list.shotchanges.');
      const finder = 'https://bisforboman.github.io/shotdetector-web/worker.js';
      await page.route(finder, r => r.fulfill({ contentType: 'text/javascript', headers: { 'access-control-allow-origin': '*' }, body: `
        onmessage = ({ data: { id, name } }) => {
          if (name === 'Open') return postMessage({ type: 'result', id, value: '{"frameRate":{"num":24,"den":1}}' });
          postMessage({ type: 'shot', shot: { shot: 1, startTimecode: '00:00:00.000' } });
          postMessage({ type: 'shot', shot: { shot: 2, startTimecode: '00:00:06.400' } });
          postMessage({ type: 'progress', done: 40, expected: 100 });
        };` }));
      const search = async () => {
        await page.click('#find-cuts');
        await note.filter({ hasText: 'Finding the cuts… 40%' }).waitFor();
      };
      await search();
      await page.click('#stop-cuts');
      await note.filter({ hasText: 'Stopped at 40%. The 2 cuts from before are kept.' }).waitFor();
      await cutsAre(2);
      await search();
      await loadCuts('5\n6\n7\n');
      await note.filter({ hasText: '3 cuts from list.shotchanges.' }).waitFor();
      await page.locator('#find-cuts').waitFor();
      await cutsAre(3);
      await page.setInputFiles('#video-file', film);   // another video: the last one's cuts go
      await page.waitForFunction(() => !/ cuts?\./.test(document.getElementById('file-line').textContent));
      await page.locator('#find-cuts').waitFor();
      await search();
      await page.click('#stop-cuts');
      await note.filter({ hasText: 'Stopped at 40%. 1 cut found up to there.' }).waitFor();
      await page.locator('#file-line', { hasText: '1 cut. 24 frames per second, from the video.' }).waitFor();
      await page.unroute(finder);
      await page.click('#remove-video');

      await pick('good.srt', srt('Yes.'));
      await summary.filter({ hasText: 'No problems found' }).waitFor();

      // The gap is counted in the video's frames, known without its cuts: 80 ms are 2 at 25 a second, fewer at 24.
      await pick('gap.srt', Buffer.from('1\n00:00:01,000 --> 00:00:02,000\nYes.\n\n2\n00:00:02,080 --> 00:00:03,500\nNo.\n'));
      await page.locator('#file-line', { hasText: 'gap.srt' }).waitFor();
      const line = page.locator('#file-line');
      const by = async (file, words, found) => {
        await page.setInputFiles('#video-file', file);
        await line.filter({ hasText: words }).waitFor();
        await summary.filter({ hasText: found }).waitFor();
      };
      await by(path.join(folder, '24.mp4'), '24 frames per second, from the video.', '1 problem');
      assert.match((await problems.allTextContents())[0], /1\.9 frames between, at least 2/);
      await by(film, '25 frames per second, from the video.', 'No problems found');
      await by(path.join(folder, 'ntsc.mp4'), '23.976 frames per second, from the video.', '1 problem');
      await by(path.join(folder, 'film.webm'), "25 frames per second, from the rules: the video's isn't known", 'No problems found');
      if (shots) await page.screenshot({ path: path.join(shots, `rate-${width}.png`), fullPage: true });
      await by(path.join(folder, '24.mp4'), '24 frames per second, from the video.', '1 problem');
      await page.click('#remove-video');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.doesNotMatch(await line.textContent(), /frames per second/);

      // On screen after the video's end: the picture's, 4 s, and not the sound's, 5 s. Without the video there is none.
      await pick('end.srt', Buffer.from('1\n00:00:01,000 --> 00:00:04,000\nYes.\n\n2\n00:00:04,500 --> 00:00:05,500\nNo.\n'));
      await line.filter({ hasText: 'end.srt' }).waitFor();
      await by(path.join(folder, 'longer.mp4'), '25 frames per second, from the video.', '1 problem');
      assert.deepEqual(await problems.allTextContents(), ['Not shown: the video ends before it, at 00:00:04.000']);
      await page.click('#remove-video');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      await pick('late.srt', Buffer.from('1\n00:00:01,000 --> 00:00:04,400\nYes.\n'));
      await line.filter({ hasText: 'late.srt' }).waitFor();
      await by(path.join(folder, 'film.webm'), 'from the rules', '1 problem');   // its length is the browser's
      await by(path.join(folder, 'longer.mp4'), '25 frames per second, from the video.', '1 problem');
      await problems.filter({ hasText: 'Still on screen when the video ends, 0.4 s too long' }).waitFor();
      if (shots) await page.screenshot({ path: path.join(shots, `end-${width}.png`), fullPage: true });
      await page.click('#fix-all');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.equal((await readFile(await (await Promise.all([page.waitForEvent('download'), page.click('#download')]))[0].path(), 'utf8')), '1\n00:00:01,000 --> 00:00:04,000\nYes.\n');
      await page.click('#remove-video');

      // Beside a cut without crossing it: the first goes on to the gap before it, the second starts on it.
      await page.setInputFiles('#video-file', film);
      await pick('beside.srt', Buffer.from('1\n00:00:04,000 --> 00:00:06,200\nYes.\n\n2\n00:00:06,520 --> 00:00:08,000\nNo.\n'));
      await loadCuts('6.4\n');
      await summary.filter({ hasText: '2 problems' }).waitFor();
      assert.deepEqual(await problems.allTextContents(), ['Ends 5 frames (0.2 s) before a cut', 'Starts 3 frames (0.12 s) after a cut']);
      await page.click('#fix-all');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.equal((await readFile(await (await Promise.all([page.waitForEvent('download'), page.click('#download')]))[0].path(), 'utf8')), '1\n00:00:04,000 --> 00:00:06,320\nYes.\n\n2\n00:00:06,400 --> 00:00:08,000\nNo.\n');
      await page.click('#remove-video');

      // From the keyboard: the problems one after another and round, just one subtitle, a frame at a time.
      await pick('keys.srt', Buffer.from('1\n00:00:01,000 --> 00:00:01,400\nYes.\n\n2\n00:00:04,000 -> 00:00:06,000\nTwo\n\n3\n00:00:08,000 --> 00:00:10,000\nNo.\n\n4\n00:00:12,000 --> 00:00:12,400\nGo.\n'));
      await summary.filter({ hasText: '3 problems' }).waitFor();
      await page.setInputFiles('#video-file', film);
      await page.locator('#video-name', { hasText: 'film.mp4' }).waitFor();
      await page.evaluate(() => { document.getElementById('video').muted = true; document.activeElement.blur(); });
      const press = key => page.keyboard.press(key), shown = page.locator('#problems li.shown'), at = page.locator('#play-this');
      const paused = () => page.evaluate(() => document.getElementById('video').paused);
      await press('ArrowRight');
      await near(1.05, 'the first problem');
      await press('ArrowRight');
      await shown.filter({ hasText: 'Line 6' }).waitFor();
      await press('ArrowRight');
      await near(12.05, 'the next that can be read');
      await press('ArrowRight');
      await near(1.05, 'round to the first');
      await press('ArrowLeft');
      await near(12.05, 'round to the last');
      if (shots) await page.screenshot({ path: path.join(shots, `keys-${width}.png`) });
      const once = async (start, how) => {
        const ran = await page.evaluateHandle(() => {
          const v = document.getElementById('video'), seen = { from: null, stops: 0 };
          v.addEventListener('playing', () => { seen.from ??= v.currentTime; });
          v.addEventListener('pause', () => seen.stops++);
          return seen;
        });
        await how();
        await page.waitForFunction(seen => seen.stops && !document.getElementById('video').seeking, ran);
        const from = await ran.evaluate(seen => seen.from);
        assert.ok(from >= start - 0.01 && from < start + 0.3, `played from ${from}`);
        assert.ok(Math.abs(await time() - (start + 0.38)) < 0.001, `stopped at ${await time()}`);
        await page.waitForTimeout(300);
        assert.equal(await paused(), true);
      };
      await once(12, () => press('r'));
      await once(12, () => at.click());
      await press('.');
      await near(12.42, 'a frame on');
      await press(',');
      await press(',');
      await page.waitForFunction(() => Math.abs(document.getElementById('video').currentTime - 12.34) < 0.001);
      await page.evaluate(() => document.activeElement.blur());
      await press(' ');
      await page.waitForFunction(() => !document.getElementById('video').paused);
      await press(' ');
      await page.waitForFunction(() => document.getElementById('video').paused);
      await page.getByRole('button', { name: 'Too short (2)' }).click();   // only those shown are gone through
      await press('ArrowRight');
      await near(1.05, 'the first shown');
      await press('ArrowRight');
      await near(12.05, 'the next shown');
      await page.click('#words');
      await page.keyboard.press('End');
      await page.keyboard.type('r,. ');   // text, in the text
      assert.equal(await page.inputValue('#words'), 'Go.r,. ');
      assert.equal(await paused(), true);
      await page.click('#editor-close');
      await page.click('#undo');
      await page.waitForFunction(() => document.getElementById('undo').disabled);
      await page.click('#remove-video');
      assert.equal(await at.isVisible(), false);

      // Too fast with no room to stay longer: how much to cut, followed as the text is shortened.
      await pick('tight.srt', Buffer.from('1\n00:00:01,000 --> 00:00:02,000\nNobody has lived here.\n\n2\n00:00:02,080 --> 00:00:04,000\nNo.\n'));
      const tight = words => problems.filter({ hasText: `at most 17. Cut ${words}, or make room for it to stay longer` }).waitFor();
      await tight('5 characters');
      if (shots) await page.screenshot({ path: path.join(shots, `tight-${width}.png`), fullPage: true });
      await page.getByRole('button', { name: 'Edit subtitle 1,' }).click();
      await page.fill('#words', 'Nobody lived here.');
      await tight('1 character');
      await page.fill('#words', 'Nobody lives here');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      page.once('dialog', d => d.accept());

      // Windows-1252, as many older Swedish files are; and text that looks like HTML stays text.
      await pick('old.srt', Buffer.from('1\n00:00:01,000 --> 00:00:01,100\n\xC5r <img src=x onerror=boom()>\n', 'latin1'));
      await page.locator('#problems p', { hasText: 'År <img src=x onerror=boom()>' }).first().waitFor();
      assert.match(await page.textContent('#file-line'), /Windows-1252/);

      // The download is in the file's own encoding, with its mark and its lines' own endings; UTF-8 where it can't be.
      const mixed = '1\r\n00:00:01,000 --> 00:00:01,500\nÅh…\r\n\n2\n00:00:04,000 --> 00:00:06,000\r\n“Två”\r\n', longer = mixed.replace('01,500', '01,833');
      const wide = text => Buffer.from(`\uFEFF${text}`, 'utf16le');
      const old = text => Buffer.from([...text].map(c => ({ '…': 0x85, '“': 0x93, '”': 0x94 })[c] ?? c.charCodeAt(0)));
      const fetched = async () => {
        const [d] = await Promise.all([page.waitForEvent('download'), page.click('#download')]);
        return readFile(await d.path());
      };
      for (const [name, bytes] of Object.entries({ utf8: Buffer.from, marked: t => Buffer.from(`\uFEFF${t}`), utf16le: wide, utf16be: t => wide(t).swap16(), windows: old })) {
        await pick(`${name}.srt`, bytes(mixed));
        await page.locator('#file-line', { hasText: `${name}.srt` }).waitFor();
        await page.click('#fix-all');
        await summary.filter({ hasText: 'No problems found' }).waitFor();
        assert.deepEqual(await fetched(), bytes(longer), name);
      }
      await pick('song.srt', old('1\n00:00:01,000 --> 00:00:01,500\nÅh…\n'));
      await page.locator('#file-line', { hasText: 'song.srt' }).waitFor();
      await page.getByRole('button', { name: 'Edit subtitle 1,' }).click();
      await page.fill('#words', '♪ Åh…');
      await page.locator('#problems p', { hasText: '♪ Åh…' }).first().waitFor();
      assert.equal((await fetched()).toString(), '1\n00:00:01,000 --> 00:00:01,500\n♪ Åh…\n');
      assert.equal(await page.textContent('#edit-note'), "Downloaded as UTF-8, since Windows-1252 doesn't have ♪");

      // WebVTT: read as the browser itself reads it, placed as it says, and written back with its header and comments.
      const vtt = 'WEBVTT made up\nKind: x\n\nSTYLE\n::cue { color: lime }\n\nintro\n00:01.000 --> 00:03.000 line:0 position:20%,line-left size:50% align:left\n<v Bo>Tom &amp; <i>Åsa</i> &lt; <c.loud>5</c>\n\nNOTE a\ncomment\n\n00:03.500 --> 00:05.000 line:70% align:wrong\n<ruby>One<rt>1</rt></ruby> 1&nbsp;<x>\n00:05.200 --> 00:06.500\nRight after\n\nlost\n\n00:07,000 --> 00:08,000\nComma\n\n00:00:09.000 --> 00:00:09.300\nShort <00:09.100>one\n';
      const native = await page.evaluate(async text => {
        const v = document.createElement('video'), t = document.createElement('track');
        t.src = URL.createObjectURL(new Blob([text], { type: 'text/vtt' }));
        v.append(t);
        t.track.mode = 'hidden';
        await new Promise((done, failed) => { t.onload = done; t.onerror = failed; });
        window.seen = track => [...track.cues].map(c => [c.startTime, c.endTime, c.getCueAsHTML().textContent, c.line, c.snapToLines, c.position, c.size, c.align]);
        return window.seen(t.track);
      }, vtt);
      assert.equal(native.length, 4);
      await pick('made-up.vtt', Buffer.from(vtt));
      await page.locator('#file-line', { hasText: 'made-up.vtt, 4 subtitles' }).waitFor();
      const ours = await page.evaluate(() => window.seen(document.getElementById('video').textTracks[0]));
      native[1][2] += '<x>';   // a tag it doesn't know isn't seen in a browser; here it is text
      assert.deepEqual(ours, native);
      assert.deepEqual((await problems.allTextContents()).map(t => t.split(':')[0]), ['Not checked', 'Not checked', 'Too fast', 'Too short']);
      assert.match(await problems.first().textContent(), /line 19, such as 00:00:01\.000 --> /);
      if (shots) await page.screenshot({ path: path.join(shots, `vtt-${width}.png`), fullPage: true });
      await page.click('#fix-all');
      await summary.filter({ hasText: '2 problems' }).waitFor();
      const [vttFile] = await Promise.all([page.waitForEvent('download'), page.click('#download')]);
      assert.equal(vttFile.suggestedFilename(), 'made-up.fixed.vtt');
      assert.equal(await readFile(await vttFile.path(), 'utf8'), vtt.replace('00:00:09.300', '00:00:09.833'));
      await pick('old.vtt', old('WEBVTT\n\n00:01.000 --> 00:02.000\nÅh…\n'));
      await page.locator('#file-line', { hasText: 'WebVTT has to be UTF-8' }).waitFor();
      assert.equal((await fetched()).toString(), 'WEBVTT\n\n00:01.000 --> 00:02.000\nÅh…\n');
      await pick('wrong.vtt', srt('Yes.'));
      await page.locator('#file-line', { hasText: 'has to begin with WEBVTT' }).waitFor();

      // A blank line inside a text, and a part that can't be read: said, the rest checked, and kept in the download.
      const broken = '1\n00:00:01,000 --> 00:00:03,000\nOne\n\nmore\n\n2\n00:00:04,000 -> 00:00:06,000\n<b>Two</b>\n\n3\n00:00:07,000 --> 00:00:07,100\nThree\n';
      await pick('part.srt', Buffer.from(broken));
      await summary.filter({ hasText: '4 problems' }).waitFor();
      assert.deepEqual((await problems.allTextContents()).map(t => t.split(':')[0]), ['Too many lines', 'Not checked', 'Too fast', 'Too short']);
      assert.match(await page.locator('#problems li').nth(1).textContent(), /^Line 8Not checked: .*<b>Two<\/b>$/s);
      if (shots) await page.screenshot({ path: `${shots}/unreadable-${width}.png`, fullPage: true });
      await page.click('#fix-all');
      await summary.filter({ hasText: '1 problem' }).waitFor();
      assert.equal(await page.textContent('#edit-note'), '3 problems fixed. 1 left for you to decide.');
      const [partly] = await Promise.all([page.waitForEvent('download'), page.click('#download')]);
      const kept = await readFile(await partly.path(), 'utf8');
      assert.ok(kept.includes('\nOne more\n\n2\n00:00:04,000 -> 00:00:06,000\n<b>Two</b>\n\n3\n'), kept);

      // Times that can be read but aren't written in the usual way: said, and written so, one or all.
      const odd = '1\n0:0:1,000 --> 0:0:3,000\nOne\n\n2\n00:00:58,000 --> 00:00:60,000\nTwo\n';
      await pick('odd.srt', Buffer.from(odd));
      await summary.filter({ hasText: '2 problems' }).waitFor();
      assert.match((await problems.allTextContents())[0], /^Times not written as 00:00:00,000/);
      if (shots) await page.screenshot({ path: `${shots}/odd-${width}.png`, fullPage: true });
      await page.click('#problems button:text-is("Fix: write 00:00:01,000 --> 00:00:03,000")');
      await summary.filter({ hasText: '1 problem' }).waitFor();
      await page.click('#fix-all');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.equal((await fetched()).toString(), odd.replace('0:0:1,000 --> 0:0:3,000', '00:00:01,000 --> 00:00:03,000').replace('00:00:60,000', '00:01:00,000'));

      // No blank line between two: said, and put in, one or all, along with another fix.
      const close = '1\n00:00:01,000 --> 00:00:02,000\nOne\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n3\n00:00:05,000 --> 00:00:05,500\nYes.\n';
      await pick('close.srt', Buffer.from(close));
      await summary.filter({ hasText: '3 problems' }).waitFor();
      assert.match((await problems.allTextContents())[0], /^No blank line before it/);
      if (shots) await page.screenshot({ path: `${shots}/close-${width}.png`, fullPage: true });
      await page.getByRole('button', { name: 'Fix: add the blank line' }).first().click();
      await summary.filter({ hasText: '2 problems' }).waitFor();
      await page.click('#fix-all');
      await summary.filter({ hasText: 'No problems found' }).waitFor();
      assert.equal((await fetched()).toString(), close.replace('One\n', 'One\n\n').replace('Two\n', 'Two\n\n').replace('05,500', '05,833'));

      await pick('broken.srt', Buffer.from('not a subtitle'));
      await page.locator('#status.error', { hasText: 'Line 1:' }).waitFor();
      assert.equal(await page.isVisible('#result'), false);

      assert.deepEqual(errors, []);
      await page.close();
      console.log(`${width} px, ${colorScheme}: ok`);
    }

    // The other styles: the same page, with the subtitle edited on the picture and the problems gone through one by one.
    await Promise.all(['cinema', 'proof', 'shots'].flatMap(style => [1280, 390].map(async width => {
      const page = await browser.newPage({ viewport: { width, height: 800 } }), errors = [], where = `${style}, ${width} px`;
      page.on('pageerror', e => errors.push(e.message));
      page.on('response', r => { if (r.status() >= 400) errors.push(`${r.status()} ${r.url()}`); });
      page.on('request', r => { if (!r.url().startsWith(url) && !/^(data|blob):/.test(r.url())) errors.push(`left the page: ${r.url()}`); });
      const place = text => page.locator('#place', { hasText: text }).waitFor();
      const words = want => page.waitForFunction(w => document.getElementById('words').value === w && !document.getElementById('editor').hidden, want);
      const pickFile = (name, text) => page.setInputFiles('#file', { name, mimeType: 'text/plain', buffer: Buffer.from(text) });
      // Everything that can be pressed is in the window, and nothing lies over it.
      const reachable = async () => assert.deepEqual(await page.evaluate(() => [...document.querySelectorAll('header input, #drop label, summary, body > main button')]
        .filter(e => e.checkVisibility({ visibilityProperty: true }) && !e.closest('#script, .panel'))
        .filter(e => {
          const { left, top, width, height } = e.getBoundingClientRect(), hit = document.elementFromPoint(left + width / 2, top + height / 2);
          const beside = [...document.querySelectorAll('#tools button, #editor .whole button, #steps button')].find(o => {
            const r = o.getBoundingClientRect();
            return e.matches('#tools button, #editor button, #steps button') && o !== e && o.checkVisibility({ visibilityProperty: true })
              && Math.min(r.right, left + width) - Math.max(r.left, left) > 1 && Math.min(r.bottom, top + height) - Math.max(r.top, top) > 1;
          });
          return beside || !(e.contains(hit) || hit?.closest('li') && hit.closest('li') === e.closest('li'));
        }).map(e => e.id || e.textContent)), [], where);

      await page.goto(url);
      await page.check(`#styles [value=${style}]`);
      await reachable();
      await page.reload();
      assert.equal(await page.locator('#styles :checked').inputValue(), style, 'the style is kept');
      await page.click('#example');
      await place('1 / 5');
      await words('Did you bring the key?');
      await reachable();

      // Without a video too: by the arrow keys, round to the last one, and by the timeline.
      await page.click('#next');
      await words('My grandmother kept it under\nthe third step for forty years.');
      await page.keyboard.press('ArrowLeft');
      await page.keyboard.press('ArrowLeft');
      await words("<i>That's not the wind.</i>");
      await page.locator('#timeline').press('PageUp');   // half of what is seen back: another subtitle, or none there
      await page.waitForFunction(() => document.getElementById('editor').hidden || document.getElementById('words').value !== "<i>That's not the wind.</i>");

      // The problem's own button fixes it; typing on the picture changes the text.
      await pickFile('two.srt', '1\n00:00:01,000 --> 00:00:01,400\nYes.\n\n2\n00:00:04,000 -> 00:00:06,000\nTwo\n\n3\n00:00:08,000 --> 00:00:10,000\nNo.\n');
      await place('1 / 2');
      if (style === 'proof') await page.click('#script .fix');
      else await page.click('#problems .shown .fix');
      await page.locator('#end-time', { hasText: '00:00:01.833' }).waitFor({ state: 'attached' });
      await page.click('#next');
      await place('1 / 1');
      assert.equal(await page.locator(style === 'proof' ? '#script li.shown' : '#problems li.shown').isVisible(), true, `${where}: what can't be read is shown`);
      page.once('dialog', d => d.accept());
      await page.evaluate(() => document.getElementById('example').click());   // out of sight now
      await place('1 / 5');
      await page.fill('#words', 'Did you bring it?');
      await page.waitForFunction(() => !document.getElementById('undo').disabled);
      if (style === 'proof') await page.locator('#script .line', { hasText: 'Did you bring it?' }).waitFor();
      await page.click('#undo');
      await words('Did you bring the key?');

      // With the video and its cuts.
      await page.setInputFiles('#video-file', film);
      await page.locator('#play').waitFor();
      await pickFile('film.shotchanges', '6.4\n33.36\n');
      await page.locator('#fix-all', { hasText: 'Fix all (7)' }).waitFor();
      await reachable();
      const showing = () => page.evaluate(() => document.getElementById('video').textTracks[0].mode);
      assert.equal(await showing(), 'hidden', `${where}: the subtitle is there twice`);
      await page.evaluate(() => { document.getElementById('video').muted = true; });
      await page.click('#play');
      await page.locator('#play[aria-label=Pause]').waitFor();
      assert.equal(await showing(), 'showing');
      await page.click('#play');
      await page.locator('#play[aria-label=Play]').waitFor();
      // Just the subtitle: it is still the one edited when it has been played.
      await page.click('#next');
      const one = await page.inputValue('#words'), ends = await page.textContent('#end-time');
      await page.click('#play-this');
      await page.locator('#play[aria-label=Pause]').waitFor();
      await page.locator('#play[aria-label=Play]').waitFor();
      await words(one);
      assert.equal(await page.textContent('#end-time'), ends);
      await page.evaluate(() => document.activeElement.blur());
      await page.keyboard.press('r');
      await page.locator('#play[aria-label=Pause]').waitFor();
      await page.click('#play');
      await page.locator('#play[aria-label=Play]').waitFor();
      if (style === 'proof') await page.waitForFunction(() => document.querySelector('#script canvas').dataset.done);
      if (shots) await page.screenshot({ path: path.join(shots, `${style}-${width}.png`) });
      await page.click('#fix-all');
      await place('✓');
      await reachable();
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true, `${where} scrolls sideways`);

      // On screen after the video's end: said here too, marked in Proof's text, and fixed.
      await page.setInputFiles('#video-file', path.join(folder, 'longer.mp4'));
      page.once('dialog', d => d.accept());
      await pickFile('late.srt', '1\n00:00:01,000 --> 00:00:04,400\nYes, now.\n');
      await place('1 / 1');
      await page.locator(style === 'proof' ? '#script .notes strong' : '#problems .shown strong', { hasText: 'Still on screen when the video ends, 0.4 s too long' }).waitFor({ state: 'attached' });
      if (style === 'proof') assert.deepEqual(await page.locator('#script mark').allTextContents(), ['now.']);
      await page.click(style === 'proof' ? '#script .fix' : '#problems .shown .fix');
      await place('✓');

      // Back to the plain one, with the same file open.
      await page.check('#styles [value=plain]');
      assert.equal(await page.textContent('#summary'), 'No problems found');
      assert.equal(await page.isVisible('#steps'), false);
      assert.equal(await page.evaluate(() => document.getElementById('video').controls), true);
      assert.deepEqual(errors, [], where);
      await page.close();
      console.log(`${where}: ok`);
    })));
  } finally {
    await browser.close();
    server.close();
    await rm(folder, { recursive: true });
  }
})().catch(e => { console.error(e); process.exit(1); });
