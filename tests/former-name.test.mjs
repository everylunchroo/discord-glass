// Installs of Smokeglass 1.4 accept a release only when all of this holds. Their program cannot be changed any more.
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import test from "node:test";

const dist = name => readFileSync(new URL("../dist/" + name, import.meta.url), "utf8");
const sha256 = text => createHash("sha256").update(text).digest("hex");
const project = JSON.parse(readFileSync(new URL("../project.json", import.meta.url), "utf8"));

test("manifest.json is what the old program reads", () => {
    const manifest = JSON.parse(dist("manifest.json"));
    assert.equal(manifest.schema, 1);
    assert.equal(manifest.version, project.version);
    assert.equal(manifest.theme.file, "Smokeglass.theme.css");
    assert.equal(manifest.theme.sha256, sha256(dist("Smokeglass.theme.css")));
    assert.ok(manifest.base.url.startsWith("https://raw.githubusercontent.com/CapnKitten/BetterDiscord/"));
});

test("the old theme file keeps its name, or BetterDiscord would switch it off", () => {
    const [was, now] = [dist("Smokeglass.theme.css"), dist("DiscordGlass.theme.css")];
    assert.match(was, /^ \* @name Smokeglass$/m);
    assert.match(was, /^ \* @updateUrl \S+\/Smokeglass\.theme\.css$/m);
    assert.equal(was.replaceAll("Smokeglass.theme.css", "DiscordGlass.theme.css").replace("@name Smokeglass", "@name " + project.name), now);
});

test("the old program never takes the new loader for its own or for a client mod", () => {
    for (const file of ["index.js", "package.json"]) assert.doesNotMatch(readFileSync(new URL("../loader/" + file, import.meta.url), "utf8"), /smokeglass|vencord|equicord|betterdiscord/i);
});
