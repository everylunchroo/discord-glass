// Runs the loader against made-up Discord folders, with a stand-in for Electron: node --test tests/
import assert from "node:assert/strict";
import fs from "node:fs";
import Module, { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import { afterEach, test } from "node:test";
import { fileURLToPath } from "node:url";

const LOADER = path.join(path.dirname(fileURLToPath(import.meta.url)), "..", "loader");
const FUSES_OPEN = "001000011", FUSES_INTEGRITY = "001010011";
const realExe = process.execPath, realLoad = Module._load, realPlatform = process.platform;
const folders = [];
process.mainModule = { filename: "" }; // the loader points this at Discord

afterEach(() => {
    Object.defineProperty(process, "execPath", { value: realExe, configurable: true });
    Object.defineProperty(process, "platform", { value: realPlatform, configurable: true });
    Module._load = realLoad;
    while (folders.length) fs.rmSync(folders.pop(), { recursive: true, force: true });
});

function asar() {
    const body = '{"main":"x.js"}';
    const header = JSON.stringify({ files: { "package.json": { size: body.length, offset: "0" } } });
    const padded = Math.ceil(header.length / 4) * 4, head = Buffer.alloc(16);
    [4, padded + 8, padded + 4, header.length].forEach((n, i) => head.writeUInt32LE(n, i * 4));
    return Buffer.concat([head, Buffer.from(header.padEnd(padded, "\0") + body)]);
}

function appFolder(root, version, fuses) {
    const resources = path.join(root, "app-" + version, "resources");
    fs.mkdirSync(resources, { recursive: true });
    fs.writeFileSync(path.join(root, "app-" + version, "Discord.exe"), "MZ" + "dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX\x01\x09" + fuses + " ".repeat(200));
    fs.writeFileSync(path.join(resources, "app.asar"), asar());
    return resources;
}

/* Starts the loader from app-1.0.1 and returns its folders and what it does when Discord quits. */
function start(fuses = FUSES_OPEN, originalFs = fs) {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "discord-glass-loader-"));
    folders.push(root);
    const current = appFolder(root, "1.0.1", FUSES_OPEN), next = appFolder(root, "1.0.2", fuses);
    const discord = path.join(current, "_app.asar"), loader = path.join(current, "app.asar"), home = path.join(root, "home");
    fs.rmSync(loader);
    fs.cpSync(LOADER, loader, { recursive: true });
    fs.writeFileSync(path.join(loader, "config.json"), JSON.stringify({ owner: "discord-glass", home, target: "discord-stable" }));
    fs.mkdirSync(discord);
    fs.writeFileSync(path.join(discord, "package.json"), '{"main":"start.js"}');
    fs.writeFileSync(path.join(discord, "start.js"), "globalThis.discordStarted = true;");
    fs.mkdirSync(path.join(home, "theme"), { recursive: true });
    fs.writeFileSync(path.join(home, "theme", "active.css"), "a{}");

    const events = {};
    const electron = { app: { on: (name, fn) => { events[name] = fn; }, setAppPath() {} }, webContents: { getAllWebContents: () => [] } };
    const quietFs = { ...originalFs, watch: () => ({ on() {} }) }; // a real watcher would keep the test running
    Module._load = function (name) {
        return name === "electron" ? electron : name === "original-fs" ? quietFs : realLoad.apply(this, arguments);
    };
    Object.defineProperty(process, "execPath", { value: path.join(root, "app-1.0.1", "Discord.exe"), configurable: true });
    const require = createRequire(import.meta.url);
    globalThis.discordStarted = false;
    require(path.join(loader, "index.js"));
    return { next, loader, quit: () => events["before-quit"](), log: () => { try { return fs.readFileSync(path.join(home, "loader.log"), "utf8"); } catch { return ""; } } };
}

const untouched = (next) => assert.deepEqual([fs.readdirSync(next), fs.readFileSync(path.join(next, "app.asar"))], [["app.asar"], asar()]);

test("Discord starts, and an update gets the loader when Discord quits", () => {
    const { next, loader, quit } = start();
    assert.equal(globalThis.discordStarted, true);
    quit();
    assert.deepEqual(fs.readdirSync(next).sort(), ["_app.asar", "app.asar"]);
    assert.deepEqual(fs.readFileSync(path.join(next, "_app.asar")), asar());
    for (const file of ["index.js", "package.json", "config.json"]) {
        assert.deepEqual(fs.readFileSync(path.join(next, "app.asar", file)), fs.readFileSync(path.join(loader, file)));
    }
});

test("an unknown Discord build is left alone", () => {
    const { next, quit, log } = start(FUSES_INTEGRITY);
    quit();
    untouched(next);
    assert.match(log(), /unknown Discord build/);
});

test("a loader that cannot be written never moves Discord's own file", () => {
    const moved = [];
    const { next, quit } = start(FUSES_OPEN, {
        ...fs,
        writeSync(fd, data, ...rest) { if (Buffer.isBuffer(data)) throw new Error("disk full"); return fs.writeSync(fd, data, ...rest); },
        copyFileSync() { throw new Error("disk full"); },
        renameSync(from, to) { moved.push(path.basename(from)); fs.renameSync(from, to); },
    });
    quit();
    untouched(next);
    assert.deepEqual(moved, []);
});

test("a swap that cannot be undone either leaves the mark the installer looks for", () => {
    const { next, quit } = start(FUSES_OPEN, {
        ...fs,
        renameSync(from, to) { if (path.basename(to) === "app.asar") throw new Error("locked"); fs.renameSync(from, to); },
    });
    quit();
    assert.deepEqual(fs.readdirSync(next).sort(), ["_app.asar", "app.asar.discord-glass-new"]);
});

test("a failed swap puts Discord's own file back", () => {
    const { next, quit } = start(FUSES_OPEN, {
        ...fs,
        mkdirSync(folder, options) { if (path.basename(folder) === "app.asar") throw new Error("locked"); return fs.mkdirSync(folder, options); },
        renameSync(from, to) { if (from.endsWith(".discord-glass-new")) throw new Error("locked"); fs.renameSync(from, to); },
    });
    quit();
    untouched(next);
});

/* A Mac: the loader is in the program's own folder, and one line in Discord's core module starts it. */
const STOCK_CORE = "module.exports = require('./core.asar');\n";

function macCore(root, version, module) {
    const folder = path.join(root, "discord", version, "modules", module, ...(version.startsWith("app-") ? ["discord_desktop_core"] : []));
    fs.mkdirSync(folder, { recursive: true });
    fs.writeFileSync(path.join(folder, "core.asar"), "core");
    fs.writeFileSync(path.join(folder, "index.js"), STOCK_CORE);
    return path.join(folder, "index.js");
}

function startMac() {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "discord-glass-loader-")), home = path.join(root, "DiscordGlass");
    folders.push(root);
    fs.mkdirSync(path.join(home, "theme"), { recursive: true });
    fs.mkdirSync(path.join(home, "loader"));
    fs.writeFileSync(path.join(home, "theme", "active.css"), "a{color:red}");
    fs.copyFileSync(path.join(LOADER, "index.js"), path.join(home, "loader", "index.js"));
    const core = macCore(root, "app-0.0.429", "discord_desktop_core-1");
    const line = `/*discord-glass*/try{require(${JSON.stringify(path.join(home, "loader", "index.js"))}).start("discord-stable",__dirname)}catch(_){}\n`;
    fs.writeFileSync(core, line + STOCK_CORE);

    const events = {};
    const electron = { app: { on: (name, fn) => { events[name] = fn; }, getVersion: () => "0.0.429" }, webContents: { getAllWebContents: () => [] } };
    Object.defineProperty(process, "platform", { value: "darwin", configurable: true });
    Module._load = function (name) {
        if (name === "./core.asar") return { startup: true };
        return name === "electron" ? electron : name === "original-fs" ? { ...fs, watch: () => ({ on() {} }) } : realLoad.apply(this, arguments);
    };
    const exported = createRequire(import.meta.url)(core);
    return { root, home, core, line, events, exported };
}

test("Mac: Discord's core module still exports what it did, and the theme goes into Discord's pages only", async () => {
    const { home, events, exported } = startMac();
    assert.deepEqual(exported, { startup: true });
    const ran = [];
    for (const url of ["https://discord.com/app", "https://example.com/"]) {
        const page = {};
        events["web-contents-created"]({}, { on: (name, fn) => { page[name] = fn; }, isDestroyed: () => false, getURL: () => url, executeJavaScript: async (js) => { ran.push(js); } });
        page["dom-ready"]();
    }
    await new Promise(setImmediate);
    assert.equal(ran.length, 1);
    assert.match(ran[0], /a\{color:red\}/);
    assert.equal(JSON.parse(fs.readFileSync(path.join(home, "health", "discord-stable.json"), "utf8")).discord, "app-0.0.429");
});

test("Mac: an update gets the line when Discord quits, other mods do not", () => {
    const { root, line, events } = startMac();
    const updated = [macCore(root, "app-0.0.429", "discord_desktop_core-2"), macCore(root, "app-0.0.430", "discord_desktop_core-1"), macCore(root, "0.0.431", "discord_desktop_core")];
    const mod = macCore(root, "app-0.0.432", "discord_desktop_core-1");
    fs.writeFileSync(mod, "require('mod');\n" + STOCK_CORE);
    events["before-quit"]();
    for (const file of updated) assert.equal(fs.readFileSync(file, "utf8"), line + STOCK_CORE);
    assert.equal(fs.readFileSync(mod, "utf8"), "require('mod');\n" + STOCK_CORE);
});

test("Mac: a theme removed while Discord is open is not carried forward", () => {
    const { root, core, events } = startMac();
    const updated = macCore(root, "app-0.0.430", "discord_desktop_core-1");
    fs.writeFileSync(core, STOCK_CORE);
    events["before-quit"]();
    assert.equal(fs.readFileSync(updated, "utf8"), STOCK_CORE);
});

test("Mac: Discord starts when the loader is gone", () => {
    const { core, home } = startMac();
    fs.rmSync(home, { recursive: true });
    const require = createRequire(import.meta.url);
    delete require.cache[core];
    delete require.cache[path.join(home, "loader", "index.js")];
    assert.deepEqual(require(core), { startup: true });
});
