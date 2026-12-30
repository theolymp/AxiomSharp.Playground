// Loading and caching of the published playground in a real browser:
//   PLAYWRIGHT=<path of playwright-core> node tools/check-cache.js [--version <AxiomSharp version>] [--port 5181]
//       [--first <wwwroot>] [--second <wwwroot>] [--old <wwwroot of the previous release>] [--measure]
// Without --first and --second it publishes a copy of the repository twice, the second time with one changed line of
// JavaScript and one changed example. A small server behaves like GitHub Pages (max-age=600, ETag, gzip, a base path)
// and counts requests and bytes: first load, plain reload, reload after the change, offline, and an older tab that
// stays open across the change. --old also loads that publish first and moves on to the second one on the same port.
// --measure only prints the numbers.
const assert = require('node:assert');
const { execFileSync } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const http = require('node:http');
const os = require('node:os');
const path = require('node:path');
const zlib = require('node:zlib');
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');

const args = process.argv.slice(2);
const option = name => { const i = args.indexOf('--' + name); return i < 0 ? undefined : args[i + 1]; };
const measure = args.includes('--measure');
const port = Number(option('port') || 5181);
const prefix = '/AxiomSharp/playground/';
const url = `http://127.0.0.1:${port}${prefix}`;
const repository = path.resolve(__dirname, '..');

const types = { html: 'text/html', js: 'text/javascript', json: 'application/json', wasm: 'application/wasm', css: 'text/css',
  md: 'text/markdown', svg: 'image/svg+xml', woff2: 'font/woff2', wav: 'audio/wav', txt: 'text/plain' };
let root, down = false, log = [];
const zipped = new Map();
const server = http.createServer((request, response) => {
  if (down) return request.socket.destroy();
  const { pathname } = new URL(request.url, url);
  let name = decodeURIComponent(pathname.slice(prefix.length)) || 'index.html';
  const file = path.join(root, name);
  if (!pathname.startsWith(prefix) || !fs.existsSync(file) || !fs.statSync(file).isFile()) {
    log.push({ name, status: 404, bytes: 0 });
    return response.writeHead(404).end();
  }
  let body = fs.readFileSync(file);
  // what the docs workflow does to the published page
  if (name === 'index.html') body = Buffer.from(body.toString().replace('<base href="/" />', `<base href="${prefix}" />`));
  const etag = '"' + crypto.createHash('sha1').update(body).digest('hex') + '"';
  const headers = { 'Cache-Control': 'max-age=600', ETag: etag, 'Content-Type': types[name.split('.').pop()] || 'application/octet-stream' };
  if (request.headers['if-none-match'] === etag) {
    log.push({ name, status: 304, bytes: 0 });
    return response.writeHead(304, headers).end();
  }
  if (/\b(gzip)\b/.test(request.headers['accept-encoding'] || '') && !/\.(woff2|png)$/.test(name)) {
    if (!zipped.has(etag)) zipped.set(etag, zlib.gzipSync(body));
    body = zipped.get(etag);
    headers['Content-Encoding'] = 'gzip';
  }
  log.push({ name, status: 200, bytes: body.length });
  response.writeHead(200, { ...headers, 'Content-Length': body.length }).end(body);
});

// publishes a copy of the repository twice and returns the two wwwroot folders
function publishTwice(folder) {
  const copy = path.join(folder, 'repository');
  fs.cpSync(repository, copy, { recursive: true, filter: source => !/[\\/](bin|obj|node_modules|\.git|local-feed|out)$/.test(source) });
  fs.symlinkSync(path.join(repository, 'local-feed'), path.join(copy, 'local-feed'));
  const version = option('version');
  const publish = to => {
    console.log(`publishing ${path.basename(to)} ...`);
    execFileSync('dotnet', ['publish', 'src/AxiomPlayground.Web', '-c', 'Release', '-nodeReuse:false', '-nologo', '-v', 'q', '-o', to,
      ...(version ? [`-p:AxiomSharpVersion=${version}`] : [])], { cwd: copy, stdio: ['ignore', 'ignore', 'inherit'] });
    return path.join(to, 'wwwroot');
  };
  const first = publish(path.join(folder, 'first'));
  change(path.join(copy, 'src/AxiomPlayground.Web/wwwroot/js/dialogs.js'), text => text + '\nwindow.axiomCheck = 2;\n');
  change(path.join(copy, 'src/AxiomPlayground.Web/wwwroot/examples/mathematics/algebra.md'), text => text.replace('1/3 + 1/4 + 1/5', '1/3 + 1/4 + 1/6'));
  return [first, publish(path.join(folder, 'second'))];
}

function change(file, edit) {
  const before = fs.readFileSync(file, 'utf8');
  const after = edit(before);
  assert.notStrictEqual(after, before, `${file} was not changed`);
  fs.writeFileSync(file, after);
}

async function idle(milliseconds = 3000) {
  let seen = -1;
  while (seen !== log.length) {
    seen = log.length;
    await new Promise(done => setTimeout(done, milliseconds));
  }
}

// a visit: the engine runs the notebook, then an example is opened
async function use(page) {
  await page.getByRole('tab', { name: 'Notebook' }).click({ timeout: 180000 });
  await page.locator('.result-value').first().waitFor({ timeout: 180000 });
  await page.getByRole('tab', { name: 'Examples' }).click();
  await page.getByRole('searchbox', { name: 'Search the examples' }).fill('Exact arithmetic');
  await page.getByText('Exact arithmetic', { exact: true }).first().click();
  await page.getByRole('button', { name: 'Open', exact: true }).click();
  await page.getByText('Decimal approximation', { exact: true }).filter({ visible: true }).first().waitFor({ timeout: 180000 });
}

const marker = page => page.evaluate(() => window.axiomCheck || 1);
const installed = page => page.evaluate(async () => { await navigator.serviceWorker.ready; });
const settled = async page => {
  await installed(page);
  await page.waitForFunction(async () => !(await navigator.serviceWorker.getRegistration()).installing, null, { timeout: 180000 });
  await idle();
};

const rows = [];
const failures = [];
function count(step) {
  const full = log.filter(entry => entry.status === 200);
  rows.push({ step, requests: log.length, files: full.length, notModified: log.filter(e => e.status === 304).length,
    missing: log.filter(e => e.status === 404).length, kB: Math.round(full.reduce((sum, e) => sum + e.bytes, 0) / 1024) });
  const changed = full.map(entry => entry.name);
  log = [];
  return changed;
}

async function step(name, run) {
  console.log(`${new Date().toISOString().slice(11, 19)} ${name}`);
  try {
    await run();
  } catch (error) {
    failures.push(`${name}: ${error.message.split('\n')[0]}`);
    console.log(failures.at(-1));
    log = [];
  }
}

async function open(browser, errors) {
  const context = await browser.newContext();
  const page = await context.newPage();
  page.on('pageerror', error => errors.push(error.message));
  return { context, page };
}

(async () => {
  const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'check-cache-'));
  let [first, second] = [option('first'), option('second')];
  const browser = await chromium.launch();
  try {
    if (!first || !second) [first, second] = publishTwice(folder);
    await new Promise(done => server.listen(port, '127.0.0.1', done));
    const errors = [];

    root = first;
    const main = await open(browser, errors);
    await step('first load', async () => {
      await main.page.goto(url);
      await use(main.page);
      await settled(main.page);
      count('first load');
    });
    await step('plain reload', async () => {
      await main.page.reload();
      await use(main.page);
      await settled(main.page);
      const loaded = count('plain reload');
      if (!measure) assert.deepStrictEqual(loaded.filter(name => !/^(index\.html|service-worker(-assets)?\.js)$/.test(name)), []);
    });
    await step('reload after the change', async () => {
      root = second;
      await main.page.reload();
      await use(main.page);
      await settled(main.page);
      const loaded = count('reload after the change');
      console.log('loaded after the change:', loaded.join(' '));
      if (!measure) {
        assert.strictEqual(await marker(main.page), 2, 'a reload must show the new version');
        assert.deepStrictEqual(loaded.filter(name => /^(thumbs|sounds|lib|fonts|css)\/|AxiomSharp\./.test(name)), []);
      }
    });
    await step('offline', async () => {
      down = true;
      try {
        await main.page.reload();
        await use(main.page);
        if (!measure) assert.strictEqual(await marker(main.page), 2);
      } finally {
        down = false;
      }
      count('offline');
    });
    await main.context.close();

    await step('older tab', async () => {
      root = first;
      const tab = await open(browser, errors);
      await tab.page.goto(url);
      await use(tab.page);
      await settled(tab.page);
      await tab.page.reload(); // now controlled by the service worker
      await use(tab.page);
      await idle();
      await tab.page.evaluate(() => { window.stays = true; });
      root = second;
      const newer = await tab.context.newPage();
      await newer.goto(url);
      await use(newer);
      await settled(newer);
      log = [];
      // the older tab starts a new engine and fetches a topic, a picture and code it had not used
      await tab.page.evaluate(() => window.axiomWorker.restart());
      await tab.page.getByRole('tab', { name: 'Examples' }).click();
      await tab.page.getByRole('searchbox', { name: 'Search the examples' }).fill('equaliser on a piano');
      await tab.page.getByText('Equaliser on a piano recording').first().click();
      await tab.page.getByRole('button', { name: 'Open', exact: true }).click();
      await tab.page.locator('.cell').filter({ hasText: 'Rack(' }).locator('.live-out svg').waitFor({ timeout: 180000 });
      await idle();
      count('older tab, after the change');
      assert.ok(await tab.page.evaluate(() => window.stays), 'the older tab was reloaded');
      assert.strictEqual(await marker(tab.page), 1);
      if (!measure) assert.ok(await tab.page.locator('#update-bar').isVisible(), 'the older tab does not offer the new version');
      await tab.context.close();
    });

    if (option('old')) await step('previous release', async () => {
      root = option('old');
      const visit = await open(browser, errors);
      const run = async () => { // the same for both releases, which mark their results differently
        await visit.page.getByRole('tab', { name: 'Notebook' }).click({ timeout: 180000 });
        await visit.page.getByRole('button', { name: 'Run', exact: true }).first().click(); // that release waits for it
        await visit.page.locator('.katex').first().waitFor({ timeout: 180000 });
      };
      await visit.page.goto(url);
      await run();
      await settled(visit.page);
      await visit.page.reload();
      await run();
      await idle();
      count('previous release');
      root = second;
      await visit.page.reload(); // still answered by the old service worker
      await visit.page.locator('#update-bar button').click({ timeout: 60000 });
      // the worker of the previous release takes a while to let go, so the page reloads late
      const clicked = Date.now();
      while (await marker(visit.page).catch(() => 1) !== 2) {
        assert.ok(Date.now() - clicked < 420000, 'the Reload button of the previous release did not bring the new one');
        await new Promise(done => setTimeout(done, 10000)); // no calls into the page in between
      }
      console.log(`the new version after ${Math.round((Date.now() - clicked) / 1000)} s`);
      await run();
      await settled(visit.page);
      count('moving on from it');
      await visit.page.reload();
      await use(visit.page);
      await idle();
      const loaded = count('reload after moving on');
      assert.strictEqual(await marker(visit.page), 2);
      assert.ok(!loaded.some(name => name.endsWith('.wasm')), 'engine files were loaded again');
      assert.ok(!(await visit.page.evaluate(() => caches.keys())).some(key => key.startsWith('offline-cache-')), 'old caches are left');
      down = true;
      try {
        await visit.page.reload();
        await use(visit.page);
      } finally {
        down = false;
      }
      count('offline after moving on');
      await visit.context.close();
    });

    console.table(rows);
    for (const error of errors) failures.push('page error: ' + error);
    console.log(failures.length ? failures.join('\n') : 'cache: no problems');
    process.exitCode = failures.length ? 1 : 0;
  } finally {
    await browser.close();
    server.closeAllConnections();
    server.close();
    fs.rmSync(folder, { recursive: true, force: true });
  }
})();
