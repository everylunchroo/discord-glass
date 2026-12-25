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
const realExe = process.execPath, realLoad = Module._load;
const folders = [];
process.mainModule = { filename: "" }; // the loader points this at Discord

afterEach(() => {
    Object.defineProperty(process, "execPath", { value: realExe, configurable: true });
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
    const quietFs = { ...originalFs, watch() {} }; // a real watcher would keep the test running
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
