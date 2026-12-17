import { execFileSync } from 'node:child_process';
import { copyFileSync, cpSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const website = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const repo = path.resolve(website, '..');
const dist = path.join(website, 'dist');
const { current, default: defaultLabel, archives } = JSON.parse(readFileSync(path.join(website, 'site-versions.json'), 'utf8'));
const versions = [{ label: current, path: current }, ...archives];
if (archives.some(entry => !/^[a-f0-9]{40}$/.test(entry.commit))) throw new Error('Invalid archive commit');
if (new Set(versions.map(entry => entry.label)).size !== versions.length || !versions.some(entry => entry.label === defaultLabel)) {
  throw new Error('Website versions need unique labels and a listed default');
}
const seen = new Set();
for (const version of versions) {
  if (!/^[a-zA-Z0-9][a-zA-Z0-9._-]*$/.test(version.path) || seen.has(version.path)) throw new Error('Invalid version entry');
  seen.add(version.path);
}
const inject = (file, prefix) => {
  const html = readFileSync(file, 'utf8');
  if (!html.includes('</head>') || !html.includes('</body>')) throw new Error(`Missing document tags in ${file}`);
  writeFileSync(file, html
    .replace('</head>', `<link rel="stylesheet" href="${prefix}version-switcher.css"></head>`)
    .replace('</body>', `<script src="${prefix}version-switcher.js"></script></body>`));
};
const routes = versions.map(({ label, path }) => ({ label, path: label === defaultLabel ? '' : path }));
const output = mkdtempSync(path.join(website, '.versions-'));
try {
  for (const [index, route] of routes.entries()) {
    const destination = path.join(output, route.path);
    const { commit } = versions[index];
    if (commit) buildArchive(commit, destination);
    else cpSync(dist, destination, { recursive: true });
    inject(path.join(destination, 'index.html'), route.path ? '../' : './');
  }
  for (const metadata of ['apworld-versions.json', 'versions.json']) {
    copyFileSync(path.join(dist, metadata), path.join(output, metadata));
  }
  writeFileSync(path.join(output, 'site-versions.json'), JSON.stringify(routes));
  for (const asset of ['version-switcher.js', 'version-switcher.css', 'alsina-ultrajada.ttf']) {
    copyFileSync(path.join(website, 'scripts', asset), path.join(output, asset));
  }
  rmSync(dist, { recursive: true });
  renameSync(output, dist);
} finally {
  rmSync(output, { recursive: true, force: true });
}

function buildArchive(commit, destination) {
  const scratch = mkdtempSync(path.join(tmpdir(), 'bonkipelago-version-'));
  try {
    const archive = path.join(scratch, 'source.tar');
    execFileSync('git', ['archive', '--format=tar', `--output=${archive}`, commit], { cwd: repo });
    execFileSync('tar', ['-xf', archive, '-C', scratch]);
    const oldWebsite = path.join(scratch, 'website');
    execFileSync('npm', ['ci'], { cwd: oldWebsite, stdio: 'inherit' });
    execFileSync('npm', ['run', 'build'], { cwd: oldWebsite, stdio: 'inherit' });
    cpSync(path.join(oldWebsite, 'dist'), destination, { recursive: true });
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}
