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

**Windows:** download **DiscordGlass.exe** and open it. Windows warns about it because it is not signed: press **More info**, then **Run anyway**. [More about that, and how to check the file](https://github.com/${repo}#install-on-windows).

**Mac:** open Terminal and paste this. It picks the right file for your Mac, checks it and opens the program.

\`\`\`bash
curl -fsSL https://raw.githubusercontent.com/${repo}/main/scripts/install-mac.sh | bash
\`\`\`

Or download **DiscordGlass-mac-arm64.zip** (Apple silicon) or **DiscordGlass-mac-x64.zip** (Intel). The app is not notarized by Apple, so macOS blocks a download the first time: open **System Settings**, **Privacy & Security**, and press **Open Anyway**. [More about that](https://github.com/${repo}#install-on-a-mac).

Discord Glass is a fan project, not made or approved by Discord. Changing the Discord app is against Discord's Terms of Service. Use it at your own risk.`);
