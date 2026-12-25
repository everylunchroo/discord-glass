# Changelog

The theme and the program share one version number.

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
