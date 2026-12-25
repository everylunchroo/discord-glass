// release-notes.mjs <tag> : prints the changelog section for the tag. Fails when tag, project.json and CHANGELOG.md disagree.
import { readFileSync } from 'node:fs';

const tag = process.argv[2] ?? '';
const read = name => readFileSync(new URL(`../${name}`, import.meta.url), 'utf8').replace(/\r\n/g, '\n');
const { version, repo } = JSON.parse(read('project.json'));
const section = read('CHANGELOG.md').split(/^## /m).find(part => part.startsWith(version + '\n'));

if (tag !== `v${version}`) { console.error(`Tag ${tag} does not match version ${version} in project.json.`); process.exit(1); }
if (!section) { console.error(`CHANGELOG.md has no section "## ${version}".`); process.exit(1); }

console.log(`${section.slice(version.length).trim()}

### Install

Download **DiscordGlass.exe** and open it. Windows warns about it because it is not signed: press **More info**, then **Run anyway**. [More about that, and how to check the file](https://github.com/${repo}#install).

Discord Glass is a fan project, not made or approved by Discord. Changing the Discord app is against Discord's Terms of Service. Use it at your own risk.`);
