# Contributing

Thank you for helping. Small, focused changes are easiest to accept. For anything big, open an issue first so we can agree on it.

## Report a problem

Use the [issue forms](https://github.com/everylunchroo/discord-glass/issues/new/choose). Include the output of `DiscordGlass.exe list` and a picture if it is about looks. Hide names, messages and account details in pictures. Never post your Discord token or your settings files.

## Set up

You need Windows, [Node.js](https://nodejs.org) 20 or newer and the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer.

```powershell
node scripts/build-theme.mjs
node --test tests/loader.test.mjs tests/former-name.test.mjs
dotnet test tests/DiscordGlass.Tests
dotnet build src/DiscordGlass -c Release
```

The program ends up in `src/DiscordGlass/bin/Release/net462/DiscordGlass.exe`.

| Folder | What is in it |
| --- | --- |
| `theme/` | The style sheets. Edit these |
| `dist/` | The finished theme and its checksums. Made by `scripts/build-theme.mjs`, do not edit |
| `loader/` | The script that adds the theme to the normal Discord app |
| `src/` | The installer and launcher |
| `tests/` | Tests that use a made-up PC in a temporary folder |

## Try it without touching your Discord

Every command accepts `--root <folder>`. The program then looks for Discord in `<folder>\Local`, `<folder>\Roaming` and `<folder>\ProgramData` only. Copy a Discord folder there and test on the copy. Add `--no-task` so no Windows task is made.

```powershell
.\DiscordGlass.exe install --root C:\test-pc --no-task
```

## Theme changes

- Edit `theme/`, run `node scripts/build-theme.mjs`, and commit `dist/` too.
- Do not copy code from Translucence or other themes into this repository. Translucence has no licence, so we only load it from its author.
- Prefer `[class*="name_"]` over full class names. Discord changes the part after the underscore.

## Pull requests

1. Fork the repository and make a branch.
2. Add or change a test when you change what the program does.
3. Run the three commands above.
4. Open the pull request and fill in the template.

By sending a change you agree that it is published under the [MIT licence](LICENSE).

## Release (maintainers)

1. Set the version in `project.json`, add a section to `CHANGELOG.md`, run `node scripts/build-theme.mjs`, commit.
2. Push a tag: `git tag v1.5.0`, then `git push origin v1.5.0`.
3. The release workflow tests, builds and publishes everything. Installed copies pick the theme up within six hours.

The project was called Smokeglass until 1.4.1. Those installs only accept `manifest.json` and `Smokeglass.theme.css`, so `scripts/build-theme.mjs` makes them for every release. Do not remove them, and never make another repository called `smokeglass`: it would break the old addresses.
