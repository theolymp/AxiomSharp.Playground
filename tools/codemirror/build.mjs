// Bundles CodeMirror into wwwroot/lib/codemirror: `npm ci && npm run build`. Node is only needed to update the bundle.
import { build } from 'esbuild';
import { readFileSync, writeFileSync } from 'node:fs';

const out = '../../src/AxiomPlayground.Web/wwwroot/lib/codemirror/';
const { metafile } = await build({
    entryPoints: ['entry.js'], bundle: true, minify: true, format: 'iife', globalName: 'CM',
    target: 'es2020', legalComments: 'none', metafile: true, outfile: out + 'codemirror.js',
});

// one licence file with the text of every bundled package
const names = [...new Set(Object.keys(metafile.inputs)
    .map(path => /node_modules\/((?:@[^/]+\/)?[^/]+)/.exec(path)?.[1])
    .filter(Boolean))].sort();
writeFileSync(out + 'LICENSE', names.map(name => {
    const { version } = JSON.parse(readFileSync(`node_modules/${name}/package.json`, 'utf8'));
    return `${name} ${version}\n\n${readFileSync(`node_modules/${name}/LICENSE`, 'utf8').trim()}\n`;
}).join('\n----------\n\n'));
