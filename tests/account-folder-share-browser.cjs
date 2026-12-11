const fs = require('node:fs');
const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { chromium } = require(require.resolve('playwright', {
  paths: ['C:/Users/tatsa/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules']
}));

// Run against the isolated account-share-smoke fixture on port 5307.
const base = 'http://127.0.0.1:5307';
const fixture = process.env.WEBGALLERY_SHARE_FIXTURE || 'App_Data/account-share-smoke';
const suffix = randomUUID().slice(0, 8);
const password = `Test-${randomUUID()}-A1!`;
const csrf = page => page.locator('input[name="__RequestVerificationToken"]').first().inputValue();

async function login(page, user, secret) {
  await page.goto(base + '/Account/Login');
  await page.locator('[name=UserName]').fill(user);
  await page.locator('[name=Password]').fill(secret);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.waitForURL(url => !url.pathname.endsWith('/Login'));
}

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  try {
    const owner = await browser.newPage();
    const recipient = await browser.newPage();
    const other = await browser.newPage();
    const errors = [];
    for (const page of [owner, recipient, other]) page.on('pageerror', error => errors.push(error.message));
    const bootstrap = fs.readFileSync(fixture + '/bootstrap-admin.txt', 'utf8').match(/Password: (.+)/)[1].trim();
    await login(owner, 'admin', bootstrap);
    await owner.locator('[name=CurrentPassword]').fill(bootstrap);
    await owner.locator('[name=NewPassword]').fill(password);
    await owner.locator('[name=ConfirmPassword]').fill(password);
    await owner.getByRole('button', { name: 'Change password', exact: true }).click();
    await owner.waitForSelector('[data-write-path]');
    const root = await owner.locator('[data-write-path]').getAttribute('data-write-path');
    const ownerToken = await csrf(owner);
    const alice = 'alice-' + suffix;
    const bob = 'bob-' + suffix;
    for (const user of [alice, bob]) {
      const response = await owner.request.post(base + '/Admin/CreateUser', {
        headers: { RequestVerificationToken: ownerToken },
        form: { userName: user, displayName: user, password, requirePasswordChange: 'false' }
      });
      assert(response.ok());
    }

    const first = 'first-' + suffix;
    const second = 'second-' + suffix;
    const outside = 'outside-' + suffix;
    const bulkPrefix = 'bulk-' + suffix + '-';
    const bulkCount = 1100;
    for (const name of [first, second, outside]) {
      fs.mkdirSync(`${fixture}/content/${name}`);
      fs.writeFileSync(`${fixture}/content/${name}/sample.txt`, name);
    }
    // A 2×2, 24-bit BMP gives the cover path a real image to resize.
    const cover = Buffer.alloc(70);
    cover.write('BM');
    cover.writeUInt32LE(cover.length, 2);
    cover.writeUInt32LE(54, 10);
    cover.writeUInt32LE(40, 14);
    cover.writeInt32LE(2, 18);
    cover.writeInt32LE(2, 22);
    cover.writeUInt16LE(1, 26);
    cover.writeUInt16LE(24, 28);
    cover.fill(180, 54);
    fs.writeFileSync(`${fixture}/content/${first}/cover.bmp`, cover);
    for (let i = 0; i < bulkCount; i++) fs.mkdirSync(`${fixture}/content/${bulkPrefix}${i}`);
    await owner.reload();
    await owner.getByRole('button', { name: 'Share', exact: true }).click();
    await owner.getByRole('link', { name: 'Share folders with users' }).click();
    await owner.locator('[name=recipientId]').selectOption({ label: `${alice} (${alice})` });
    await owner.getByText('Select one or more folders.', { exact: true }).waitFor();
    await owner.getByLabel(first, { exact: true }).check();
    await owner.getByLabel(second, { exact: true }).check();
    await owner.locator('input[name=folders]').evaluateAll((inputs, prefix) => {
      for (const input of inputs) if (input.value.split('/').at(-1).startsWith(prefix)) input.click();
    }, bulkPrefix);
    await owner.getByText(`${bulkCount + 2} selected`, { exact: true }).waitFor();
    await owner.getByRole('button', { name: 'Share selected folders' }).click();
    await owner.getByText(`Shared ${bulkCount + 2} folder(s).`, { exact: true }).waitFor();

    await login(recipient, alice, password);
    await recipient.getByRole('link', { name: 'Shared Folders', exact: true }).click();
    const grid = recipient.locator('.shared-folder-grid');
    await grid.getByText(second, { exact: true }).waitFor();
    assert.equal(await grid.getByRole('link', { name: new RegExp('^' + bulkPrefix) }).count(), bulkCount);
    assert.equal(await grid.evaluate(node => getComputedStyle(node).display), 'grid');
    await recipient.setViewportSize({ width: 1434, height: 900 });
    const layout = await grid.evaluate(node => ({
      width: node.clientWidth,
      containerWidth: node.closest('.shared-folder-library').clientWidth,
      columns: getComputedStyle(node).gridTemplateColumns.split(' ').length,
      cardWidth: node.firstElementChild.clientWidth
    }));
    assert.equal(layout.width, layout.containerWidth);
    assert.equal(layout.columns, 4);
    assert(layout.cardWidth >= 230);
    const search = recipient.getByRole('searchbox', { name: 'Search shared folders' });
    const visibleCards = grid.locator('.shared-folder-card:not([hidden])');
    await search.fill(first);
    assert.equal(await visibleCards.count(), 1);
    const sharingOwner = await visibleCards.first().getAttribute('data-owner');
    await search.fill(sharingOwner);
    assert.equal(await visibleCards.count(), bulkCount + 2);
    await recipient.getByLabel('Filter by permission').selectOption('edit');
    await recipient.getByText('No matching folders', { exact: true }).waitFor();
    await recipient.getByRole('button', { name: 'Clear filters' }).click();
    assert.equal(await visibleCards.count(), bulkCount + 2);
    await recipient.getByLabel('Sort shared folders').selectOption('name-desc');
    assert.equal(await visibleCards.first().getAttribute('data-name'), second);
    await recipient.getByRole('button', { name: 'List', exact: true }).click();
    assert.equal(await grid.evaluate(node => getComputedStyle(node).display), 'flex');
    await recipient.getByRole('button', { name: 'Grid', exact: true }).click();
    await recipient.getByRole('button', { name: 'Show fewer items per row' }).click();
    assert.equal(await grid.evaluate(node => getComputedStyle(node).gridTemplateColumns.split(' ').length), 3);
    await recipient.setViewportSize({ width: 390, height: 850 });
    assert(await grid.evaluate(node => node.getBoundingClientRect().right <= innerWidth));
    await recipient.setViewportSize({ width: 1434, height: 900 });
    const incoming = grid.getByRole('link').filter({ has: recipient.getByText(first, { exact: true }) });
    await incoming.scrollIntoViewIfNeeded();
    const image = incoming.locator('img.thumbnail-loaded');
    await image.waitFor();
    assert(await image.evaluate(node => node.naturalWidth > 0));
    const coverUrl = new URL(await image.getAttribute('data-thumbnail-src'), base).href;
    const emptyCard = grid.getByRole('link').filter({ has: recipient.getByText(second, { exact: true }) });
    assert(await emptyCard.locator('.folder-shape').isVisible());
    const sharedUrl = new URL(await incoming.getAttribute('href'), base);
    const grant = sharedUrl.searchParams.get('token');
    assert(grant);
    await incoming.click();
    await recipient.locator('[data-account-share]').waitFor();
    assert.equal(await recipient.locator('[data-write-path]').count(), 0);
    const filePath = root + '/' + first + '/sample.txt';
    const download = path => base + '/Gallery/Download?' + new URLSearchParams({ mode: 'account', token: grant, path });
    const file = await recipient.request.get(download(filePath));
    assert.equal(await file.text(), first);
    assert.match(file.headers()['cache-control'], /no-store/);
    assert.equal((await recipient.request.get(download(root + '/' + outside + '/sample.txt'))).status(), 404);
    assert.equal((await recipient.request.get(download(root + '/' + first + '/%2e%2e/' + outside + '/sample.txt'))).status(), 404);
    const anonymous = await browser.newContext();
    assert.equal((await anonymous.request.get(download(filePath))).status(), 404);
    await anonymous.close();
    await login(other, bob, password);
    assert.equal((await other.request.get(sharedUrl.href)).status(), 404);
    assert.equal((await other.request.get(download(filePath))).status(), 404);
    assert.equal((await other.request.get(coverUrl)).status(), 404);
    const filesPost = async (action, data, query = {}) => recipient.request.post(base + '/Files/' + action + '?' + new URLSearchParams(query), {
      headers: { RequestVerificationToken: await csrf(recipient) }, data
    });
    const sharedPath = root + '/' + first;
    assert.equal((await filesPost('CreateFolder', { path: sharedPath, name: 'forged' }, { shareId: grant })).status(), 403);

    await owner.goto(base + '/SharedFolders/Create');
    const recipientId = await owner.locator('[name=recipientId] option').filter({ hasText: alice }).getAttribute('value');
    const receiverSelect = owner.locator('[name=recipientId]');
    const existingChoice = owner.locator(`input[name=folders][value="${sharedPath}"]`);
    await receiverSelect.selectOption(recipientId);
    await owner.getByRole('checkbox', { name: first + ' · Already shared (Read-only)', exact: true }).waitFor();
    assert(await existingChoice.isChecked());
    assert(await existingChoice.isDisabled());
    assert(await owner.getByRole('button', { name: 'Share selected folders' }).isDisabled());
    await receiverSelect.selectOption({ label: `${bob} (${bob})` });
    await owner.getByRole('checkbox', { name: first, exact: true }).waitFor();
    assert(!(await existingChoice.isChecked()));
    assert(!(await existingChoice.isDisabled()));

    await owner.goto(base + '/SharedFolders');
    const outgoing = owner.locator('.share-entry').filter({ has: owner.getByText(first, { exact: true }) });
    async function setPermission(permission) {
      const toEdit = permission === 'edit';
      await outgoing.getByRole('button', { name: toEdit ? 'Switch to Edit' : 'Switch to Read-only' }).click();
      await outgoing.getByRole('button', { name: toEdit ? 'Switch to Read-only' : 'Switch to Edit' }).waitFor();
    }
    await setPermission('edit');
    const duplicate = await owner.request.post(base + '/SharedFolders/Create', {
      headers: { RequestVerificationToken: ownerToken },
      form: { folders: sharedPath, recipientId, permission: 'read' }
    });
    assert((await duplicate.text()).includes('These folders are already shared with this account.'));
    await recipient.reload();
    await recipient.locator('[data-file-action="create"]').click();
    await recipient.getByRole('textbox', { name: 'Folder name' }).fill('destination');
    await recipient.getByRole('button', { name: 'Create folder', exact: true }).click();
    await recipient.getByRole('link', { name: /destination/ }).waitFor();
    const scopedFolders = await recipient.request.get(base + '/Files/Folders?shareId=' + grant);
    assert.equal((await scopedFolders.json()).root, sharedPath);
    assert.equal((await filesPost('Move', { destination: root + '/' + outside, paths: [filePath] }, { shareId: grant })).status(), 403);
    assert.equal((await filesPost('Move', { destination: sharedPath + '/destination', paths: [sharedPath] }, { shareId: grant })).status(), 400);
    assert((await filesPost('Move', { destination: sharedPath + '/destination', paths: [filePath] }, { shareId: grant })).ok());
    assert(fs.existsSync(`${fixture}/content/${first}/destination/sample.txt`));
    const upload = await filesPost('Start', { path: sharedPath, relativePath: 'upload.txt', size: 0 }, { shareId: grant });
    assert(upload.ok());
    const { id } = await upload.json();
    assert((await filesPost('Complete', {}, { id })).ok());
    assert(fs.existsSync(`${fixture}/content/${first}/upload.txt`));

    const pendingResponse = await filesPost('Start', { path: sharedPath, relativePath: 'pending.txt', size: 0 }, { shareId: grant });
    assert(pendingResponse.ok());
    const pending = await pendingResponse.json();
    await setPermission('read');
    assert.equal((await filesPost('Complete', {}, { id: pending.id })).status(), 403);
    assert(!fs.existsSync(`${fixture}/content/${first}/pending.txt`));
    const revoke = await owner.request.post(base + '/SharedFolders/Revoke', {
      headers: { RequestVerificationToken: ownerToken }, form: { id: grant }
    });
    assert(revoke.ok());
    assert.equal((await recipient.request.get(sharedUrl.href)).status(), 404);
    assert.equal((await recipient.request.get(download(sharedPath + '/upload.txt'))).status(), 404);
    assert.equal((await recipient.request.get(coverUrl)).status(), 404);
    assert.deepEqual(errors, []);
    console.log('PASS 1,102 shared folders, full-width responsive grid, search/filter/sort, density and List view, decoded cover and scoped access');
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
