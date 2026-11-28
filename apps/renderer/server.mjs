// Screenshots Hearth's /frame route in headless Chromium and dithers it to the panel's
// six inks, for the Display service.
//
//   GET /render?path=/frame?...&width=1600&height=1200
//       &dither=ordered|errorDiffusion|none   (default none: the raw screenshot)
//       &palette=color|bw                     (bw: greyed, then black and white only; default color)
//       &kernel=floydSteinberg|atkinson|stucki|…  (errorDiffusion only; epdoptimize's names)
//       &look=screen|paper                    (paper: inks repainted as they look on the panel)
//       &tz=America/Chicago                   (IANA zone for the page's clock; default TZ, else UTC)
//       &rotate=0|90|180|270                  (clockwise, applied last — portrait frames onto the
//                                              panel's native landscape; default 0)
//     → image/png
//   GET /health → 200 "ok" (Docker's health check)
//
// The page is loaded from FRAME_BASE_URL (default http://caddy, whose :80 site serves
// the frontend and every API route the frame calls) and captured once its root sets
// data-ready="true". Elements marked data-dither="diffuse" (Daily's photo and album art)
// are error-diffused inside an ordered-dithered frame. One render at a time — the host may be a Raspberry Pi — with at most
// one more waiting (503 beyond that); a render whose client has gone is dropped, and one
// that runs past RENDER_DEADLINE_MS fails with a 504 and takes Chromium with it.
import { createServer } from 'node:http';
import { createCanvas, loadImage } from 'canvas';
import { chromium } from 'playwright';
import { dither, greyscale, KERNELS, paintPaper, PALETTES, photoBoxes } from './dither.mjs';
import { createQueue } from './queue.mjs';
import { ROTATIONS, rotatePixels } from './rotate.mjs';
import { captureTimeZone, isTimeZone } from './timezone.mjs';

const PORT = Number(process.env.PORT ?? 3000);
const FRAME_BASE_URL = process.env.FRAME_BASE_URL ?? 'http://caddy';
// The fallback zone for requests without ?tz= (see timezone.mjs)
const TIMEZONE = defaultTimeZone(process.env.TZ);
// Loading the page and waiting for data-ready share one deadline. /frame flips data-ready
// on its own deadline; this only catches a page that never gets there.
const CAPTURE_DEADLINE_MS = 40_000;
// The whole render — launching Chromium, the capture, dithering, closing the page. Some of
// those steps have no timeout of their own, and one that never returns would hold the queue
// (every later request a 503) until a restart. Display's HttpClient timeout allows for this
// twice over (a render running plus this one).
const RENDER_DEADLINE_MS = 50_000;
const MAX_PENDING = 2;
const MAX_SIDE = 4000;

function defaultTimeZone(zone) {
    if (!zone) return undefined;
    if (isTimeZone(zone)) return zone;
    console.error(`TZ "${zone}" is not an IANA time zone — frames without ?tz= are drawn in UTC.`);
    return undefined;
}

let browser;
async function getBrowser() {
    if (!browser?.isConnected()) {
        browser = await chromium.launch({
            args: [
                // /dev/shm is 64 MB in a container by default — too small for a full-panel page
                '--disable-dev-shm-usage',
                // Subpixel antialiasing tints glyph edges cyan and pink, which dither into
                // stray inks; greyscale edges are blends of the two inks either side
                '--disable-lcd-text',
            ],
        });
    }
    return browser;
}

async function screenshot(path, width, height, timezoneId, signal) {
    const context = await (
        await getBrowser()
    ).newContext({
        viewport: { width, height },
        deviceScaleFactor: 1,
        timezoneId,
    });
    // Closing the context aborts whatever the page is waiting on
    const abort = () => context.close().catch(() => {});
    signal.addEventListener('abort', abort);
    try {
        const deadline = Date.now() + CAPTURE_DEADLINE_MS;
        const page = await context.newPage();
        const response = await page.goto(new URL(path, FRAME_BASE_URL).href, { timeout: CAPTURE_DEADLINE_MS });
        // An error page never sets data-ready — fail now rather than at the deadline
        if (!response?.ok()) throw new Error(`frame page returned ${response?.status() ?? 'nothing'}`);
        await page.waitForSelector('[data-ready="true"]', { timeout: Math.max(1, deadline - Date.now()) });
        // Each marked image's content box — inside its border, which stays with the page
        const photos = await page.$$eval('[data-dither="diffuse"]', (elements) =>
            elements.map((el) => {
                const rect = el.getBoundingClientRect();
                return {
                    x: rect.left + el.clientLeft,
                    y: rect.top + el.clientTop,
                    width: el.clientWidth,
                    height: el.clientHeight,
                };
            })
        );
        return { png: await page.screenshot({ type: 'png' }), photos };
    } finally {
        signal.removeEventListener('abort', abort);
        await context.close().catch(() => {});
    }
}

// A render that hung likely did so inside Chromium: kill it, and the next render launches a fresh one
function resetBrowser() {
    const wedged = browser;
    browser = undefined;
    console.error(`render ran past ${RENDER_DEADLINE_MS} ms; restarting Chromium`);
    wedged?.process()?.kill('SIGKILL');
}

const queue = createQueue({ deadlineMs: RENDER_DEADLINE_MS, onTimeout: resetBrowser });

async function render({ png, photos }, { method, kernel, palette, look, rotate }) {
    const image = await loadImage(png);
    const canvas = () => createCanvas(image.width, image.height);
    let result = canvas();
    result.getContext('2d').drawImage(image, 0, 0);
    if (palette === 'bw') greyscale(result);
    if (method !== 'none') {
        const dithered = canvas();
        await dither(result, dithered, {
            method,
            kernel,
            palette,
            photos: photoBoxes(photos, image.width, image.height),
        });
        result = dithered;
    }
    if (look === 'paper') {
        const paper = canvas();
        paintPaper(result, paper);
        result = paper;
    }
    if (rotate !== 0) {
        const turned = rotatePixels(result.getContext('2d').getImageData(0, 0, result.width, result.height), rotate);
        const rotated = createCanvas(turned.width, turned.height);
        const ctx = rotated.getContext('2d');
        const image = ctx.createImageData(turned.width, turned.height);
        image.data.set(turned.data);
        ctx.putImageData(image, 0, 0);
        result = rotated;
    }
    return result.toBuffer('image/png');
}

function size(value) {
    const n = Number(value);
    return Number.isInteger(n) && n > 0 && n <= MAX_SIDE ? n : null;
}

createServer(async (req, res) => {
    const url = new URL(req.url, 'http://renderer');
    // Docker's health check: the server answers (a wedged render restarts Chromium on its own)
    if (req.method === 'GET' && url.pathname === '/health') {
        res.writeHead(200, { 'Content-Type': 'text/plain' }).end('ok');
        return;
    }
    if (req.method !== 'GET' || url.pathname !== '/render') {
        res.writeHead(404).end();
        return;
    }
    const path = url.searchParams.get('path') ?? '';
    const width = size(url.searchParams.get('width'));
    const height = size(url.searchParams.get('height'));
    const method = url.searchParams.get('dither') ?? 'none';
    const kernel = url.searchParams.get('kernel') ?? 'floydSteinberg';
    const palette = url.searchParams.get('palette') ?? 'color';
    const look = url.searchParams.get('look') ?? 'screen';
    const rotate = Number(url.searchParams.get('rotate') ?? 0);
    // Only the frame route — this is not a general-purpose browser.
    if (!/^\/frame(\?|$)/.test(path) || !width || !height) {
        res.writeHead(400).end('path must be /frame?..., width and height 1–4000');
        return;
    }
    if (!['ordered', 'errorDiffusion', 'none'].includes(method) || !['screen', 'paper'].includes(look)) {
        res.writeHead(400).end('dither must be ordered, errorDiffusion or none; look screen or paper');
        return;
    }
    if (!ROTATIONS.includes(rotate)) {
        res.writeHead(400).end(`rotate must be one of ${ROTATIONS.join(', ')}`);
        return;
    }
    if (!PALETTES.includes(palette)) {
        res.writeHead(400).end(`palette must be one of ${PALETTES.join(', ')}`);
        return;
    }
    if (!KERNELS.includes(kernel)) {
        res.writeHead(400).end(`kernel must be one of ${KERNELS.join(', ')}`);
        return;
    }
    const { zone, error: zoneError } = captureTimeZone(url.searchParams.get('tz'), TIMEZONE);
    if (zoneError) {
        res.writeHead(400).end(zoneError);
        return;
    }
    if (queue.pending >= MAX_PENDING) {
        res.writeHead(503).end('renderer busy');
        return;
    }

    // The client gave up (Display's timeout, or the preview moved on): drop the render
    const gone = new AbortController();
    res.on('close', () => {
        if (!res.writableEnded) gone.abort();
    });
    const started = Date.now();
    try {
        const png = await queue.run(async (timedOut) => {
            if (gone.signal.aborted) return null;
            const signal = AbortSignal.any([gone.signal, timedOut]);
            return render(await screenshot(path, width, height, zone, signal), { method, kernel, palette, look, rotate });
        });
        if (gone.signal.aborted) return;
        console.log(
            `rendered ${path} ${width}×${height} dither=${method} kernel=${kernel} palette=${palette} look=${look} rotate=${rotate} ` +
                `zone=${zone ?? 'UTC'} in ${Date.now() - started} ms`,
        );
        res.writeHead(200, { 'Content-Type': 'image/png', 'Cache-Control': 'no-store' }).end(png);
    } catch (error) {
        if (gone.signal.aborted) return;
        console.error(`render ${path} failed:`, error);
        res.writeHead(error?.name === 'TimeoutError' ? 504 : 502).end(String(error?.message ?? error));
    }
}).listen(PORT, () =>
    console.log(`renderer listening on :${PORT}, frames from ${FRAME_BASE_URL}, default zone ${TIMEZONE ?? 'UTC'}`)
);

for (const signal of ['SIGTERM', 'SIGINT']) {
    process.on(signal, async () => {
        await browser?.close();
        process.exit(0);
    });
}
