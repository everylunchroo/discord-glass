// Joins theme/*.css into dist/. "--check" fails when dist/ is out of date.
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const project = JSON.parse(readFileSync(join(root, 'project.json'), 'utf8'));
const { base } = project;
const read = file => readFileSync(file, 'utf8').replace(/\r\n/g, '\n').trim();
const sha256 = text => createHash('sha256').update(text).digest('hex');

const sources = readdirSync(join(root, 'theme')).filter(f => f.endsWith('.css')).sort();
const own = sources.map(f => read(join(root, 'theme', f))).join('\n\n') + '\n';

const themeText = ({ name, themeFile }) => `/**
 * @name ${name}
 * @author ${project.author}
 * @version ${project.version}
 * @description ${project.description}
 * @source https://github.com/${project.repo}
 * @website https://github.com/${project.repo}
 * @updateUrl https://raw.githubusercontent.com/${project.repo}/main/dist/${themeFile}
 */

/* Base theme: ${base.name} by ${base.author}, https://github.com/${base.repo}. Loaded from its author's repository, not copied here. */
@import url("https://cdn.jsdelivr.net/gh/${base.repo}@${base.commit}/${base.path}");

${own}`;

const manifestText = ({ themeFile }, text) => JSON.stringify({
    schema: 1,
    version: project.version,
    theme: { file: themeFile, sha256: sha256(text) },
    base: { name: base.name, author: base.author, url: `https://raw.githubusercontent.com/${base.repo}/${base.commit}/${base.path}`, sha256: base.sha256 },
}, null, 2) + '\n';

// Installs from before the new name look for these two files, and BetterDiscord knows a theme by its @name.
const outputs = Object.fromEntries([project, project.formerly].flatMap(names => {
    const text = themeText(names);
    return [[names.themeFile, text], [names.manifest, manifestText(names, text)]];
}));
const dist = join(root, 'dist');
mkdirSync(dist, { recursive: true });
let stale = false;
for (const [name, text] of Object.entries(outputs)) {
    const file = join(dist, name);
    const current = existsSync(file) ? readFileSync(file, 'utf8') : '';
    if (current === text) continue;
    if (process.argv.includes('--check')) { console.error(`dist/${name} is out of date. Run: node scripts/build-theme.mjs`); stale = true; }
    else { writeFileSync(file, text); console.log(`wrote dist/${name}`); }
}
process.exit(stale ? 1 : 0);
