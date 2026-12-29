"use strict";
/*
 * Discord Glass theme loader. On Windows Discord's main process runs this file first; it then starts the untouched
 * Discord from _app.asar. On a Mac one line in Discord's own core module calls start(), just before the main window
 * is made. Nothing here may stop Discord from starting, so every hook is guarded.
 * Kept to old syntax on purpose: older Discord versions ship an older Electron.
 */
const path = require("path");
const fs = require("original-fs");
const electron = require("electron");
const app = electron.app;

const isMac = process.platform === "darwin";
const config = (isMac ? { home: path.dirname(__dirname) } : readJson(path.join(__dirname, "config.json"))) || {};
const home = config.home || "";
const themeDir = path.join(home, "theme");
const cssFile = path.join(themeDir, "active.css");
const LOADER_FILES = ["index.js", "package.json", "config.json"];
const FUSE_SENTINEL = Buffer.from("dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX");
const FUSE_ASAR_INTEGRITY = 4;
const FUSE_ONLY_ASAR = 5;
const FUSE_ON = 0x31;
const MAC_MARK = "/*discord-glass*/";
const MAC_STOCK_CORE = "module.exports = require('./core.asar');";

function readJson(file) {
    try { return JSON.parse(fs.readFileSync(file, "utf8")); } catch (_) { return null; }
}

function log(message) {
    try { fs.appendFileSync(path.join(home, "loader.log"), new Date().toISOString() + " " + message + "\n"); } catch (_) { /* logging must not matter */ }
}

function guarded(name, fn) {
    return function () {
        try { return fn.apply(null, arguments); } catch (err) { log(name + ": " + (err && err.message)); }
    };
}

function isDiscordPage(url) {
    try {
        const u = new URL(url);
        return u.protocol === "https:" && /(^|\.)(discord|discordapp)\.com$/.test(u.hostname);
    } catch (_) { return false; }
}

/* A <style> at the end of the page, so the theme wins the same ties it wins in client mods. */
function injectScript(css) {
    return "(function(){var id='discord-glass',s=document.getElementById(id);" +
        "if(!s){s=document.createElement('style');s.id=id;document.documentElement.appendChild(s);}" +
        "s.textContent=" + JSON.stringify(css) + ";})()";
}

function applyTo(contents) {
    if (contents.isDestroyed() || !isDiscordPage(contents.getURL())) return;
    const css = fs.readFileSync(cssFile, "utf8");
    contents.executeJavaScript(injectScript(css)).then(guarded("health", markHealthy), function (err) { log("inject: " + err.message); });
}

function markHealthy() {
    const dir = path.join(home, "health");
    fs.mkdirSync(dir, { recursive: true });
    const record = { discord: isMac ? "app-" + app.getVersion() : path.basename(path.dirname(process.execPath)), at: new Date().toISOString() };
    fs.writeFileSync(path.join(dir, (config.target || "discord") + ".json"), JSON.stringify(record));
}

/* A theme update shows up in open windows without a restart. */
function watchTheme() {
    let timer = null;
    const watcher = fs.watch(themeDir, function () {
        clearTimeout(timer);
        timer = setTimeout(guarded("reload", function () { electron.webContents.getAllWebContents().forEach(applyTo); }), 500);
    });
    watcher.on("error", function () { /* the theme was removed while Discord is open */ });
}

function versionParts(name) { return name.slice(4).split(".").map(Number); }

function isNewer(a, b) {
    const x = versionParts(a), y = versionParts(b);
    for (let i = 0; i < Math.max(x.length, y.length); i++) {
        if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) > (y[i] || 0);
    }
    return false;
}

/* True only when the new Discord build is known to start with a loader folder in place. */
function allowsLoader(exe) {
    const fd = fs.openSync(exe, "r");
    try {
        const chunk = Buffer.alloc(8 * 1024 * 1024);
        const overlap = FUSE_SENTINEL.length + 16;
        for (let pos = 0; ;) {
            const n = fs.readSync(fd, chunk, 0, chunk.length, pos);
            const at = chunk.subarray(0, n).indexOf(FUSE_SENTINEL);
            if (at >= 0 && at + overlap <= n) {
                const wire = at + FUSE_SENTINEL.length, count = chunk[wire + 1];
                if (chunk[wire] !== 1 || count <= FUSE_ONLY_ASAR) return false;
                return chunk[wire + 2 + FUSE_ASAR_INTEGRITY] !== FUSE_ON && chunk[wire + 2 + FUSE_ONLY_ASAR] !== FUSE_ON;
            }
            if (n < chunk.length) return false;
            pos += n - overlap;
        }
    } finally { fs.closeSync(fd); }
}

/* Quitting halfway through a Discord update leaves a short app.asar; such a file is not ready to be moved. */
function isCompleteAsar(file) {
    const fd = fs.openSync(file, "r");
    try {
        const head = Buffer.alloc(16);
        if (fs.readSync(fd, head, 0, 16, 0) < 16) return false;
        const size = fs.fstatSync(fd).size, base = 8 + head.readUInt32LE(4), length = head.readUInt32LE(12);
        if (length > size) return false;
        const json = Buffer.alloc(length);
        fs.readSync(fd, json, 0, length, 16);
        return endOf(JSON.parse(json.toString("utf8")), base) <= size;
    } catch (_) { return false; } finally { fs.closeSync(fd); }
}

function endOf(node, base) {
    return Object.keys(node.files).reduce(function (end, name) {
        const item = node.files[name];
        return Math.max(end, item.files ? endOf(item, base) : item.offset === undefined ? 0 : base + Number(item.offset) + item.size);
    }, 0);
}

/* Discord updates itself into a new app-x.y.z folder. Before it restarts there, put the loader in that folder too. */
function carryForward() {
    if (!fs.existsSync(path.join(__dirname, "config.json"))) return; /* removed while Discord was open */
    const currentDir = path.dirname(process.execPath);
    const root = path.dirname(currentDir);
    const newest = fs.readdirSync(root)
        .filter(function (n) { return /^app-\d+(\.\d+)+$/.test(n); })
        .reduce(function (a, b) { return isNewer(b, a) ? b : a; }, path.basename(currentDir));
    if (newest === path.basename(currentDir)) return;

    const resources = path.join(root, newest, "resources");
    const asar = path.join(resources, "app.asar"), original = path.join(resources, "_app.asar");
    if (!fs.existsSync(asar) || !fs.statSync(asar).isFile()) return;
    if (fs.existsSync(original) || fs.existsSync(path.join(resources, "app"))) return;
    if (!isCompleteAsar(asar)) { log(newest + ": update not finished, left alone"); return; }
    if (!allowsLoader(path.join(root, newest, path.basename(process.execPath)))) { log(newest + ": unknown Discord build, left alone"); return; }

    /* Finished under another name first. If only the first rename happens, the installer knows this name and undoes it. */
    const incoming = asar + ".discord-glass-new";
    clear(incoming);
    try {
        fs.mkdirSync(incoming);
        LOADER_FILES.forEach(function (f) { writeToDisk(path.join(incoming, f), fs.readFileSync(path.join(__dirname, f))); });
        swapIn(incoming, asar, original);
    } catch (err) {
        if (fs.existsSync(asar)) clear(incoming); /* otherwise it is the mark that lets the installer undo this */
        throw err;
    }
    log("carried forward to " + newest);
}

function swapIn(incoming, asar, original) {
    fs.renameSync(asar, original);
    try { fs.renameSync(incoming, asar); } catch (err) {
        fs.renameSync(original, asar);
        throw err;
    }
}

/* Waits for the disk, so a power cut cannot leave a loader with empty files. */
function writeToDisk(file, data) {
    const fd = fs.openSync(file, "w");
    try {
        fs.writeSync(fd, data, 0, data.length);
        fs.fsyncSync(fd);
    } finally { fs.closeSync(fd); }
}

function clear(folder) {
    LOADER_FILES.forEach(function (f) { try { fs.unlinkSync(path.join(folder, f)); } catch (_) { /* not there */ } });
    try { fs.rmdirSync(folder); } catch (_) { /* not there */ }
}

/*
 * Mac: app-x.y.z/modules/discord_desktop_core-N/discord_desktop_core/index.js, or x.y.z/modules/discord_desktop_core/index.js
 * in older versions. Both the version and N change when Discord updates itself, so every untouched one gets our line.
 */
function coreFiles(root) {
    const found = [];
    list(root).filter(function (n) { return /^(app-)?\d+(\.\d+)+$/.test(n); }).forEach(function (version) {
        const modules = path.join(root, version, "modules");
        list(modules).filter(function (n) { return n.startsWith("discord_desktop_core"); }).forEach(function (n) {
            [path.join(modules, n, "index.js"), path.join(modules, n, "discord_desktop_core", "index.js")].forEach(function (f) { if (fs.existsSync(f)) found.push(f); });
        });
    });
    return found;
}

function list(folder) {
    try { return fs.readdirSync(folder); } catch (_) { return []; }
}

function carryForwardMac(coreFolder) {
    const own = fs.readFileSync(path.join(coreFolder, "index.js"), "utf8"), line = own.slice(0, own.indexOf("\n") + 1);
    if (!line.startsWith(MAC_MARK)) return; /* removed while Discord was open */
    const at = coreFolder.split(path.sep).lastIndexOf("modules");
    coreFiles(coreFolder.split(path.sep).slice(0, at - 1).join(path.sep)).forEach(function (file) {
        const text = fs.readFileSync(file, "utf8");
        if (text.trim() !== MAC_STOCK_CORE || !fs.existsSync(path.join(path.dirname(file), "core.asar"))) return;
        const incoming = file + ".discord-glass-new-" + process.pid; /* the update task may be writing its own */
        writeToDisk(incoming, Buffer.from(line + text));
        fs.renameSync(incoming, file);
        log("carried forward to " + file);
    });
}

function hook(carry) {
    if (!fs.existsSync(cssFile)) return log("no theme file, Discord starts without it");
    app.on("web-contents-created", function (_event, contents) {
        contents.on("dom-ready", guarded("inject", function () { applyTo(contents); }));
    });
    app.on("before-quit", guarded("carry forward", carry));
    guarded("watch", watchTheme)();
}

if (isMac) {
    exports.start = guarded("hooks", function (target, coreFolder) {
        config.target = target;
        hook(function () { carryForwardMac(coreFolder); });
    });
} else {
    guarded("hooks", hook)(carryForward);

    const discord = path.join(__dirname, "..", "_app.asar");
    const entry = path.join(discord, require(path.join(discord, "package.json")).main);
    app.setAppPath(discord);
    require.main.filename = entry;
    require(entry);
}
