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
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.wasm': 'application/wasm', '.json': 'application/json' };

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
  const film = path.join(folder, 'film.webm');
  execFileSync('ffmpeg', ['-v', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=10:duration=40', '-c:v', 'libvpx', '-g', '10', '-deadline', 'realtime', '-b:v', '300k', film]);
  const url = `http://127.0.0.1:${server.address().port}/subproof/`;
  const browser = await chromium.launch(process.env.CHROME ? { executablePath: process.env.CHROME } : { channel: 'chrome' });
  try {
    for (const [width, colorScheme] of [[1100, 'light'], [390, 'dark']]) {
      const page = await browser.newPage({ viewport: { width, height: 800 }, colorScheme });
      const errors = [];
      page.on('pageerror', e => errors.push(e.message));
      page.on('response', r => { if (r.status() >= 400) errors.push(`${r.status()} ${r.url()}`); });
      page.on('request', r => { if (!r.url().startsWith(url) && !/^(data|blob):/.test(r.url())) errors.push(`left the page: ${r.url()}`); });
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

      // The video: a problem picked is shown in it, with its subtitle; what can't be played is said.
      const jump = async (n, cues) => {
        await page.getByRole('button', { name: `Show subtitle ${n} in the video` }).first().click();
        await page.waitForFunction(want => {
          const v = document.getElementById('video');
          return !v.seeking && JSON.stringify([...v.textTracks[0].activeCues].map(c => c.text)) === want;
        }, JSON.stringify(cues));
      };
      assert.equal(await page.locator('#problems button').count(), 0);
      await page.setInputFiles('#video-file', film);
      await page.locator('#video-name', { hasText: 'film.webm' }).waitFor();
      await jump(5, ['My grandmother kept it under\nthe third step for forty years.']);
      if (shots) await page.locator('#player').screenshot({ path: path.join(shots, `video-${width}.png`) });
      await jump(3, ['Did you bring the key?', 'I thought you had it.']);
      await jump(9, ["<i>That's not the wind.</i>"]);
      if (shots) await page.screenshot({ path: path.join(shots, `player-${width}.png`) });
      assert.equal(await page.locator('#player').evaluate(e => e.getBoundingClientRect().top >= -1), true, 'the video is out of sight');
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

      await pick('good.srt', srt('Yes.'));
      await summary.filter({ hasText: 'No problems found' }).waitFor();

      // Windows-1252, as many older Swedish files are; and text that looks like HTML stays text.
      await pick('old.srt', Buffer.from('1\n00:00:01,000 --> 00:00:01,100\n\xC5r <img src=x onerror=boom()>\n', 'latin1'));
      await page.locator('#problems p', { hasText: 'År <img src=x onerror=boom()>' }).first().waitFor();
      assert.match(await page.textContent('#file-line'), /Windows-1252/);

      await pick('broken.srt', Buffer.from('not a subtitle'));
      await page.locator('#status.error', { hasText: 'Line 1:' }).waitFor();
      assert.equal(await page.isVisible('#result'), false);

      assert.deepEqual(errors, []);
      await page.close();
      console.log(`${width} px, ${colorScheme}: ok`);
    }
  } finally {
    await browser.close();
    server.close();
    await rm(folder, { recursive: true });
  }
})().catch(e => { console.error(e); process.exit(1); });
