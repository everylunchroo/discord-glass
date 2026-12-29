#!/bin/bash
# Downloads the newest Discord Glass for this Mac, checks it, puts it in ~/Applications and opens it.
# Needs no administrator rights. DISCORD_GLASS_FILES points it at other files.
set -euo pipefail

files="${DISCORD_GLASS_FILES:-https://github.com/everylunchroo/discord-glass/releases/latest/download}"
apps="$HOME/Applications"
app="$apps/Discord Glass.app"

fail() { echo "Discord Glass was not installed: $1" >&2; exit 1; }

[ "$(uname -s)" = Darwin ] || fail "this script is for macOS."
[ "$(sw_vers -productVersion | cut -d. -f1)" -ge 12 ] || fail "it needs macOS 12 or newer."

# uname reports Intel inside a translated Terminal, so ask the processor itself.
if [ "$(sysctl -n hw.optional.arm64 2>/dev/null || true)" = 1 ]; then cpu=arm64; else cpu=x64; fi
zip="DiscordGlass-mac-$cpu.zip"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
cd "$work"

echo "Downloading $zip"
curl -fsSL --retry 3 -o "$zip" "$files/$zip" || fail "the download did not work."
curl -fsSL --retry 3 -o SHA256SUMS.txt "$files/SHA256SUMS.txt" || fail "the checksums could not be downloaded."
wanted="$(awk -v name="$zip" '$2 == name || $2 == "*" name { print $1 }' SHA256SUMS.txt)"
found="$(shasum -a 256 "$zip" | cut -d' ' -f1)"
[ -n "$wanted" ] && [ "$wanted" = "$found" ] || fail "the download is damaged. Try again."

/usr/bin/ditto -x -k "$zip" new
/usr/bin/codesign --verify --deep --strict "new/Discord Glass.app" \
  || echo "macOS does not accept the app's signature. If it does not open, please report that." >&2

mkdir -p "$apps"
rm -rf "$app.new"
mv "new/Discord Glass.app" "$app.new"
rm -rf "$app"
mv "$app.new" "$app"
echo "Installed in $app"
open "$app"
