// winget.mjs <Smokeglass.exe> <folder> : writes the winget package files for this version into the folder.
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const [, , exe, folder] = process.argv;
if (!folder) { console.error('Usage: node scripts/winget.mjs <Smokeglass.exe> <folder>'); process.exit(1); }

const { version, repo, author, description } = JSON.parse(readFileSync(new URL('../project.json', import.meta.url), 'utf8'));
const id = `${repo.split('/')[0]}.Smokeglass`, home = `https://github.com/${repo}`, schema = '1.9.0';
const file = (type, body) => `# yaml-language-server: $schema=https://aka.ms/winget-manifest.${type}.${schema}.schema.json
PackageIdentifier: ${id}
PackageVersion: ${version}
${body}
ManifestType: ${type}
ManifestVersion: ${schema}
`;

const files = {
    [`${id}.yaml`]: file('version', 'DefaultLocale: en-US'),
    [`${id}.installer.yaml`]: file('installer', `InstallerType: portable
MinimumOSVersion: 10.0.14393.0
Commands:
  - smokeglass
Installers:
  - Architecture: neutral
    InstallerUrl: ${home}/releases/download/v${version}/Smokeglass.exe
    InstallerSha256: ${createHash('sha256').update(readFileSync(exe)).digest('hex').toUpperCase()}`),
    [`${id}.locale.en-US.yaml`]: file('defaultLocale', `PackageLocale: en-US
Publisher: ${author}
PackageName: Smokeglass
PackageUrl: ${home}
License: MIT
LicenseUrl: ${home}/blob/main/LICENSE
ShortDescription: ${description}
ReleaseNotesUrl: ${home}/releases/tag/v${version}
Tags:
  - discord
  - discord-theme
  - theme`),
};

mkdirSync(folder, { recursive: true });
for (const [name, text] of Object.entries(files)) writeFileSync(join(folder, name), text);
console.log(`wrote ${Object.keys(files).length} files to ${folder}`);
