// winget.mjs <DiscordGlass.exe> <folder> : writes the winget package files for this version into the folder.
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const [, , exe, folder] = process.argv;
if (!folder) { console.error('Usage: node scripts/winget.mjs <DiscordGlass.exe> <folder>'); process.exit(1); }

const { version, repo, author, description } = JSON.parse(readFileSync(new URL('../project.json', import.meta.url), 'utf8'));
const id = `${repo.split('/')[0]}.DiscordGlass`, home = `https://github.com/${repo}`, schema = '1.28.0';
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
  - discord-glass
Installers:
  - Architecture: neutral
    InstallerUrl: ${home}/releases/download/v${version}/DiscordGlass.exe
    InstallerSha256: ${createHash('sha256').update(readFileSync(exe)).digest('hex').toUpperCase()}`),
    [`${id}.locale.en-US.yaml`]: file('defaultLocale', `PackageLocale: en-US
Publisher: ${author}
PublisherUrl: https://github.com/${author}
PublisherSupportUrl: ${home}/issues
PackageName: Discord Glass
PackageUrl: ${home}
License: MIT
LicenseUrl: ${home}/blob/main/LICENSE
ShortDescription: ${description}
Description: Unofficial fan project, not made or approved by Discord. Adds the Discord Glass theme to the Discord desktop app, or to Vencord, Equicord, BetterDiscord, Vesktop or Equibop, keeps it up to date, and can repair or remove it. It changes Discord's program files, which is against Discord's Terms of Service. Not made or approved by Discord.
ReleaseNotesUrl: ${home}/releases/tag/v${version}
InstallationNotes: Run discord-glass to choose your Discord and add the theme. Run discord-glass uninstall before you remove this package, or the theme stays in Discord.
Tags:
  - discord
  - discord-theme
  - theme`),
};

mkdirSync(folder, { recursive: true });
for (const [name, text] of Object.entries(files)) writeFileSync(join(folder, name), text);
console.log(`wrote ${Object.keys(files).length} files to ${folder}`);
