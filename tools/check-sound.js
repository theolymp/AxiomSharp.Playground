// Sound examples in a real browser, against a published playground that is being served:
//   PLAYWRIGHT=<path of playwright-core> node tools/check-sound.js http://127.0.0.1:8000/
// "Try Analyze(piano)" shows its result and, while it runs, that it runs; the equaliser follows its knob while it plays.
// A chain over several cells follows a knob of its first cell while the last one plays, and a control that a rack reads
// without listing it appears and acts.
const assert = require('node:assert');
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');

(async () => {
  const browser = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] });
  try {
    const page = await browser.newPage({ viewport: { width: 1280, height: 900 }, serviceWorkers: 'block' });
    // what the page hands to the audio thread
    await page.addInitScript(() => {
      window.sent = [];
      const post = MessagePort.prototype.postMessage;
      MessagePort.prototype.postMessage = function (message, ...rest) {
        if (message && message.chain) window.sent.push(JSON.stringify(message.chain));
        return post.call(this, message, ...rest);
      };
    });
    await page.goto(process.argv[2] || 'http://127.0.0.1:8000/');
    await page.getByRole('tab', { name: 'Examples' }).click({ timeout: 120000 });
    await page.getByRole('searchbox', { name: 'Search the examples' }).fill('equaliser on a piano');
    let start = Date.now();
    await page.getByText('Equaliser on a piano recording').first().click();
    await page.getByRole('button', { name: 'Open', exact: true }).click();
    const cell = page.locator('.cell').filter({ hasText: 'Rack(' });
    await cell.locator('.computing-line').waitFor({ timeout: 120000 });
    await cell.locator('.live-out svg').waitFor({ timeout: 180000 });
    console.log(`equaliser opened: ${Date.now() - start} ms`);
    assert.match(await cell.locator('.cm-content').textContent(), /Rack\(piano,/);

    await cell.locator('.rack-play').click();
    await page.waitForFunction(() => window.sent.length > 0 && document.querySelector('.rack-view')?.dataset.peak !== undefined,
      null, { timeout: 60000 });
    const curve = await cell.locator('.live-out').innerHTML();
    const sound = await page.evaluate(() => window.sent.at(-1));
    start = Date.now();
    await cell.locator('.controls').getByRole('slider').first().focus();
    await page.keyboard.press('PageDown');
    await page.waitForFunction(old => window.sent.at(-1) !== old, sound, { timeout: 60000 });
    console.log(`knob to new sound: ${Date.now() - start} ms`);
    assert.notStrictEqual(await cell.locator('.live-out').innerHTML(), curve, 'the curve did not change');
    assert.strictEqual(await cell.locator('.rack-play').textContent(), 'Stop', 'the sound stopped');

    start = Date.now();
    await page.getByRole('button', { name: 'Try Analyze(piano)' }).click();
    const analysis = page.locator('.cell').last();
    await analysis.locator('.computing-line').waitFor({ timeout: 10000 });
    console.log(`Analyze shows that it runs: ${Date.now() - start} ms`);
    await analysis.getByText(/Integrated loudness: -?[\d.]+ LUFS/).waitFor({ timeout: 180000 });
    console.log(`Analyze(piano): ${Date.now() - start} ms`);

    const open = async title => {
      await page.getByRole('tab', { name: 'Examples' }).click();
      await page.getByRole('searchbox', { name: 'Search the examples' }).fill(title);
      await page.locator('main a').filter({ has: page.locator('.title', { hasText: new RegExp('^' + title + ' *(interactive|sound|$)') }) }).first().click();
      await page.getByRole('button', { name: 'Open', exact: true }).click();
    };
    const lastSent = () => page.evaluate(() => window.sent.at(-1));
    // turns the first control of a cell and waits until the audio thread gets another chain
    const turn = async (where, index = 0) => {
      const before = await lastSent(), from = Date.now();
      await where.locator('.controls').getByRole('slider').nth(index).focus();
      await page.keyboard.press('PageDown');
      await page.waitForFunction(old => window.sent.at(-1) !== old, before, { timeout: 60000 });
      return Date.now() - from;
    };
    const playing = async cell => {
      await cell.locator('.rack-play').click();
      await cell.locator('.rack-view[data-peak]').waitFor({ timeout: 60000 });
    };

    for (const title of ['Drum bus', 'Studio']) {
      const cells = page.locator('.cell');
      const before = await cells.count();
      start = Date.now();
      await open(title);
      const count = title === 'Studio' ? 4 : 3;
      await page.waitForFunction(([from, n]) => [...document.querySelectorAll('.cell')].slice(from).filter(c => c.querySelector('.rack-play')).length >= n,
        [before, count], { timeout: 180000 });
      console.log(`${title}: ${count} racks after ${Date.now() - start} ms`);
      const racks = cells.filter({ has: page.locator('.rack-play') });
      const total = await racks.count();
      const last = racks.nth(total - 1), first = racks.nth(total - count);
      start = Date.now();
      await playing(last);
      console.log(`${title}: playing ${Date.now() - start} ms after Play`);
      assert.strictEqual(await last.locator('.rack-stage').count() >= count, true, 'the signal path is incomplete');
      console.log(`${title}: knob of the first cell to new sound of the last: ${await turn(first)} ms`);
      assert.strictEqual(await last.locator('.rack-play').textContent(), 'Stop', 'the sound stopped');
      const stage = last.locator('.rack-stage').first();
      const sound = await lastSent();
      await stage.click();
      assert.strictEqual(await stage.getAttribute('aria-pressed'), 'false');
      await page.waitForFunction(old => window.sent.at(-1) !== old, sound, { timeout: 10000 });
      await last.locator('.rack-play').click();
      if (title === 'Studio') {
        // the two long cells wait for their Run button
        const export_ = cells.nth(await cells.count() - 2), analysis = cells.last();
        start = Date.now();
        await export_.getByRole('button', { name: 'Run', exact: true }).click();
        await export_.locator('.clip-save').waitFor({ state: 'attached', timeout: 180000 });
        console.log(`Studio: WAV of the whole chain ${Date.now() - start} ms`);
        start = Date.now();
        await analysis.getByRole('button', { name: 'Run', exact: true }).click();
        await analysis.getByText(/Integrated loudness/).waitFor({ timeout: 180000 });
        console.log(`Studio: analysis of the whole chain ${Date.now() - start} ms`);
      }
    }

    // a control that the rack reads without listing it
    await open('The harmonics of a computed tune');
    await page.waitForTimeout(1000);
    await page.waitForFunction(() => ![...document.querySelectorAll('.cell button')].some(b => b.textContent.trim() === 'Running...'),
      null, { timeout: 180000 });
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await page.getByRole('button', { name: 'Code', exact: true }).click();
    const own = page.locator('.cell').last();
    await own.locator('.cm-content').click();
    await page.keyboard.insertText('var gain = Knob("Gain", -18, 18, 12, unit: "dB"); var freq = Knob("Freq", 1, 20000, 12, unit: "Hz");\n' +
      'Rack(tones, gain, v => [EqualizerBand.BandPass(v.Exact(freq), v.Exact(gain))])');
    start = Date.now();
    await own.getByRole('button', { name: 'Run', exact: true }).click();
    await own.locator('.rack-play').waitFor({ timeout: 180000 });
    console.log(`own cell with a rack: ${Date.now() - start} ms`);
    assert.strictEqual(await own.locator('.controls').getByRole('slider').count(), 2, 'both controls should appear');
    await playing(own);
    console.log(`Gain to new sound: ${await turn(own, 0)} ms, Freq to new sound: ${await turn(own, 1)} ms`);
    console.log('ok');
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error.message); process.exit(1); });
