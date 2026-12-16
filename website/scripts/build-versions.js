import { execFileSync } from 'node:child_process';
import { copyFileSync, mkdtempSync, readFileSync, rmSync, writeFileSync, cpSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const website = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const repo = path.resolve(website, '..');
const dist = path.join(website, 'dist');
const { archives: versions } = JSON.parse(readFileSync(path.join(website, 'site-versions.json'), 'utf8'));
const seen = new Set();
for (const version of versions) {
  if (!/^[a-zA-Z0-9][a-zA-Z0-9._-]*$/.test(version.path) || !/^[a-f0-9]{40}$/.test(version.commit) || seen.has(version.path)) throw new Error('Invalid version entry');
  seen.add(version.path);
}
const inject = (file, prefix) => {
  const html = readFileSync(file, 'utf8');
  if (!html.includes('</head>') || !html.includes('</body>')) throw new Error(`Missing document tags in ${file}`);
  writeFileSync(file, html
    .replace('</head>', `<link rel="stylesheet" href="${prefix}version-switcher.css"></head>`)
    .replace('</body>', `<script src="${prefix}version-switcher.js"></script></body>`));
};
copyFileSync(path.join(website, 'site-versions.json'), path.join(dist, 'site-versions.json'));
copyFileSync(path.join(website, 'scripts/version-switcher.js'), path.join(dist, 'version-switcher.js'));
copyFileSync(path.join(website, 'scripts/version-switcher.css'), path.join(dist, 'version-switcher.css'));
copyFileSync(path.join(website, 'scripts/alsina-ultrajada.ttf'), path.join(dist, 'alsina-ultrajada.ttf'));
inject(path.join(dist, 'index.html'), './');
for (const version of versions) {
  const scratch = mkdtempSync(path.join(tmpdir(), 'bonkipelago-version-'));
  try {
    const archive = path.join(scratch, 'source.tar');
    execFileSync('git', ['archive', '--format=tar', `--output=${archive}`, version.commit], { cwd: repo });
    execFileSync('tar', ['-xf', archive, '-C', scratch]);
    const oldWebsite = path.join(scratch, 'website');
    execFileSync('npm', ['ci'], { cwd: oldWebsite, stdio: 'inherit' });
    execFileSync('npm', ['run', 'build'], { cwd: oldWebsite, stdio: 'inherit' });
    const destination = path.join(dist, version.path);
    cpSync(path.join(oldWebsite, 'dist'), destination, { recursive: true });
    inject(path.join(destination, 'index.html'), '../');
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}
