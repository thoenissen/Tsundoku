// Checks the durable outbox in Chromium against a stubbed API.
//
//   dotnet publish src/Tsundoku.Client -c Release -o <folder>
//   node squad/work/durable-outbox/chromium/check.js <folder>/wwwroot <folder for the screenshots> [scenario ...]
//
// Scenarios: 1 2 3 4 5 layout; all of them by default. The exit code is 1 if a check fails.
'use strict';

const crypto = require('crypto');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');
const { chromium } = require('playwright');

const [source, output, ...selected] = process.argv.slice(2);
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm', '.svg': 'image/svg+xml', '.png': 'image/png', '.webmanifest': 'application/manifest+json' };
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');
const failures = [];
let scenario = '';

const sleep = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));

function check(name, condition, detail = '') {
    console.log(`${condition ? 'ok  ' : 'FAIL'} [${scenario}] ${name}${detail === '' ? '' : ` (${detail})`}`);

    if (!condition) {
        failures.push(`[${scenario}] ${name} (${detail})`);
    }
}

async function until(name, condition, timeout = 20000) {
    const deadline = Date.now() + timeout;

    while (Date.now() < deadline) {
        if (await condition()) {
            return check(name, true);
        }

        await sleep(50);
    }

    check(name, false, 'timeout');
}

function isbn(number) {
    const digits = `978355${String(number).padStart(6, '0')}`;
    const sum = [...digits].reduce((total, digit, index) => total + Number(digit) * (index % 2 === 0 ? 1 : 3), 0);

    return digits + (10 - sum % 10) % 10;
}

const id = (kind, number) => `019b0000-0000-7000-8${String(kind).padStart(3, '0')}-${String(number).padStart(12, '0')}`;

// ---------------------------------------------------------------------------------------------------------------- Stubbed server

class Stub {
    constructor(root) {
        this.root = root;
        this.version = '';
        this.server = http.createServer((request, response) => this.handle(request, response));
        this.reset('en');
    }

    reset(culture, displayName = 'Alice') {
        this.sequence = 1;
        this.applied = new Set();
        this.covers = new Map();
        this.log = [];
        this.user = { id: id(1, 1), displayName, culture };
        // Every handler returns what happens to a request: 'ok', 'drop' (nothing arrives), 'lose' (applied, but no answer) or a status code.
        this.onCommands = () => 'ok';
        this.onChanges = () => 'ok';
        this.onCover = () => 'ok';
        this.onEverything = () => 'ok';
        this.reject = () => null;
        this.entities = { series: [], editions: [], volumes: [], orders: [], orderItems: [], readingProgress: [], volumeReadOverrides: [], unresolvedScans: [], users: [] };
        this.add('users', { id: this.user.id, displayName });
    }

    add(kind, entity) {
        this.entities[kind].push({ version: 1, isDeleted: false, ...entity, changed: ++this.sequence });

        return entity;
    }

    find(entityId) {
        return Object.values(this.entities).flat().find(entity => entity.id === entityId);
    }

    get commands() {
        return this.log.filter(entry => entry.commands).flatMap(entry => entry.commands);
    }

    uploads(coverId) {
        return this.log.filter(entry => entry.method === 'PUT' && (coverId === undefined || entry.path.endsWith(coverId)));
    }

    execute(command) {
        const result = (status, error = null) => ({ commandId: command.commandId, status, error });

        if (this.applied.has(command.commandId)) {
            return result('Duplicate');
        }

        const error = this.reject(command);

        if (error) {
            return result('Rejected', error);
        }

        const type = command.$type;
        let entity = this.find(command.entityId);

        if (type === 'CreateUnresolvedScan') {
            this.add('unresolvedScans', { id: command.entityId, isbn: command.isbn, scannedAt: command.scannedAt });
        } else if (type === 'CreateVolume') {
            this.add('volumes', { id: command.entityId, editionId: command.editionId, number: command.number, isbn: command.isbn, label: command.label, status: 'NotOwned' });
        } else if (!entity) {
            return result('Rejected', 'NotFound');
        } else if (entity.isDeleted) {
            return result(type.startsWith('D') ? 'Applied' : 'Rejected', type.startsWith('D') ? null : 'Deleted');
        } else if (type === 'SetVolumeCover' && command.coverImageId && !this.covers.has(command.coverImageId)) {
            return result('Rejected', 'CoverNotFound');
        } else {
            const changes = {
                SetVolumeStatus: () => ({ status: command.status, receivedAt: command.status === 'Received' ? command.receivedAt : null }),
                MarkVolumeReceived: () => ({ status: 'Received', receivedAt: command.receivedAt }),
                SetVolumeCover: () => ({ coverImageId: command.coverImageId }),
                UpdateVolume: () => ({ number: command.number, label: command.label, isbn: command.isbn, releaseDate: command.releaseDate, listPrice: command.listPrice }),
                ResolveUnresolvedScan: () => ({ resolvedVolumeId: command.volumeId }),
                DismissUnresolvedScan: () => ({ isDeleted: true }),
                DeleteVolume: () => ({ isDeleted: true }),
                CancelOrderItem: () => ({ isCancelled: true }),
                UpdateSeries: () => ({ titleRomaji: command.titleRomaji, titleEnglish: command.titleEnglish }),
                UpdateOrder: () => ({ shop: command.shop, orderNumber: command.orderNumber })
            }[type]();

            Object.assign(entity, changes, { version: entity.version + 1, changed: ++this.sequence });
        }

        this.applied.add(command.commandId);

        return result('Applied');
    }

    async handle(request, response) {
        const url = new URL(request.url, 'http://localhost');
        const chunks = [];

        for await (const chunk of request) {
            chunks.push(chunk);
        }

        const body = Buffer.concat(chunks);
        const headers = {
            'Content-Security-Policy': "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data: blob:; font-src 'self'; connect-src 'self'; manifest-src 'self'; worker-src 'self'; media-src 'self' blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'",
            'X-Frame-Options': 'DENY',
            'X-Content-Type-Options': 'nosniff',
            'Referrer-Policy': 'strict-origin-when-cross-origin',
            'Permissions-Policy': 'camera=(self), microphone=(), geolocation=(), payment=(), usb=()',
            'Cache-Control': 'no-cache'
        };
        const send = (status, type, content) => response.writeHead(status, { ...headers, ...(type ? { 'Content-Type': type } : {}) }).end(content);
        const json = value => send(200, 'application/json', JSON.stringify(value));

        if (!url.pathname.startsWith('/api/')) {
            return this.sendFile(url, send);
        }

        const entry = { time: new Date(), method: request.method, path: url.pathname };

        this.log.push(entry);

        // Returns true if the request is not answered normally.
        const interrupt = (outcome, apply) => {
            if (outcome === 'ok') {
                return false;
            }

            if (outcome === 'lose') {
                apply?.();
            }

            if (typeof outcome === 'number') {
                send(outcome);
            } else {
                request.socket.destroy();
            }

            return true;
        };

        const general = await this.onEverything(entry);

        if (url.pathname === '/api/sync/commands') {
            const commands = JSON.parse(body).commands;

            // Commands that never reach the server are not recorded as received.
            entry.requested = commands;

            const outcome = general === 'ok' ? await this.onCommands(commands) : general;

            if (outcome === 'ok' || outcome === 'lose') {
                entry.commands = commands;
            }

            if (interrupt(outcome, () => commands.forEach(command => this.execute(command)))) {
                return;
            }

            return json({ results: commands.map(command => this.execute(command)) });
        }

        if (interrupt(general)) {
            return;
        }

        if (url.pathname === '/api/account/me') {
            return json(this.user);
        }

        if (url.pathname === '/api/sync/changes') {
            if (interrupt(await this.onChanges())) {
                return;
            }

            const since = Number(url.searchParams.get('since'));
            const changes = { cursor: this.sequence, databaseId: 'stub', isComplete: since === 0, timeZone: 'Europe/Berlin' };

            for (const [kind, entities] of Object.entries(this.entities)) {
                changes[kind] = entities.filter(entity => entity.changed > since).map(({ changed, ...entity }) => entity);
            }

            return json(changes);
        }

        if (url.pathname.startsWith('/api/covers/')) {
            const coverId = url.pathname.split('/').pop();

            if (request.method === 'GET') {
                return this.covers.has(coverId) ? send(200, 'image/png', this.covers.get(coverId)) : send(404);
            }

            if (interrupt(await this.onCover(coverId, body))) {
                return;
            }

            const isNew = !this.covers.has(coverId);

            this.covers.set(coverId, body);

            return send(isNew ? 201 : 204);
        }

        if (url.pathname.startsWith('/api/metadata/isbn/')) {
            return json({ isbn: url.pathname.split('/').pop(), source: 'Dnb', title: 'Band 26', seriesTitle: 'One Piece', volumeNumber: 26, fallbackCoverImageUrl: null });
        }

        send(404);
    }

    sendFile(url, send) {
        const file = path.join(this.root, url.pathname);
        const name = url.pathname !== '/' && fs.existsSync(file) ? file : path.join(this.root, 'index.html');
        let content = fs.readFileSync(name);

        // A changed manifest is a new version for the browser, which then installs the service worker again.
        if (name.endsWith('service-worker-assets.js')) {
            content = Buffer.concat([content, Buffer.from(`\n// ${this.version}`)]);
        }

        send(200, types[path.extname(name)] ?? 'application/octet-stream', content);
    }
}

// The camera is replaced by a function of the window that reports an ISBN.
function prepareClient() {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), 'tsundoku-chromium-'));

    fs.cpSync(source, root, { recursive: true });

    const scanner = `export function createScanner(video, reference) {
    window.scanIsbn = isbn => reference.invokeMethodAsync('OnBarcodesRead', [isbn]);

    return {
        start: () => ({ state: 'Running', hasTorch: false }),
        stop: () => { },
        setTorch: () => false
    };
}
`;
    const manifest = path.join(root, 'service-worker-assets.js');
    const hash = `sha256-${crypto.createHash('sha256').update(scanner).digest('base64')}`;
    const replaced = fs.readFileSync(manifest, 'utf8').replace(/"hash": "[^"]+",(\s+"url": "js\/barcode-scanner\.js")/, `"hash": "${hash}",$1`);

    fs.writeFileSync(path.join(root, 'js', 'barcode-scanner.js'), scanner);
    fs.writeFileSync(manifest, replaced);

    return root;
}

// ---------------------------------------------------------------------------------------------------------------- Browser

class App {
    static async open(browser, address, options = {}) {
        const app = new App();

        app.address = address;
        app.errors = [];
        app.context = await browser.newContext({ baseURL: address, viewport: { width: 1280, height: 800 }, ...options });
        app.page = await app.newPage();

        await app.page.goto('/');
        await app.page.waitForSelector('.app-nav');
        await app.page.evaluate(() => navigator.serviceWorker.ready);
        // The first page is not controlled by the service worker.
        await app.page.reload();
        await app.page.waitForFunction(() => navigator.serviceWorker.controller !== null);
        await app.loaded();

        return app;
    }

    async newPage() {
        const page = await this.context.newPage();

        page.on('console', message => {
            if (message.type() === 'error' && !/Failed to load resource|net::ERR_/.test(message.text())) {
                this.errors.push(message.text());
            }
        });
        page.on('pageerror', error => this.errors.push(String(error)));
        page.on('dialog', dialog => {
            this.dialogs = [...this.dialogs ?? [], dialog.message()];

            return this.acceptDialogs ? dialog.accept() : dialog.dismiss();
        });

        return page;
    }

    async loaded() {
        await this.page.waitForSelector('main h1');
        await this.page.waitForFunction(() => document.querySelector('main .loading-indicator') === null);
    }

    async reopen() {
        // Closing a page ends the emulation of a missing connection a moment before the app, which would then send at once.
        await this.page.goto('about:blank');
        await this.page.close();

        this.page = await this.newPage();

        await this.page.goto('/');
        await this.loaded();
    }

    async reload() {
        await this.page.reload();
        await this.loaded();
    }

    // Navigates within the running app.
    async navigate(target) {
        await this.page.evaluate(url => Blazor.navigateTo(url), target);
        await this.page.waitForFunction(url => location.pathname === url, target);
        await this.loaded();
    }

    async scanPage() {
        await this.navigate('/scan');
        await this.page.locator('.barcode-scanner .button--primary').click();
        await this.page.waitForFunction(() => window.scanIsbn !== undefined);
        await this.page.waitForSelector('.barcode-scanner__view:not([hidden])');
    }

    async scan(code) {
        await this.page.evaluate(value => window.scanIsbn(value), code);
        await this.page.waitForFunction(value => document.querySelector('.scan-result')?.textContent.trim().length > 0, code);
    }

    async count() {
        const status = this.page.locator('.outbox-status [aria-hidden="true"]:not(svg)');

        return await status.count() === 0 ? 0 : Number(await status.textContent());
    }

    outbox() {
        return this.page.evaluate(() => new Promise((resolve, reject) => {
            const request = indexedDB.open('tsundoku');

            request.onerror = () => reject(request.error);
            request.onsuccess = () => {
                const records = request.result.transaction('outbox').objectStore('outbox').getAll();

                records.onsuccess = () => {
                    request.result.close();
                    resolve(records.result.map(record => ({ ...record, command: JSON.parse(record.command), cover: record.cover ? record.cover.data.length : null })));
                };
            };
        }));
    }

    async chooseCover(content = png) {
        await this.page.locator('#volume-detail-cover').setInputFiles({ name: 'cover.png', mimeType: 'image/png', buffer: content });
    }

    notice() {
        return this.page.locator('#outbox-refusals');
    }

    async close(name) {
        check(`${name}: no error in the console and no violation of the Content Security Policy`, this.errors.length === 0, this.errors.join(' | ').slice(0, 500));

        await this.context.close();
    }
}

function seed(stub, volumeCount = 8) {
    const series = stub.add('series', { id: id(2, 1), aniListMediaId: 1, type: 'Manga', titleRomaji: 'One Piece', titleNative: 'ワンピース' });
    const edition = stub.add('editions', { id: id(3, 1), seriesId: series.id, name: 'Carlsen', language: 'De', publisher: 'Carlsen Manga!', isSpecialEdition: false });
    // Number 26 is left out for the volume without an ISBN, which the lookup finds.
    const volumes = Array.from({ length: volumeCount }, (_, index) => stub.add('volumes', { id: id(4, index + 1), editionId: edition.id, number: index < 25 ? index + 1 : index + 2, isbn: isbn(index + 1), status: 'Ordered' }));
    const open = stub.add('volumes', { id: id(4, 900), editionId: edition.id, number: 26, status: 'Ordered', coverImageId: null });
    const order = stub.add('orders', { id: id(5, 1), shop: 'Manga-Buchhandlung am Marktplatz', orderDate: '2026-12-01', orderNumber: 'A-2026-12345' });

    stub.add('orderItems', { id: id(6, 1), orderId: order.id, volumeId: open.id, price: 7.5, expectedDeliveryDate: '2026-12-20', isCancelled: false });
    stub.add('orderItems', { id: id(6, 2), orderId: order.id, volumeId: volumes[0].id, price: 7.5, expectedDeliveryDate: '2026-12-20', isCancelled: false });

    return { series, edition, volumes, open, order };
}

// ---------------------------------------------------------------------------------------------------------------- Scenarios

async function scenario1(browser, stub, address) {
    const { volumes } = seed(stub);
    const app = await App.open(browser, address);
    const unknown = isbn(777);

    await app.context.setOffline(true);
    await app.scanPage();

    for (const volume of volumes.slice(0, 5)) {
        await app.scan(volume.isbn);
        await sleep(20);
    }

    await app.scan(unknown);
    await until('the six scans are waiting', async () => await app.count() === 6);
    check('the receipts are shown as waiting', await app.page.locator('.scan-receipts__item', { hasText: 'Not sent yet.' }).count() === 5);

    await app.navigate(`/volumes/${volumes[6].id}`);
    await app.page.getByRole('button', { name: 'Wishlist' }).click();
    await until('the change of the other volume is waiting', async () => await app.count() === 7);
    check('the page shows the change', await app.page.getByRole('button', { name: 'Wishlist' }).getAttribute('aria-pressed') === 'true');

    const assertKept = async name => {
        check(`${name}: the number is 7`, await app.count() === 7, await app.count());
        await app.navigate(`/volumes/${volumes[0].id}`);
        check(`${name}: a scanned volume is received`, (await app.page.locator('.volume-status').first().textContent()).includes('Received'));
        await app.navigate(`/volumes/${volumes[6].id}`);
        check(`${name}: the changed volume is on the wishlist`, (await app.page.locator('.volume-status').first().textContent()).includes('Wishlist'));
        await app.navigate('/scan');
        check(`${name}: the unresolved scan is listed`, (await app.page.locator('.unresolved-scans').textContent()).includes(unknown));
    };

    await app.reload();
    await assertKept('after a reload without a connection');
    await app.reopen();
    await assertKept('after closing the app without a connection');

    const order = (await app.outbox()).map(record => record.command.commandId);

    check('the device has all commands', order.length === 7, order.length);
    check('the server has no command yet', stub.commands.length === 0);

    await sleep(4000);

    const connectedAt = new Date();

    await app.context.setOffline(false);
    await until('the number disappears without an action', async () => await app.count() === 0);

    const sent = stub.commands;

    check('every command arrived once and in the original order', JSON.stringify(sent.map(command => command.commandId)) === JSON.stringify(order), sent.length);
    check('the receipts have the times of the scans', sent.filter(command => command.$type === 'MarkVolumeReceived').every(command => connectedAt - new Date(command.receivedAt) > 3900));
    await until('the outbox on the device is empty', async () => (await app.outbox()).length === 0);
    check('the volumes are received on the server', volumes.slice(0, 5).every(volume => stub.find(volume.id).status === 'Received'));
    await app.close('scenario 1');
}

async function scenario2(browser, stub, address) {
    const { volumes } = seed(stub);
    const app = await App.open(browser, address);
    const requests = () => stub.log.filter(entry => entry.requested);
    const wishlist = async volume => {
        await app.navigate(`/volumes/${volume.id}`);
        await app.page.getByRole('button', { name: 'Wishlist' }).click();
        await app.page.waitForFunction(() => [...document.querySelectorAll('button[aria-pressed="true"]')].some(button => button.textContent.includes('Wishlist')));
    };

    stub.onCommands = () => 'drop';
    await wishlist(volumes[0]);
    await until('the change is waiting while the server drops the connections', async () => await app.count() === 1);
    await wishlist(volumes[1]);
    await until('the second change is waiting', async () => await app.count() === 2);

    // The browser itself repeats a request on a dropped connection several times within a moment, which counts as one attempt.
    const attempts = () => requests().map(entry => entry.time).filter((time, index, all) => index === 0 || time - all[index - 1] > 500);

    await until('the request is repeated twice by the timer', async () => attempts().length >= 4, 40000);

    const delays = attempts().slice(1).map((time, index) => Math.round((time - attempts()[index]) / 100) / 10);

    check('the delay grows', delays.at(-1) > delays.at(-2) + 2, `seconds between the attempts, of which the first is the second change: ${delays.join(', ')}`);

    stub.onCommands = () => 'ok';
    await until('the changes arrive after the server answers again', async () => await app.count() === 0, 30000);
    check('both changes are stored', volumes.slice(0, 2).every(volume => stub.find(volume.id).status === 'Wishlist'));

    let isLost = false;

    stub.onCommands = () => isLost ? 'ok' : (isLost = true, 'lose');
    await wishlist(volumes[2]);
    await until('a change whose answer was lost is sent again', async () => stub.commands.filter(command => command.entityId === volumes[2].id).length === 2, 15000);
    await until('the repetition is answered as a duplicate', async () => await app.count() === 0);
    check('the change has no second effect', stub.find(volumes[2].id).version === 2, stub.find(volumes[2].id).version);
    check('both requests had the same command', new Set(stub.commands.filter(command => command.entityId === volumes[2].id).map(command => command.commandId)).size === 1);

    stub.onChanges = () => 503;
    await wishlist(volumes[3]);
    await until('the command is answered', async () => await app.count() === 0);

    const sentCount = stub.commands.length;
    const pullCount = () => stub.log.filter(entry => entry.path === '/api/sync/changes').length;
    const pulls = pullCount();

    await until('only the failed pull is repeated', async () => pullCount() > pulls, 15000);
    stub.onChanges = () => 'ok';
    await until('the applied command leaves the device with the successful pull', async () => (await app.outbox()).length === 0, 30000);
    check('the command was not sent again', stub.commands.length === sentCount);

    Object.assign(stub.find(volumes[4].id), { isDeleted: true, changed: ++stub.sequence });
    stub.onChanges = () => 503;
    await app.navigate(`/volumes/${volumes[4].id}`);
    await app.page.getByRole('button', { name: 'Wishlist' }).click();
    await until('the change of the deleted volume is rejected', async () => await app.page.locator('#volume-detail-problem').count() === 1);
    stub.onChanges = () => 'ok';
    await until('the pull after the rejection is repeated, and the deleted volume disappears', async () => (await app.page.locator('main').textContent()).includes('not part of'), 30000);
    check('the page has shown the rejection, so there is no notice', await app.notice().count() === 0);

    stub.onEverything = () => 400;
    await wishlist(volumes[5]);
    await until('the change is waiting while everything is answered with 400', async () => await app.count() === 1);

    const requestCount = requests().length;

    await until('the request is repeated', async () => requests().length > requestCount + 1, 30000);
    await sleep(500);
    check('the number does not drop', await app.count() === 1);
    check('nothing is reported', await app.notice().count() === 0);
    check('the command is still on the device', (await app.outbox()).length === 1);
    stub.onEverything = () => 'ok';
    await until('the change arrives afterwards', async () => stub.find(volumes[5].id).status === 'Wishlist' && await app.count() === 0, 60000);
    await app.close('scenario 2');
}

async function scenario3(browser, stub, address) {
    const { volumes } = seed(stub);
    const app = await App.open(browser, address);
    const refused = Buffer.concat([png, Buffer.from('refused')]);
    const coverOf = volume => stub.find(volume.id).coverImageId ?? null;

    await app.context.setOffline(true);

    for (const [volume, content] of [[volumes[0], refused], [volumes[1], png]]) {
        await app.navigate(`/volumes/${volume.id}`);
        await app.chooseCover(content);
        await app.page.waitForSelector('#volume-detail-cover-waiting');
    }

    await app.page.getByRole('button', { name: 'Wishlist' }).click();
    await until('two covers and a status are waiting', async () => await app.count() === 3);
    await app.reload();
    check('they are still waiting after a reload', await app.count() === 3, await app.count());
    check('the images are on the device', JSON.stringify((await app.outbox()).map(record => record.cover)) === JSON.stringify([refused.length, png.length, null]));

    stub.onCover = (_, body) => body.equals(refused) ? 415 : 'ok';
    await app.context.setOffline(false);
    await until('everything is answered', async () => await app.count() === 0);

    const uploads = stub.uploads();

    check('every image is uploaded once', uploads.length === 2, uploads.length);
    check('the other cover and the status are applied', coverOf(volumes[1]) !== null && stub.find(volumes[1].id).status === 'Wishlist');
    check('the image arrives unchanged', stub.covers.get(coverOf(volumes[1]))?.equals(png) === true);
    check('the refused cover is not assigned', coverOf(volumes[0]) === null);

    const assertNotice = async name => {
        await until(`${name}: the notice is shown`, async () => await app.notice().count() === 1);

        const text = await app.notice().textContent();

        check(`${name}: it names the volume and the reason`, text.includes('Cover of One Piece – Volume 1') && text.includes('not a JPEG, PNG or WebP image'), text.replace(/\s+/g, ' ').trim());
    };

    await assertNotice('after the upload');
    await app.reload();
    await assertNotice('after another reload');
    await app.notice().getByRole('button').click();
    await until('the notice disappears when it is closed', async () => await app.notice().count() === 0);
    await app.reload();
    check('it stays closed after a reload', await app.notice().count() === 0);

    // The user leaves the page during a slow upload, which is then refused.
    let release;
    const held = new Promise(resolve => release = resolve);

    stub.onCover = async () => (await held, 415);
    await app.navigate(`/volumes/${volumes[2].id}`);
    await app.chooseCover();
    await until('the upload is running', async () => stub.uploads().length === 3);
    await app.scanPage();
    await app.scan(volumes[3].isbn);
    await until('a receipt arrives before the upload is answered', async () => stub.find(volumes[3].id).status === 'Received');
    release();
    await app.notice().waitFor();
    check('the button of the notice is locked at first', await app.notice().getByRole('button').isDisabled());
    check('the notice names the volume on the page shown by then', (await app.notice().textContent()).includes('Volume 3') && page(app) === '/scan', page(app));
    await app.notice().getByRole('button').click();
    await until('the button works after the lock', async () => await app.notice().count() === 0);

    // A cover that is uploaded but not assigned yet, and is then removed.
    stub.onCover = () => 'ok';
    stub.onCommands = () => 'drop';
    await app.navigate(`/volumes/${volumes[4].id}`);
    await app.chooseCover();
    await until('the image is uploaded and removed from the device', async () => (await app.outbox()).some(record => record.command.$type === 'SetVolumeCover' && record.cover === null));
    await app.page.getByRole('button', { name: 'Remove cover' }).click();
    await until('the assignment and the removal are waiting', async () => await app.count() === 2);
    await app.reload();

    const uploadCount = stub.uploads().length;

    stub.onCommands = () => 'ok';
    await until('both are answered', async () => await app.count() === 0, 40000);

    const coverCommands = stub.commands.filter(command => command.entityId === volumes[4].id);

    check('there is no second upload', stub.uploads().length === uploadCount);
    check('the assignment arrives before the removal', coverCommands.length === 2 && coverCommands[0].coverImageId !== null && coverCommands[1].coverImageId === null);
    check('the volume has no cover', coverOf(volumes[4]) === null);
    await app.close('scenario 3');
}

const page = app => new URL(app.page.url()).pathname;

async function scenario4(browser, stub, address) {
    const { volumes } = seed(stub);
    const app = await App.open(browser, address);

    stub.onCommands = () => 'drop';
    await app.navigate(`/volumes/${volumes[0].id}`);
    await app.page.getByRole('button', { name: 'Wishlist' }).click();
    await until('a change is waiting', async () => await app.count() === 1);
    await app.page.locator('.app-bar__sign-out button').click();
    await until('signing out asks', async () => app.dialogs?.length === 1);
    check('the question names the number', app.dialogs[0].startsWith('Changes that have not been sent yet: 1.'), app.dialogs[0]);
    await sleep(300);
    check('declining keeps the page and the change', page(app) === `/volumes/${volumes[0].id}` && (await app.outbox()).length === 1 && await app.count() === 1);

    app.acceptDialogs = true;

    const left = app.page.waitForRequest(request => request.method() === 'POST' && request.url().endsWith('/account/logout'));

    await app.page.locator('.app-bar__sign-out button').click();
    await left;
    check('agreeing signs out', true);
    await app.close('scenario 4');
}

async function confirmAssignment(app) {
    const button = app.page.locator('.isbn-assignment form button[type=submit]');

    await app.page.waitForFunction(() => document.querySelector('#isbn-assignment-volume')?.value.length > 10);
    await button.click();
}

async function scenario5(browser, stub, address) {
    const { open } = seed(stub);
    const app = await App.open(browser, address);
    const unknown = isbn(777);

    await app.scanPage();
    await app.scan(unknown);
    await until('the scan is stored', async () => stub.entities.unresolvedScans.length === 1 && await app.count() === 0);
    stub.onCommands = () => 'drop';
    await confirmAssignment(app);
    await until('the assignment is waiting', async () => (await app.page.locator('.scan-result').textContent()).includes('The assignment has not been confirmed yet.'));
    check('no resolution is waiting', JSON.stringify((await app.outbox()).map(record => record.command.$type)) === '["UpdateVolume"]');
    await app.reload();
    stub.onCommands = () => 'ok';
    await until('the ISBN is assigned after the restart', async () => stub.find(open.id).isbn === unknown, 40000);
    await until('nothing is waiting', async () => await app.count() === 0);
    check('the volume is not received yet', stub.find(open.id).status === 'Ordered');
    check('the scan is still listed', (await app.page.locator('.unresolved-scans').textContent()).includes(unknown));

    const sentCount = stub.commands.length;

    await app.page.locator('.unresolved-scans').getByRole('button', { name: /^Assign/ }).click();
    await app.page.locator('.isbn-assignment').getByRole('button', { name: 'Receive', exact: true }).click();
    await until('receiving the volume sends the receipt and the resolution', async () => stub.commands.length === sentCount + 2);
    check('the receipt precedes the resolution', stub.commands.slice(-2).map(command => command.$type).join() === 'MarkVolumeReceived,ResolveUnresolvedScan');
    await until('the list is empty', async () => await app.page.locator('.unresolved-scans').count() === 0);
    check('the volume is received', stub.find(open.id).status === 'Received');
    await app.close('scenario 5');
}

// ---------------------------------------------------------------------------------------------------------------- Layout

async function layout(browser, stub, address) {
    for (const culture of ['en', 'de']) {
        for (const [name, viewport] of [['phone', { width: 390, height: 844 }], ['desktop', { width: 1280, height: 800 }]]) {
            scenario = `layout ${name} ${culture}`;
            stub.version = '';
            stub.reset(culture, 'Maximiliane von und zu Hohenstein-Waldeck');
            await layoutOf(browser, stub, address, culture, name, viewport);
        }
    }
}

async function layoutOf(browser, stub, address, culture, name, viewport) {
    const { series, volumes, open, order } = seed(stub, 110);

    Object.assign(stub.find(volumes[0].id), { coverImageId: id(7, 1) });
    stub.covers.set(id(7, 1), png);

    const app = await App.open(browser, address, { viewport, locale: culture === 'de' ? 'de-DE' : 'en-GB', isMobile: name === 'phone', hasTouch: name === 'phone', deviceScaleFactor: 1 });
    const text = (en, de) => culture === 'de' ? de : en;

    const shoot = async shot => {
        // The number in the app bar fades in after a second.
        await sleep(1300);

        const problems = await app.page.evaluate(() => {
            const result = [];
            const root = document.documentElement;
            const isInside = (box, outer) => box.left >= outer.left - 0.5 && box.right <= outer.right + 0.5 && box.top >= outer.top - 0.5 && box.bottom <= outer.bottom + 0.5;

            if (root.scrollWidth > root.clientWidth) {
                result.push(`horizontal scrolling: ${root.scrollWidth} > ${root.clientWidth}`);
            }

            const bar = document.querySelector('.app-bar').getBoundingClientRect();

            for (const selector of ['.app-bar__title', '.outbox-status', '.app-bar__sign-out button']) {
                const element = document.querySelector(selector);

                if (element && (!isInside(element.getBoundingClientRect(), bar) || element.scrollWidth > element.clientWidth + 1)) {
                    result.push(`${selector} is cut off`);
                }
            }

            const navigation = document.querySelector('.app-nav').getBoundingClientRect();

            for (const notice of document.querySelectorAll('.app-notice')) {
                const box = notice.getBoundingClientRect();

                if (box.left < navigation.right && box.right > navigation.left && box.top < navigation.bottom && box.bottom > navigation.top) {
                    result.push('a notice covers the navigation');
                }

                if (!isInside(box, { left: 0, right: root.clientWidth, top: bar.bottom, bottom: window.innerHeight })) {
                    result.push('a notice is not completely visible');
                }

                const button = notice.querySelector('button');

                if (button) {
                    const { left, top, width, height } = button.getBoundingClientRect();
                    const hit = document.elementFromPoint(left + width / 2, top + height / 2);

                    if (!button.contains(hit)) {
                        result.push('the button of a notice is covered');
                    }
                }
            }

            return result;
        });

        check(shot, problems.length === 0, problems.join('; '));
        await app.page.screenshot({ path: path.join(output, `${name}-${culture}-${shot}.png`), fullPage: true });
    };

    // A rejected receipt first, while the server still answers.
    await app.scanPage();
    stub.reject = command => command.entityId === volumes[9].id ? 'NotFound' : null;
    await app.scan(volumes[9].isbn);
    await app.page.locator('.scan-receipts__item .form__error').waitFor();
    stub.reject = () => null;

    // From now on nothing is answered. One change of 110 volumes gives the number three digits.
    stub.onCommands = () => 'drop';
    stub.onCover = () => 'drop';

    await app.navigate(`/series/${series.id}`);
    await app.page.getByRole('button', { name: text('Select volumes', 'Bände auswählen') }).click();
    await app.page.getByRole('button', { name: text('Select all', 'Alle auswählen') }).first().click();
    await app.page.locator('.action-bar .volume-status-buttons button').nth(1).click();
    await until('the number has three digits', async () => await app.count() > 100);
    await app.page.evaluate(() => window.scrollTo(0, 0));
    await shoot('series');

    await app.navigate('/');
    await shoot('dashboard');

    await app.navigate(`/volumes/${volumes[0].id}`);
    await app.chooseCover();
    await app.page.locator('#volume-detail-cover-waiting').waitFor();
    await shoot('volume');

    await app.navigate(`/orders/${order.id}`);
    await app.page.getByRole('button', { name: text('Cancel item', 'Position stornieren') }).first().click();
    await app.page.locator('.order-item').getByRole('button', { name: text('Cancel item', 'Position stornieren') }).first().click();
    await sleep(500);
    await shoot('order');

    await app.scanPage();
    await app.scan(volumes[20].isbn);
    await app.page.locator('.scan-receipts__item').nth(1).waitFor();
    await app.scan(isbn(888));
    await app.page.locator('.isbn-assignment form').waitFor();
    await app.scan(isbn(777));
    await confirmAssignment(app);
    await until('the assignment is waiting', async () => (await app.page.locator('.scan-result').textContent()).includes(text('has not been confirmed yet', 'noch nicht bestätigt')));
    await shoot('scan');

    // One refusal, then many, then with the notice about an update.
    stub.reject = command => command.$type === 'CreateUnresolvedScan' ? null : command.entityId === volumes[1].id ? 'Deleted' : null;
    stub.onCommands = () => 'ok';
    await app.navigate(`/volumes/${volumes[2].id}`);
    await app.notice().waitFor({ timeout: 60000 });
    await sleep(1000);
    await shoot('notice-one');

    stub.onCommands = () => 'drop';
    await app.navigate(`/series/${series.id}`);
    await app.page.getByRole('button', { name: text('Select volumes', 'Bände auswählen') }).click();
    await app.page.getByRole('button', { name: text('Select all', 'Alle auswählen') }).first().click();
    await app.page.locator('.action-bar .volume-status-buttons button').nth(0).click();
    await until('many changes are waiting', async () => await app.count() > 100);
    stub.reject = command => Number(command.entityId.slice(-3)) % 5 === 0 ? 'Deleted' : null;
    stub.onCommands = () => 'ok';
    await until('many refusals are listed', async () => await app.notice().locator('li').count() > 10, 60000);
    await app.page.evaluate(() => window.scrollTo(0, 0));
    await shoot('notice-many');

    stub.version = 'next';
    await app.page.evaluate(async () => (await navigator.serviceWorker.getRegistration()).update());
    await app.page.locator('.update-notice').waitFor({ timeout: 60000 });
    await shoot('notice-many-update');
    await app.page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
    await sleep(300);

    if (name === 'phone') {
        const isReachable = await app.page.evaluate(() => [...document.querySelectorAll('main button')].at(-1).getBoundingClientRect().bottom <= document.querySelector('.app-notice').getBoundingClientRect().top);

        check('the last button of the page can be scrolled out from under the notices', isReachable);
    }

    await app.page.screenshot({ path: path.join(output, `${name}-${culture}-notice-end-of-page.png`) });
    await app.notice().getByRole('button').click();
    await until('the notice is closed', async () => await app.notice().count() === 0);
    await app.close(scenario);
}

// ---------------------------------------------------------------------------------------------------------------- Main

(async () => {
    fs.mkdirSync(output, { recursive: true });

    const root = prepareClient();
    const stub = new Stub(root);

    await new Promise(resolve => stub.server.listen(0, '127.0.0.1', resolve));

    const address = `http://localhost:${stub.server.address().port}`;
    const browser = await chromium.launch();
    const scenarios = { 1: scenario1, 2: scenario2, 3: scenario3, 4: scenario4, 5: scenario5, layout };

    console.log(`Chromium ${browser.version()}`);

    for (const [name, run] of Object.entries(scenarios)) {
        if (selected.length > 0 && !selected.includes(name)) {
            continue;
        }

        scenario = name === 'layout' ? name : `scenario ${name}`;
        stub.version = '';
        stub.reset('en');

        try {
            await run(browser, stub, address);
        } catch (error) {
            check('completed', false, error.stack);
        }
    }

    await browser.close();
    stub.server.closeAllConnections();
    stub.server.close();
    fs.rmSync(root, { recursive: true });

    console.log(failures.length === 0 ? 'All checks passed.' : `${failures.length} checks failed:\n${failures.join('\n')}`);
    process.exitCode = failures.length === 0 ? 0 : 1;
})();
