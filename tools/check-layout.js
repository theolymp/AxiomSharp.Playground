// Opens every tab of a published playground at three widths, light and dark, and reports broken layouts:
// text squeezed into a narrow column, buttons much taller than their text, content wider than the page, page errors.
// Usage: PLAYWRIGHT=<path of playwright-core> node tools/check-layout.js <url> [folder for screenshots]
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright-core');
const [url, folder] = process.argv.slice(2);
(async () => {
  const browser = await chromium.launch();
  const problems = [];
  for (const colorScheme of ['light', 'dark'])
    for (const width of [360, 1000, 1920]) {
      const page = await browser.newPage({ viewport: { width, height: 900 }, colorScheme });
      page.on('pageerror', e => problems.push(`${colorScheme} ${width}: ${e.message}`));
      await page.goto(url);
      for (const tab of ['Ask', 'Notebook', 'Examples']) {
        await page.getByRole('tab', { name: tab }).click();
        if (tab === 'Notebook') await page.waitForSelector('.result-value', { timeout: 90000 });
        await page.waitForTimeout(800);
        const found = await page.evaluate(() => {
          const out = [];
          const name = e => `${e.tagName.toLowerCase()}.${e.className} "${e.textContent.trim().slice(0, 30)}"`;
          for (const e of document.querySelectorAll('main button, main summary, header button')) {
            const r = e.getBoundingClientRect();
            if (r.width === 0 || e.querySelector('img, svg') || e.matches('.feature')) continue;
            if (e.textContent.trim().length > 3 && (r.width < 24 || (r.height > 90 && r.height > r.width))) out.push(`squeezed ${name(e)} ${Math.round(r.width)}x${Math.round(r.height)}`);
          }
          const d = document.documentElement;
          if (d.scrollWidth > d.clientWidth + 1) out.push(`page wider than the window: ${d.scrollWidth}`);
          return out;
        });
        problems.push(...found.map(f => `${colorScheme} ${width} ${tab}: ${f}`));
        if (folder) await page.screenshot({ path: `${folder}/layout-${tab.toLowerCase()}-${width}-${colorScheme}.png` });
      }
      await page.close();
    }
  await browser.close();
  console.log(problems.length ? problems.join('\n') : 'layout: no problems');
  process.exit(problems.length ? 1 : 0);
})();
