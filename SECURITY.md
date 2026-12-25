# Security

## Report a problem

Please do not open a public issue. Use [Report a vulnerability](https://github.com/everylunchroo/discord-glass/security/advisories/new) instead. Only the maintainers can read it. Expect a first answer within a week.

Fixes go into the newest release only.

## How the program protects you

- It never asks for administrator rights and never reads your Discord login, messages or settings beyond the list of switched-on themes.
- Theme updates come from this repository's releases over HTTPS. Each file must match the SHA-256 checksum in the release manifest, and the base theme must match a fixed checksum, or nothing is changed.
- Automatic updates replace the style sheet only. The program itself is never updated or run from the internet without you.
- The program is not signed. Releases have `SHA256SUMS.txt` and a GitHub build attestation instead. See [Install](README.md#install) for how to check them.

The checksums protect against damaged or swapped downloads. They do not help if this repository itself is taken over, because the manifest is published here too.
