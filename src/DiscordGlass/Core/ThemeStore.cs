using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace DiscordGlass.Core
{
    /// <summary>What a release says about its files. Nothing is used before it matches these hashes.</summary>
    internal sealed class Manifest
    {
        private static readonly Regex Hash = new Regex("^[0-9a-f]{64}$");

        public Manifest(string text)
        {
            var data = Json.ParseObject(text);
            if (Convert.ToInt32(data["schema"]) != 1) throw new FormatException("This update needs a newer version of the installer.");
            var theme = (IDictionary<string, object>)data["theme"];
            var source = (IDictionary<string, object>)data["base"];
            Version = System.Version.Parse((string)data["version"]).ToString();
            ThemeSha256 = CheckHash((string)theme["sha256"]);
            BaseSha256 = CheckHash((string)source["sha256"]);
            BaseUrl = (string)source["url"];
            if ((string)theme["file"] != Project.ThemeFile) throw new FormatException("The update names an unexpected file.");
            if (!BaseUrl.StartsWith("https://raw.githubusercontent.com/" + Project.BaseRepo + "/", StringComparison.Ordinal)) throw new FormatException("The update names an unexpected address.");
        }

        public string Version { get; }
        public string ThemeSha256 { get; }
        public string BaseSha256 { get; }
        public string BaseUrl { get; }

        private static string CheckHash(string value) => Hash.IsMatch(value) ? value : throw new FormatException("The update has no valid checksum.");
    }

    internal interface IDownloader { byte[] Get(string url); }

    internal sealed class HttpsDownloader : IDownloader
    {
        private const int MaxBytes = 4 * 1024 * 1024;
        private static readonly HttpClient Client = Create();

        private static HttpClient Create()
        {
#if NETFRAMEWORK
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaxBytes };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DiscordGlass");
            return client;
        }

        public byte[] Get(string url)
        {
            if (!url.StartsWith("https://", StringComparison.Ordinal)) throw new InvalidOperationException("Only HTTPS downloads are allowed.");
            try { return Client.GetByteArrayAsync(url).ConfigureAwait(false).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { throw new HttpRequestException("The download timed out."); }
        }
    }

    /// <summary>Keeps the current and the previous theme on disk, and fetches newer ones.</summary>
    internal sealed class ThemeStore
    {
        private static readonly Regex Import = new Regex("@import\\s+url\\(\"https://cdn\\.jsdelivr\\.net/[^\"]+\"\\);\\s*");
        private readonly Places _places;
        private readonly IDownloader _downloader;

        public ThemeStore(Places places, IDownloader downloader) { _places = places; _downloader = downloader; }

        /// <summary>True when both files are there and unchanged since they were written.</summary>
        public bool HasTheme
        {
            get
            {
                if (!File.Exists(_places.ActiveCss) || !File.Exists(_places.ThemeFile)) return false;
                string[] parts = File.ReadAllText(_places.ActiveCss).Split(new[] { '\n' }, 2);
                return parts.Length == 2 && parts[0] == Stamp(parts[1], File.ReadAllText(_places.ThemeFile));
            }
        }
        private static string Stamp(string body, string own) => "/* " + Files.Sha256(Encoding.UTF8.GetBytes(body + own)) + " */";
        public bool HasPrevious => Directory.Exists(_places.PreviousDir);
        public byte[] ThemeBytes => File.ReadAllBytes(_places.ThemeFile);

        public Manifest Latest() => new Manifest(Encoding.UTF8.GetString(_downloader.Get(Project.LatestManifest)));
        public static Manifest BuiltIn() => new Manifest(Project.ResourceText(Project.Manifest));

        /// <summary>Downloads, checks, then swaps. The old version stays until the new one is complete on disk.</summary>
        public void Use(Manifest manifest)
        {
            byte[] theme = manifest.ThemeSha256 == BuiltIn().ThemeSha256
                ? Project.Resource("theme.css")
                : _downloader.Get(Project.ReleaseFile(manifest.Version, Project.ThemeFile));
            Check(theme, manifest.ThemeSha256, "theme");
            byte[] source = _downloader.Get(manifest.BaseUrl);
            Check(source, manifest.BaseSha256, "base theme");

            string staging = _places.ThemeDir + ".new";
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);
            string own = Encoding.UTF8.GetString(theme);
            File.WriteAllBytes(Path.Combine(staging, Project.ThemeFile), theme);
            string body = Encoding.UTF8.GetString(source) + "\n" + Import.Replace(own, "", 1);
            File.WriteAllText(Path.Combine(staging, "active.css"), Stamp(body, own) + "\n" + body, new UTF8Encoding(false));
            Swap(staging);
        }

        /// <summary>Exchanges the current and the previous version.</summary>
        public void GoBack()
        {
            if (!HasPrevious) throw new InvalidOperationException("There is no earlier version to go back to.");
            string aside = _places.PreviousDir + ".swap";
            if (Directory.Exists(aside)) Directory.Delete(aside, true);
            Directory.Move(_places.PreviousDir, aside);
            Swap(aside);
        }

        /// <summary>Files are replaced one by one inside the theme folder, because open Discords watch that folder.</summary>
        private void Swap(string incoming)
        {
            if (HasTheme) CopyInto(_places.ThemeDir, _places.PreviousDir);
            CopyInto(incoming, _places.ThemeDir);
            Directory.Delete(incoming, true);
        }

        private static void CopyInto(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from).Where(f => f.EndsWith(".css"))) Files.WriteAtomic(Path.Combine(to, Path.GetFileName(file)), File.ReadAllBytes(file));
        }

        private static void Check(byte[] bytes, string expected, string what)
        {
            if (Files.Sha256(bytes) != expected) throw new FormatException($"The downloaded {what} did not match its checksum. Nothing was changed.");
        }
    }
}
