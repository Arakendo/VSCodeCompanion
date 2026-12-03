import { build } from 'esbuild';
import { mkdir, copyFile, readFile, writeFile } from 'node:fs/promises';
await mkdir('dist', { recursive: true });
const worker = await build({ entryPoints: ['node_modules/monaco-editor/esm/vs/editor/editor.worker.js'], bundle: true, minify: true, format: 'iife', write: false });
await build({ entryPoints: ['viewer.js'], bundle: true, minify: true, format: 'iife', outfile: 'dist/viewer.js', loader: { '.ttf': 'dataurl' }, define: { WORKER_SOURCE: JSON.stringify(worker.outputFiles[0].text) } });
await copyFile('index.html', 'dist/index.html');
await copyFile('node_modules/monaco-editor/LICENSE', 'dist/Monaco-LICENSE.txt');
await copyFile('node_modules/monaco-editor/ThirdPartyNotices.txt', 'dist/Monaco-ThirdPartyNotices.txt');
await writeFile('dist/version.txt', JSON.parse(await readFile('node_modules/monaco-editor/package.json', 'utf8')).version);
