// Opens every example of the catalogue in a browser, runs its cells and reports errors, empty results and pages that
// scroll sideways. Usage: PLAYWRIGHT=<path of playwright-core> node tools/check-examples.js <address> [part of a title]
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');

(async () => {
  const root = (process.argv[2] || 'http://127.0.0.1:8000/').replace(/#.*$/, ''), wanted = (process.argv[3] || '').toLowerCase();
  const browser = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] });
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  const problems = [];
  let page, seen = [];
  const start = async () => {
    await page?.close();
    page = await context.newPage();
    page.on('pageerror', error => seen.push(`page error: ${error.message}`));
    page.on('console', message => { if (message.type() === 'error') seen.push(`console: ${message.text()}`); });
    page.on('dialog', dialog => dialog.accept());
    await page.goto(root);
    await page.getByRole('tab', { name: 'Examples' }).click({ timeout: 120000 });
  };
  const links = () => page.locator('main a[href*="#"]').evaluateAll(all => all.map(a => a.href)
    .filter(address => !address.includes('?'))); // the filters only repeat the same examples
  const show = async address => {
    await page.evaluate(to => { location.hash = to; }, address.slice(address.indexOf('#')));
    await page.waitForTimeout(150);
  };

  // follow the links of the catalogue until every page with an Open button is known
  await start();
  const queue = await links(), known = new Set(queue), examples = [];
  while (queue.length > 0) {
    const address = queue.shift();
    await show(address);
    if (await page.locator('article.example').count() > 0) {
      const title = (await page.locator('article.example').innerText()).split('\n')[0];
      if (title.toLowerCase().includes(wanted)) examples.push({ address, title });
      continue;
    }
    for (const next of await links()) if (!known.has(next)) { known.add(next); queue.push(next); }
  }
  console.log(`${examples.length} examples, ${known.size} addresses`);

  let slowest = { time: 0 };
  for (const [index, { address, title }] of examples.entries()) {
    if (index % 25 === 24) console.log(`${index + 1} opened, ${problems.length} problems`);
    if (index % 25 === 0) await start(); // a fresh engine now and then, as for a visitor
    seen = [];
    const from = Date.now();
    try {
      await page.getByRole('tab', { name: 'Examples' }).click();
      await show(address);
      await page.getByRole('button', { name: 'Open', exact: true }).click({ timeout: 20000 });
      await page.locator('article.example').waitFor({ state: 'detached', timeout: 20000 });
      const settle = () => page.waitForFunction(() => {
        const busy = document.querySelector('.computing-line, .stale') || [...document.querySelectorAll('.file-cell .hint')].some(e => e.textContent === 'Loading ...') || [...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Running...' || b.textContent.trim() === 'Working...');
        window.quiet = busy ? 0 : (window.quiet || 0) + 1;
        return window.quiet > 5;
      }, null, { timeout: 180000, polling: 100 });
      await settle();
      // cells that wait for Run
      const cells = page.locator('.cell');
      for (let i = 0; i < await cells.count(); i++) {
        const cell = cells.nth(i), run = cell.getByRole('button', { name: 'Run', exact: true });
        if (await run.count() > 0 && await cell.locator('.timing').count() === 0) { await run.click(); await settle(); }
      }
      const state = await page.evaluate(() => ({
        errors: [...document.querySelectorAll('.err, .card-error, .rack-error')].filter(e => e.offsetParent).map(e => e.innerText.trim()).filter(Boolean),
        results: document.querySelectorAll('.cell .timing, main.ask section').length,
        wide: document.documentElement.scrollWidth > innerWidth + 1,
      }));
      for (const error of state.errors) problems.push(`${title}: ${error.slice(0, 200)}`);
      if (state.results === 0) problems.push(`${title}: no result`);
      if (state.wide) problems.push(`${title}: the page scrolls sideways`);
    } catch (error) {
      problems.push(`${title}: ${error.message.split('\n')[0]}`);
      await start();
    }
    for (const message of new Set(seen)) problems.push(`${title}: ${message.slice(0, 200)}`);
    const time = Date.now() - from;
    if (time > slowest.time) slowest = { time, title };
  }
  console.log(`slowest: ${slowest.title}, ${slowest.time} ms`);
  console.log(problems.length === 0 ? 'examples: no problems' : problems.join('\n'));
  await browser.close();
  process.exitCode = problems.length === 0 ? 0 : 1;
})();
