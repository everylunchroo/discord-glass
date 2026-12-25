using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DiscordGlass.Core;

namespace DiscordGlass.Tests
{
    /// <summary>A throwaway PC: made-up Discord installs below a temp folder, and a pretend release server.</summary>
    internal sealed class FakePc : IDisposable, IDownloader
    {
        public const string Sentinel = "dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX";
        public const string FusesOpen = "001000011", FusesIntegrity = "001010011", FusesOnlyAsar = "001001011";
        public readonly string Root = Path.Combine(Path.GetTempPath(), "discord-glass-" + Guid.NewGuid().ToString("N"));
        public readonly Places Places;
        public readonly Dictionary<string, byte[]> Web = new Dictionary<string, byte[]>();
        private static readonly byte[] BaseCss = Encoding.UTF8.GetBytes(":root{--app-bg:url(x)}");

        public FakePc()
        {
            Places = new Places(Root);
            Directory.CreateDirectory(Places.LocalAppData);
            Directory.CreateDirectory(Places.AppData);
            Publish("9.0.0");
        }

        public Engine Engine() => new Engine(Places, this, useTask: false);

        public byte[] Get(string url) => Web.TryGetValue(url, out byte[]? bytes) ? bytes : throw new System.Net.Http.HttpRequestException("404 " + url);

        public string Publish(string version, string? themeHash = null, string? baseUrl = null)
        {
            string css = "/** @name Discord Glass */\n@import url(\"https://cdn.jsdelivr.net/gh/x/y@z/a.css\");\n.v{content:\"" + version + "\"}";
            baseUrl ??= "https://raw.githubusercontent.com/" + Project.BaseRepo + "/abc/base.css";
            Web[baseUrl] = BaseCss;
            Web[Project.ReleaseFile(version, Project.ThemeFile)] = Encoding.UTF8.GetBytes(css);
            Web[Project.LatestManifest] = Encoding.UTF8.GetBytes(Json.Write(new Dictionary<string, object>
            {
                ["schema"] = 1, ["version"] = version,
                ["theme"] = new { file = Project.ThemeFile, sha256 = themeHash ?? Files.Sha256(Encoding.UTF8.GetBytes(css)) },
                ["base"] = new { url = baseUrl, sha256 = Files.Sha256(BaseCss) },
            }));
            return css;
        }

        public string Discord(string folder = "Discord", string version = "1.0.9100", string? fuses = FusesOpen, string electron = "44.9.3", bool cutShort = false)
        {
            string root = Path.Combine(Places.LocalAppData, folder), app = Path.Combine(root, "app-" + version), resources = Path.Combine(app, "resources");
            Directory.CreateDirectory(resources);
            File.WriteAllBytes(Path.Combine(app, folder + ".exe"), Exe(fuses, electron));
            byte[] asar = Asar("{\"name\":\"discord\",\"main\":\"bundle.js\"}", "// discord " + version);
            File.WriteAllBytes(Path.Combine(resources, "app.asar"), cutShort ? asar.Take(asar.Length - 5).ToArray() : asar);
            string channel = folder == "Discord" ? "stable" : folder.Substring(7).ToLowerInvariant();
            File.WriteAllText(Path.Combine(resources, "build_info.json"), "{\"releaseChannel\":\"" + channel + "\",\"version\":\"" + version + "\"}");
            return resources;
        }

        /// <summary>Turns a stock install into one that a client mod has patched, the way each mod's own installer does.</summary>
        public static void AddMod(string resources, string shim)
        {
            File.Move(Path.Combine(resources, "app.asar"), Path.Combine(resources, "_app.asar"));
            Directory.CreateDirectory(Path.Combine(resources, "app.asar"));
            File.WriteAllText(Path.Combine(resources, "app.asar", "index.js"), shim);
        }

        public string Write(string relative, string text)
        {
            string file = Path.Combine(Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
            return file;
        }

        /// <summary>Every file below the fake PC with its hash, leaving out this program's own folder.</summary>
        public Dictionary<string, string> Snapshot() => Directory.GetFiles(Root, "*", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(Places.Home + "\\")).ToDictionary(f => f.Substring(Root.Length), f => Files.Sha256(File.ReadAllBytes(f)));

        private static byte[] Exe(string? fuses, string electron)
        {
            var bytes = new List<byte>(Encoding.ASCII.GetBytes("MZ" + new string('d', 5000) + "Electron/" + electron + new string('.', 300)));
            if (fuses != null) bytes.AddRange(Encoding.ASCII.GetBytes(Sentinel).Concat(new byte[] { 1, (byte)fuses.Length }).Concat(Encoding.ASCII.GetBytes(fuses)));
            bytes.AddRange(new byte[200]);
            return bytes.ToArray();
        }

        private static byte[] Asar(string package, string bundle)
        {
            string header = $"{{\"files\":{{\"package.json\":{{\"size\":{package.Length},\"offset\":\"0\"}},\"bundle.js\":{{\"size\":{bundle.Length},\"offset\":\"{package.Length}\"}}}}}}";
            int padded = (header.Length + 3) / 4 * 4;
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write(4); writer.Write(padded + 8); writer.Write(padded + 4); writer.Write(header.Length);
            writer.Write(Encoding.ASCII.GetBytes(header.PadRight(padded, '\0') + package + bundle));
            return stream.ToArray();
        }

        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }
}
