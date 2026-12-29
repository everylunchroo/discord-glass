## What changes, and why

<!-- One or two sentences. Link the issue if there is one: Fixes #123 -->

## How it was checked

<!-- Which Discord and version? Add before and after pictures for theme changes. Hide names and messages. -->

- [ ] `node scripts/build-theme.mjs` was run and `dist/` is committed (theme changes)
- [ ] `node --test tests/loader.test.mjs tests/former-name.test.mjs` passes (loader or theme changes)
- [ ] `dotnet test tests/DiscordGlass.Tests` passes (program or loader changes)
- [ ] `dotnet test tests/DiscordGlass.Mac.Tests` passes (Mac program or shared `Core/` changes)
- [ ] No code was copied from another theme or project without a licence that allows it
