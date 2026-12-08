const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const {pathToFileURL} = require('node:url');
const {chromium} = require('../Orange3DTool/Web/playwright-runtime.cjs');

(async () => {
  const root = process.env.OZL_TEST_WEB_ROOT || path.join(__dirname, '../Orange3DTool/Web');
  const url = pathToFileURL(path.join(root, 'index.html'));
  url.search = new URLSearchParams({preview: '1', page: 'components'});
  const browser = await chromium.launch({headless: true});
  try {
    const page = await browser.newPage({viewport: {width: 1200, height: 850}});
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    await page.goto(url.href);
    await page.waitForFunction(() => {
      const model = window.orange?.launchConfigurationUi?.model;
      return Boolean(model?.error || model?.cover && document.querySelector('[data-card]'));
    }, null, {timeout: 6000});
    const state = await page.evaluate(() => ({
      error: orange.launchConfigurationUi.model.error,
      cards: Array.from(document.querySelectorAll('[data-card]'), card => card.dataset.card),
      text: document.body.innerText,
    }));
    assert.equal(state.error, '');
    assert.deepEqual(errors, []);
    assert.doesNotMatch(state.text, /Cannot read properties|配置回复不匹配/);
    assert.deepEqual(state.cards, ['buddy', 'viewpoint', 'shelves', 'weather', 'models', 'chinese', 'trees']);
    if (process.env.OZL_TEST_ARTIFACT_ROOT) {
      const directory = path.resolve(process.env.OZL_TEST_ARTIFACT_ROOT);
      await fs.mkdir(directory, {recursive: true});
      await page.screenshot({path: path.join(directory, 'offline-preview.png'), animations: 'disabled'});
      await fs.writeFile(path.join(directory, 'offline-preview.json'), JSON.stringify(state, null, 2));
    }
    console.log('PASS built-in offline component preview renders both frameworks and all five 3D cards');
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
