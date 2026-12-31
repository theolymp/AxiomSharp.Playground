// The animation player in a real browser, against a published playground that is being served:
//   PLAYWRIGHT=<path of playwright-core> node tools/check-animation.js http://127.0.0.1:8000/ [folder for screenshots]
// Play moves, pause holds, the scrubber and the keys jump to the right frame, a knob keeps the time, reduced motion starts
// paused and a narrow page does not scroll sideways.
const assert = require('node:assert');
const path = require('node:path');
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');

const swing = 'Animate(4, t =>\n[Rod((0, 0), (Math.Sin(t), -Math.Cos(t))), Mass((Math.Sin(t), -Math.Cos(t))), Curve("height", -Math.Cos(t))], title: "swing")';
const knob = 'var wide = Knob("width", 1, 3, 1, step: 1);\nLive(wide, v => Animate(4, t => [Mass((v[wide] * Math.Sin(t), 0))]))';

(async () => {
  const address = process.argv[2] || 'http://127.0.0.1:8000/', shots = process.argv[3];
  const browser = await chromium.launch();
  const errors = [];
  const open = async (options = {}) => {
    const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, ...options });
    const page = await context.newPage();
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
    await page.goto(address);
    await page.getByRole('tab', { name: 'Notebook' }).click({ timeout: 120000 });
    return page;
  };
  const add = async (page, code) => {
    const before = await page.locator('.cell').count();
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await page.getByRole('button', { name: 'Code', exact: true }).click();
    const cell = page.locator('.cell').nth(before);
    await cell.locator('.cm-content').click();
    await page.keyboard.insertText(code);
    await cell.getByRole('button', { name: 'Run', exact: true }).click();
    await cell.locator('.anim-scene').waitFor({ timeout: 180000 });
    return cell;
  };
  const state = cell => cell.locator('.anim-host').evaluate(host => window.axiomAnimation.state(host));
  const near = (actual, expected, what) => assert.ok(Math.abs(actual - expected) < 1e-5, `${what}: ${actual}, expected ${expected}`);
  const shot = async (cell, name) => { if (shots) await cell.screenshot({ path: path.join(shots, name + '.png') }); };
  try {
    let page = await open();
    const cell = await add(page, swing);
    const first = await state(cell);
    assert.deepStrictEqual([first.playing, first.frames], [true, 241]);
    await page.waitForTimeout(600);
    const later = await state(cell);
    assert.ok(later.time > first.time + 0.3 && later.time < first.time + 2, `playing should move time: ${first.time} -> ${later.time}`);

    await cell.getByRole('button', { name: 'Pause' }).click();
    const paused = (await state(cell)).time;
    await page.waitForTimeout(400);
    assert.strictEqual((await state(cell)).time, paused, 'pause should hold');

    // frame 90 is t = 1.5: the rod ends at (sin t, -cos t), the mass sits there, the curve holds -cos t
    await cell.locator('.anim-scrubber').fill('90');
    let now = await state(cell);
    assert.strictEqual(now.frame, 90);
    near(now.values[2], Math.sin(1.5), 'rod x');
    near(now.values[5], -Math.cos(1.5), 'mass y');
    near(now.values[6], -Math.cos(1.5), 'curve');
    assert.match(await cell.locator('.anim-time').textContent(), /1\.50 s/);

    const key = async (name, frame) => {
      await page.keyboard.press(name);
      assert.strictEqual((await state(cell)).frame, frame, name);
    };
    await cell.locator('.anim').focus();
    await key('ArrowRight', 91);
    await key('ArrowLeft', 90);
    await key('Home', 0);
    await key('End', 240);
    await page.keyboard.press('Space');
    await page.waitForTimeout(300);
    now = await state(cell);
    assert.ok(now.playing && now.time > 0 && now.time < 2, `space at the end starts again: ${now.time}`);
    await page.keyboard.press('Space');
    assert.strictEqual((await state(cell)).playing, false);

    // the step buttons, and the loop wraps around
    await cell.getByRole('button', { name: 'One frame back' }).click();
    await cell.locator('.anim-scrubber').fill('236');
    await cell.locator('.anim-speed').selectOption('0.5');
    await cell.getByRole('button', { name: 'Play' }).click();
    await page.waitForTimeout(500);
    now = await state(cell);
    assert.ok(now.time < 1, `the loop should wrap: ${now.time}`);
    const draws = [];
    for (let i = 0; i < 20; i++) { await page.waitForTimeout(50); draws.push((await state(cell)).drawMs); }
    console.log(`draw time per frame: ${(draws.reduce((a, b) => a + b) / draws.length).toFixed(2)} ms`);
    await cell.getByRole('button', { name: 'Pause' }).click();
    await cell.locator('.anim-scrubber').fill('100');
    await shot(cell, 'light');
    await page.emulateMedia({ colorScheme: 'dark' });
    await shot(cell, 'dark');
    await page.emulateMedia({ colorScheme: 'light', media: 'print' });
    assert.ok(await cell.locator('.anim-still svg').isVisible(), 'print shows the still picture');
    assert.ok(!(await cell.locator('.anim-scene').isVisible()), 'print hides the player');
    await page.context().close();

    // a knob computes the run again; time and play state stay
    page = await open();
    const live = await add(page, knob);
    await live.getByRole('button', { name: 'Pause' }).click();
    await live.locator('.anim-scrubber').fill('90');
    near((await state(live)).values[0], Math.sin(1.5), 'mass x');
    const dial = live.locator('.controls').getByRole('slider').first();
    await dial.scrollIntoViewIfNeeded();
    const box = await dial.boundingBox();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width / 2, box.y - 300, { steps: 5 });
    await page.waitForFunction(() => window.axiomAnimation.state(document.querySelector('.anim-host')).values[0] > 2, null, { timeout: 60000 });
    now = await state(live);
    assert.ok(now.ghost, 'the previous run stays while the knob is held');
    await shot(live, 'held');
    await page.mouse.up();
    now = await state(live);
    assert.deepStrictEqual([now.ghost, now.playing, now.frame], [false, false, 90]);
    near(now.values[0], 3 * Math.sin(1.5), 'mass x after the knob');

    // several animations on one page all wait
    const second = await add(page, swing);
    assert.strictEqual((await state(second)).playing, false);
    await second.getByRole('button', { name: 'Play' }).click();
    await live.getByRole('button', { name: 'Play' }).click();
    assert.deepStrictEqual([(await state(live)).playing, (await state(second)).playing], [true, false], 'only one plays');
    await page.context().close();

    page = await open({ reducedMotion: 'reduce' });
    const still = await add(page, swing);
    assert.deepStrictEqual([(await state(still)).playing, (await state(still)).time], [false, 0], 'reduced motion starts paused');
    await page.context().close();

    page = await open({ viewport: { width: 390, height: 800 }, deviceScaleFactor: 3 });
    const narrow = await add(page, swing);
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'the narrow page scrolls sideways');
    await shot(narrow, 'narrow');
    assert.deepStrictEqual(errors, []);
    console.log('ok');
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error.message); process.exit(1); });
