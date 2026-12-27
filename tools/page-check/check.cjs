// The published page in Chromium, served under a path as on GitHub Pages: node check.cjs <wwwroot> [screenshots' folder]
// CHROME names the browser's executable; without it, the installed Google Chrome is used.
const assert = require('node:assert/strict');
const { createServer } = require('node:http');
const { readFile } = require('node:fs/promises');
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

      // A limit changed is checked at once, and kept for the next visit.
      await page.click('summary');
      await page.fill('#maxCharactersPerSecond', '40');
      await summary.filter({ hasText: '4 problems' }).waitFor();
      await page.reload();
      assert.equal(await page.inputValue('#maxCharactersPerSecond'), '40');
      await page.click('summary');
      await page.getByRole('button', { name: 'Back to the starting limits' }).click();
      await page.waitForFunction(() => document.getElementById('maxCharactersPerSecond').value === '17');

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
  }
})().catch(e => { console.error(e); process.exit(1); });
