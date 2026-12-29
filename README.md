<p align="center">
  <img src="docs/images/banner.png" alt="Discord Glass, an unofficial dark theme for Discord" width="100%">
</p>

<p align="center">
  <a href="https://github.com/everylunchroo/discord-glass/releases/latest"><img src="https://img.shields.io/github/v/release/everylunchroo/discord-glass?label=download&color=5865f2" alt="Latest release"></a>
  <a href="https://github.com/everylunchroo/discord-glass/actions/workflows/build.yml"><img src="https://github.com/everylunchroo/discord-glass/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT-5865f2" alt="MIT licence"></a>
</p>

# Discord Glass

**An unofficial fan project. It is not made, approved or supported by Discord.**

Black glass, blurple glow. A quiet dark theme for Discord on Windows and Mac, with an installer that works on the normal Discord app and on Vencord, Equicord, BetterDiscord, Vesktop and Equibop.

- **One small program.** Pick your Discord, press Install. No client mod is needed, and nothing else is downloaded or installed.
- **Stays up to date.** New theme versions arrive by themselves. You can switch that off or go back to the version before.
- **Survives Discord updates.** The theme is carried over when Discord updates itself.
- **Leaves cleanly.** Remove puts every Discord file back exactly as it was.

> [!WARNING]
> Changing the Discord app is against [Discord's Terms of Service](https://discord.com/terms). Use it at your own risk.

![A Discord server with the Discord Glass theme](docs/images/chat.png)

| Friends | Profile |
| --- | --- |
| ![Friends list](docs/images/friends.png) | ![Profile card](docs/images/profile.png) |

People, servers and messages in all pictures are made up.

## Install on Windows

1. Download **[DiscordGlass.exe](https://github.com/everylunchroo/discord-glass/releases/latest/download/DiscordGlass.exe)**.
2. Open it. Tick the Discord apps you want, then press **Install theme**.
3. If Discord is open, the program asks before it closes it.

<img src="docs/images/installer.png" alt="The Discord Glass installer window" width="760">

**Windows will warn you.** The program is not signed, because a signing certificate costs money every year. Windows shows "Windows protected your PC". Press **More info**, then **Run anyway**. To check first that your file is the one built here, compare it with `SHA256SUMS.txt` in the release:

```powershell
Get-FileHash .\DiscordGlass.exe
```

Release files are built in public by [GitHub Actions](.github/workflows/release.yml), except those of 1.6.0, which were built on the maintainer's computer and have checksums only. For the other releases, the GitHub command line tool can prove it:

```powershell
gh attestation verify DiscordGlass.exe --repo everylunchroo/discord-glass
```

## Install on a Mac

For Apple silicon and Intel, macOS 12 or newer. **Nobody has tried this version on a real Mac yet**, see [What works](#what-works).

Open **Terminal** and paste this:

```bash
curl -fsSL https://raw.githubusercontent.com/everylunchroo/discord-glass/main/scripts/install-mac.sh | bash
```

[The script](scripts/install-mac.sh) picks the right file for your Mac, checks it against `SHA256SUMS.txt`, puts **Discord Glass** in the Applications folder of your home folder and opens it. Then tick your Discord and press **Install theme**.

You can also download the file yourself:

1. Get [Apple silicon](https://github.com/everylunchroo/discord-glass/releases/latest/download/DiscordGlass-mac-arm64.zip) (M1 or newer) or [Intel](https://github.com/everylunchroo/discord-glass/releases/latest/download/DiscordGlass-mac-x64.zip), and open the zip.
2. Open **Discord Glass**. macOS says that Apple could not check it. Press **Done**.
3. Open **System Settings**, **Privacy & Security**, scroll down and press **Open Anyway**. You only do this once.

**Why macOS asks.** Only programs from paid Apple developer accounts are notarized, and this one is not. It has a valid signature of its own, so macOS should not call it damaged. If it does, the download is broken: get it again.

| Shortcut | What it does |
| --- | --- |
| Command-I or Return | Install or repair the theme |
| Command-Delete | Remove the theme |
| Command-U | Check for a new version |
| Command-O | Choose Discord's folder |
| Command-M, Command-W, Command-Q | Minimise, close, quit |

The shortcuts are in the menu bar and follow your keyboard layout.

## Theme file only

Already using a client mod? You can skip the program.

| Mod | What to do |
| --- | --- |
| Vencord, Equicord, Vesktop, Equibop | Settings, Themes, Online Themes, and paste `https://raw.githubusercontent.com/everylunchroo/discord-glass/main/dist/DiscordGlass.theme.css` |
| BetterDiscord | Put [`DiscordGlass.theme.css`](https://github.com/everylunchroo/discord-glass/releases/latest/download/DiscordGlass.theme.css) in your themes folder and switch it on |

## What works

Windows 10 (version 1607 or newer), Windows 11, and macOS 12 or newer. Discord itself needs macOS 13.

On Windows:

| Discord | Works | Checked with |
| --- | --- | --- |
| PTB | Yes | 1.0.1241 |
| Canary | Yes | 1.0.1441, and its own update to 1.0.1445 |
| Development | Yes | 1.0.1031, and its own update to 1.0.1065 |
| Equicord | Yes | A real copy on PTB 1.0.1241 |
| Stable | Should | Automatic tests only. It has the same layout as the others |
| Vencord, BetterDiscord, Vesktop, Equibop | Should | Automatic tests only |
| Older Discord versions | Should | Automatic tests only |
| Discord's new "Phoenix" build | No | It has no place for a theme yet, so it is left alone |
| Discord in a browser, other mods | No | |

On a Mac:

| Discord | Works | Checked with |
| --- | --- | --- |
| Stable, Canary | Should | Discord's real Mac files (0.0.429 and 0.0.1681), but not started on a Mac |
| PTB, Development, Vencord, Equicord, BetterDiscord, Vesktop, Equibop | Should | Automatic tests only |
| Discord's new "Phoenix" build, Discord in a browser, other mods | No | |

The Windows checks were done on Windows 11. Windows 10 has not been tried yet. There is no "Insider" version of Discord: its download server only knows Stable, PTB, Canary and Development.

If a Discord version does not look as expected, or blocks changes, the program says so and does not touch it.

## Update, repair, remove

Open **Discord Glass** from the Start menu, or on a Mac from the Applications folder in your home folder.

- **Update:** automatic. A background task looks for a new version every six hours. **Update by itself** switches this off, and **Go back** returns to the version before, until a newer one comes out or you press **Check for a new version**. Downloads use HTTPS and are checked against a checksum before use.
- **New program version:** only the theme updates by itself. To get a newer program, download the new `DiscordGlass.exe`, open it, tick your Discord and press **Repair theme**. On a Mac, run the install line again.
- **Repair:** tick a Discord marked "Needs repair" and press **Repair theme**.
- **Remove:** tick a Discord and press **Remove theme**. When the last one is removed, the task, the Start menu entry and the program's own folder go too.
- **Discord updates on a Mac:** the task puts the theme back right after Discord updates itself. If Discord updated while it was starting, the theme shows the next time you open Discord.

There is also a command line. `DiscordGlass.exe --help` lists everything.

```powershell
.\DiscordGlass.exe list
.\DiscordGlass.exe install --target discord-ptb
.\DiscordGlass.exe uninstall
```

On a Mac:

```bash
"$HOME/Applications/Discord Glass.app/Contents/MacOS/DiscordGlass" list
```

### Coming from Smokeglass

Versions 1.4.0 and 1.4.1 were called Smokeglass. Open `DiscordGlass.exe`, tick your Discord and press **Repair theme**. It removes the old theme first, so you never have two, and it keeps your automatic update choice. The old program goes away with the last Discord you move over. If you do not switch, Smokeglass keeps getting new theme versions. If you added the old theme file or link to a client mod by hand, remove that one yourself.

## What the theme hides

Discord Glass is a tidy theme, so it also removes some things. If you need them, delete the matching rule in [`theme/3-discord-glass.css`](theme/3-discord-glass.css).

- Inbox, Help and DevTools buttons in the title bar
- Nitro in the message list, "New" badges on the Shop, the quest bar
- The New Group DM button and the Active Now column
- The private note on profiles, and mutual server counts in New Message

A few of these are found by their English label, so they stay visible in other languages.

## Something is wrong

| Problem | Try this |
| --- | --- |
| The theme is gone after a Discord update | Open Discord Glass and press **Repair theme** |
| "Close it first" | Quit Discord from the tray icon next to the clock. On a Mac press Command-Q in Discord |
| Discord is not in the list | Press **Discord not listed?** and choose its program file. On a Mac open Discord once first, then choose its folder in `~/Library/Application Support` |
| Part of Discord looks odd | Discord changed something. [Report it](https://github.com/everylunchroo/discord-glass/issues/new/choose) with a picture |
| Discord does not start | Open the program and press **Repair theme**, or run `DiscordGlass.exe uninstall`. If that fails, reinstall Discord. Your account is not affected |

The log is `%LOCALAPPDATA%\DiscordGlass\installer.log`, on a Mac `~/Library/Application Support/DiscordGlass/installer.log`.

## What it does on your computer

For the normal Discord app on Windows it renames `app.asar` to `_app.asar` and puts a small [loader](loader/index.js) in its place, which starts Discord and adds the theme's style sheet. With a client mod it only adds the theme file and switches it on. It does not read your messages, your login or your account, and it sends nothing about you. It talks to GitHub to get theme files, and to nothing else. In a client mod, the mod loads the base theme from the jsDelivr network.

On a Mac it leaves `Discord.app` alone, because a changed app has a broken signature and macOS refuses it. It adds one line to `discord_desktop_core/index.js` in Discord's data folder, `~/Library/Application Support/discord`, which starts the same loader. If the loader is missing, Discord starts without the theme.

Its own files are in `%LOCALAPPDATA%\DiscordGlass`, on a Mac in `~/Library/Application Support/DiscordGlass`. The Mac's background task is `~/Library/LaunchAgents/io.github.everylunchroo.discord-glass.update.plist`.

## Help out

[Report a problem](https://github.com/everylunchroo/discord-glass/issues/new/choose), or read [CONTRIBUTING.md](CONTRIBUTING.md) to change something yourself. For a security problem see [SECURITY.md](SECURITY.md).

## Credits

Discord Glass is built on **[Translucence](https://github.com/CapnKitten/BetterDiscord/tree/master/Themes/Translucence) by [CapnKitten](https://github.com/CapnKitten)**. Translucence has no licence, so none of its code is in this repository or in the releases. It is loaded from CapnKitten's own repository, at one fixed version.

The code here is under the [MIT licence](LICENSE). The licence does not cover Translucence. Discord is a trademark of Discord Inc., which has nothing to do with this project.
