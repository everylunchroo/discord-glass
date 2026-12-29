# Changelog

The theme and the program share one version number.

## 1.6.0

Discord Glass now runs on the Mac.

### Program

- New: a Mac version, for Apple silicon and Intel, macOS 12 or newer. It has the same window, theme, automatic updates, repair, **Go back** and remove as on Windows, for Discord, PTB, Canary, Development, Vencord, Equicord, BetterDiscord, Vesktop and Equibop.
- On a Mac it does not change the Discord app itself. It adds one line to a file in Discord's own data folder, so Discord's signature stays whole and macOS does not call Discord damaged. **Remove theme** takes the line out again.
- Mac menu bar and shortcuts: Command-I installs or repairs, Command-Delete removes, Command-U checks for a new version, Command-O chooses a folder. They follow your keyboard layout.
- The Mac version was tested automatically and with Discord's real Mac files, but **not yet on a real Mac**. Please [report](https://github.com/everylunchroo/discord-glass/issues/new/choose) what you see.
- When Discord is open and the program asks to close it, changing your choice now cancels the question. Before, the button could say Install and still remove the theme.
- If only the automatic update could not be set up, the program says that the theme itself is on.
- The background task repairs first and looks for a new version after that.

### Theme

- The looks have not changed. The Mac gets the same style sheet.

### This release

- The files of 1.6.0 were built on the maintainer's computer, not by GitHub Actions, so they have no build attestation. `SHA256SUMS.txt` is there as always.

## 1.5.0

Smokeglass is now called **Discord Glass**. It is still an unofficial fan project, not made or approved by Discord.

### Program

- New file name: `DiscordGlass.exe`. The Windows task, the Start menu entry and the program's folder have the new name too.
- Takes over from Smokeglass. Tick your Discord and press **Repair theme**: the old theme goes, the new one comes, and your automatic update choice stays.
- Smokeglass 1.4 still gets new theme versions. That is what `manifest.json` and `Smokeglass.theme.css` in the release are for.

### Theme

- New file name: `DiscordGlass.theme.css`. The looks have not changed.
- The theme's own CSS variables start with `--dg-` now.

## 1.4.1

### Program

- After **Go back**, checking for a new version by hand gets the newer theme again. Before, it said everything was up to date.

## 1.4.0

First public release.

### Program

- Finds Discord Stable, PTB, Canary and Development, and Vencord, Equicord, BetterDiscord, Vesktop and Equibop.
- Installs, repairs and removes the theme for the ones you choose. Removing restores every Discord file.
- Keeps the theme when Discord updates itself.
- Updates the theme automatically, checks each download, and can go back one version.
- Leaves Discord versions it does not know untouched.
- Has a window and a command line.

### Theme

- Works by itself in Vencord, Equicord and BetterDiscord.
