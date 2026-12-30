import { compile } from 'sass';
import { build } from 'esbuild';
import sharp from 'sharp';
import { generateSW } from 'workbox-build';
import { copyFile, glob, mkdir, rm } from 'node:fs/promises';
import { basename, dirname } from 'node:path';

// Official files from the Frontend/logos submodule, published in /assets/brand.
const logos = [
    'banner/amichiamoci-banner.svg',
    'icona/amichiamoci-180x180.png',
    'icona/amichiamoci-192x192.png',
    'icona/amichiamoci-256x256.png',
    'icona/amichiamoci-512x512.png',
    'icona/amichiamoci-maskable-192x192.png',
    'icona/amichiamoci-maskable-512x512.png'
];

await rm('wwwroot/assets', { recursive: true, force: true });
await mkdir('wwwroot/assets/brand', { recursive: true });
await Promise.all(logos.map(logo => copyFile(`Frontend/logos/${logo}`, `wwwroot/assets/brand/${basename(logo)}`)));

// The balloon game uses the logo of every edition, reduced because the originals weigh several megabytes.
await mkdir('wwwroot/assets/editions');
const editions = [];
for await (const logo of glob('Frontend/logos/edizioni/*/logo.*')) {
    const year = basename(dirname(logo));
    editions.push(year);
    const image = await fitInCircle(logo, 224);
    await image.webp().toFile(`wwwroot/assets/editions/${year}.webp`);
}

/** Shrinks a logo until its corners fit in a round balloon, because its license does not allow cropping. */
async function fitInCircle(logo, size) {
    const resize = side => sharp(logo).resize(side, side, { fit: 'contain', background: 'transparent' }).ensureAlpha();
    const pixels = await resize(size).raw().toBuffer();
    const center = (size - 1) / 2;
    let radius = center;
    for (let pixel = 0; pixel < size * size; pixel++) {
        // Ignore the faint edges of the drawing.
        if (pixels[pixel * 4 + 3] > 32) {
            radius = Math.max(radius, Math.hypot(pixel % size - center, Math.floor(pixel / size) - center));
        }
    }
    const margin = Math.ceil((size - size * center / radius) / 2);
    return resize(size - 2 * margin)
        .extend({ top: margin, bottom: margin, left: margin, right: margin, background: 'transparent' });
}

await build({
    entryPoints: {
        site: 'Frontend/site.js',
        theme: 'Frontend/theme.js',
        map: 'Frontend/map.js',
        offline: 'Frontend/offline.js',
        game: 'Frontend/game.js'
    },
    bundle: true,
    plugins: [{
        name: 'sass',
        setup(builder) {
            builder.onLoad({ filter: /\.scss$/ }, ({ path }) => ({ contents: compile(path).css, loader: 'css' }));
        }
    }],
    define: { 'navigator.language': '"it-IT"', EDITIONS: JSON.stringify(editions.sort()) },
    minify: true,
    target: ['es2020'],
    format: 'esm',
    outdir: 'wwwroot/assets',
    loader: { '.woff2': 'file', '.png': 'file', '.svg': 'file' },
    assetNames: '[name]-[hash]',
    legalComments: 'linked'
});

const { warnings } = await generateSW({
    globDirectory: 'wwwroot',
    // The other SVG files are the logos of the login services, which need a connection anyway.
    globPatterns: ['assets/**/*.{css,js,png,webp,woff2}', 'assets/brand/*.svg', '*.html'],
    // The browser downloads only the icon groups that a page uses.
    globIgnores: ['assets/tabler-icons.*.woff2'],
    swDest: 'wwwroot/sw.js',
    inlineWorkboxRuntime: true,
    sourcemap: false,
    cleanupOutdatedCaches: true,
    runtimeCaching: [{
        // Network-only HTML prevents offline access to a prior user's page.
        urlPattern: ({ request }) => request.mode === 'navigate',
        handler: 'NetworkOnly',
        options: { precacheFallback: { fallbackURL: '/offline.html' } }
    }]
});
if (warnings.length) throw new Error(warnings.join('\n'));
