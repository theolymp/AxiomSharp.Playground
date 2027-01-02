// Opens every example at phone width and turns each of its knobs, sliders and choices
// (number fields get their lowest and highest value typed) to both ends, then all of them together.
// Reports errors, values that are not numbers, results that stay away, pages that scroll sideways and slow answers.
// Usage: PLAYWRIGHT=<path of playwright-core> node tools/check-knobs.js <address> [part of a title]
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');
const SLOW = 400; // ms from the movement to the new picture

(async () => {
  const root = (process.argv[2] || 'http://127.0.0.1:8000/').replace(/#.*$/, ''), wanted = (process.argv[3] || '').toLowerCase();
  const browser = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] });
  const context = await browser.newContext({ viewport: { width: 390, height: 844 }, hasTouch: true });
  const problems = [], slow = [];
  let page, seen = [], turned = 0, panels = 0;
  const start = async () => {
    await page?.close();
    page = await context.newPage();
    page.on('pageerror', error => seen.push(`page error: ${error.message}`));
    page.on('console', message => { if (message.type() === 'error') seen.push(`console: ${message.text()}`); });
    page.on('dialog', dialog => dialog.accept());
    await page.goto(root);
    await page.getByRole('tab', { name: 'Examples' }).click({ timeout: 120000 });
  };
  const links = () => page.locator('main a[href*="#"]').evaluateAll(all => all.map(a => a.href).filter(address => !address.includes('?')));
  const show = async address => {
    await page.evaluate(to => { location.hash = to; }, address.slice(address.indexOf('#')));
    await page.waitForTimeout(150);
  };
  const empty = async () => {
    await page.keyboard.press('Control+k');
    await page.locator('#command-search input').first().fill('Start an empty notebook');
    await page.waitForTimeout(150);
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => document.querySelectorAll('.live-out, .controls').length === 0, null, { timeout: 20000 });
  };
  const settle = () => page.waitForFunction(() => {
    const busy = document.querySelector('.computing-line, .stale, [aria-busy="true"]');
    window.quiet = busy ? 0 : (window.quiet || 0) + 1;
    return window.quiet > 3;
  }, null, { timeout: 60000, polling: 50 });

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

  for (const [index, { address, title }] of examples.entries()) {
    if (index % 50 === 49) console.log(`${index + 1} opened, ${panels} with controls, ${problems.length} problems`);
    if (index % 25 === 0) await start();
    seen = [];
    const report = text => { const line = `${title}: ${text}`; if (!problems.includes(line)) problems.push(line); };
    const inspect = async where => {
      await settle();
      const state = await page.evaluate(() => {
        const out = [...document.querySelectorAll('.live-out')], text = out.map(e => e.innerText).join('\n');
        return {
          errors: [...document.querySelectorAll('.err, .card-error, .rack-error, .control-error')].filter(e => e.offsetParent).map(e => e.innerText.trim()).filter(Boolean),
          odd: text.match(/.*(\bNaN\b|∞|\bInfinity\b).*/)?.[0], path: out.some(e => /NaN|Infinity/.test([...e.querySelectorAll('path, line, circle')].map(p => p.outerHTML).join(''))),
          empty: out.some(e => e.childElementCount === 0),
          latency: Math.max(0, ...out.map(e => Number(e.dataset.latency) || 0)),
          wide: document.documentElement.scrollWidth - innerWidth,
        };
      });
      for (const error of state.errors) report(`${where}: ${error.slice(0, 200)}`);
      if (state.odd) report(`${where}: "${state.odd.slice(0, 120)}"`);
      if (state.path) report(`${where}: a drawn shape has a coordinate that is no number`);
      if (state.empty) report(`${where}: empty result`);
      if (state.wide > 1) report(`scrolls sideways by ${state.wide} px at phone width`);
      if (state.latency > SLOW) slow.push({ title, where, ms: state.latency });
    };
    try {
      await empty(); // Open appends to the notebook: without this the knobs of earlier examples would be turned as well
      await page.getByRole('tab', { name: 'Examples' }).click();
      await show(address);
      await page.getByRole('button', { name: 'Open', exact: true }).click({ timeout: 20000 });
      await page.locator('article.example').waitFor({ state: 'detached', timeout: 20000 });
      const ready = () => page.waitForFunction(() => {
        const cells = [...document.querySelectorAll('.cell:not(.file-cell)')];
        const waits = cells.some(c => !c.querySelector('.timing, .err') && !/\/\/ press Run/.test(c.querySelector('textarea')?.value ?? c.innerText));
        const busy = waits || document.querySelector('.computing-line, .stale, [aria-busy="true"]') || [...document.querySelectorAll('.file-cell .hint')].some(e => e.textContent === 'Loading ...');
        window.quiet = busy ? 0 : (window.quiet || 0) + 1;
        return window.quiet > 5;
      }, null, { timeout: 180000, polling: 100 });
      await ready();
      const cells = page.locator('.cell:not(.file-cell)'); // cells that wait for Run
      for (let i = 0; i < await cells.count(); i++) {
        const run = cells.nth(i).getByRole('button', { name: 'Run', exact: true });
        if (await run.count() > 0 && await cells.nth(i).locator('.timing, .err').count() === 0) { await run.click(); await ready(); }
      }
      await inspect('at the start');
      const controls = page.locator('.controls [role="slider"], .controls input[type="range"], .live-slider input[type="range"], .controls [role="radiogroup"], .controls [role="switch"], .controls input.number-input');
      const count = await controls.count();
      if (count > 0) panels++;
      else if (await page.evaluate(() => [...document.querySelectorAll('.cell')].some(c => /\b(Knob|Slider|Choice|Switch|Number|Amount)\(/.test(c.querySelector('textarea')?.value ?? c.innerText)))) report('the code has knobs, the page has none');
      const move = async (i, end) => {
        const control = controls.nth(i), role = await control.getAttribute('role');
        await page.evaluate(() => document.querySelectorAll('.live-out').forEach(e => delete e.dataset.latency));
        if (await control.evaluate(e => e.matches('.number-input'))) {
          // the title says what is allowed: "Allowed: 2 to 60 m" or "Allowed: at least 0 EUR"
          const limits = (await control.getAttribute('title')).match(/^Allowed: ≈?(-?[\d .]*\d) to ≈?(-?[\d .]*\d)/);
          if (limits) { await control.fill(limits[end === 'Home' ? 1 : 2]); await control.press('Enter'); }
          else await control.press(end === 'Home' ? 'Shift+ArrowDown' : 'Shift+ArrowUp');
        }
        else if (role === 'radiogroup') await control.getByRole('radio')[end === 'Home' ? 'first' : 'last']().click();
        else if (role === 'switch') await control.click();
        else { await control.focus(); await page.keyboard.press(end); }
        await page.waitForTimeout(60);
        turned++;
      };
      const name = i => controls.nth(i).evaluate(e => e.getAttribute('aria-label') || e.labels?.[0]?.innerText || '?');
      for (let i = 0; i < count; i++) {
        const before = await controls.nth(i).evaluate(e => e.value ?? e.getAttribute('aria-valuenow'));
        for (const end of ['Home', 'End']) { await move(i, end); await inspect(`${await name(i)} ${end === 'Home' ? 'lowest' : 'highest'}`); }
        // back to the start: a dial knows it, a slider gets its old position
        if (await controls.nth(i).evaluate(e => e.matches('.number-input'))) { await controls.nth(i).fill(before); await controls.nth(i).press('Enter'); }
        else await controls.nth(i).evaluate((e, value) => {
          if (e.matches('input')) { e.value = value; e.dispatchEvent(new Event('input', { bubbles: true })); } else e.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
        }, before);
      }
      if (count > 1) for (const end of ['Home', 'End']) {
        for (let i = 0; i < count; i++) await move(i, end);
        await inspect(`everything ${end === 'Home' ? 'lowest' : 'highest'}`);
      }
    } catch (error) {
      report(error.message.split('\n')[0]);
      await start();
    }
    for (const message of new Set(seen)) report(message.slice(0, 200));
  }
  console.log(`${examples.length} examples, ${panels} with controls, ${turned} movements`);
  for (const s of slow.sort((a, b) => b.ms - a.ms).slice(0, 80)) console.log(`slow: ${s.title}, ${s.where}: ${s.ms} ms`);
  console.log(problems.length === 0 ? 'knobs: no problems' : problems.join('\n'));
  await browser.close();
  process.exitCode = problems.length === 0 ? 0 : 1;
})();
