using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiscordGlass.Core
{
    /// <summary>
    /// Where Discord and the standalone clients live on a Mac. What people open is Discord.app in Applications; the version
    /// folders, with the real program and its modules, are in Application Support.
    /// </summary>
    internal sealed partial class Scanner
    {
        private static readonly Regex VersionFolder = new Regex(@"^(?:app-)?(\d+(?:\.\d+)+)$");
        /// <summary>Data folder, app name. Named one by one, because this program's own folder starts with "Discord" too.</summary>
        private static readonly (string Folder, string App)[] Channels =
        {
            ("discord", "Discord.app"), ("discordptb", "Discord PTB.app"), ("discordcanary", "Discord Canary.app"), ("discorddevelopment", "Discord Development.app"),
        };
        /// <summary>App, data folder, name.</summary>
        private static readonly string[][] Standalone =
        {
            new[] { "Vesktop.app", "vesktop", "Vesktop" },
            new[] { "Equibop.app", "equibop", "Equibop" },
        };

        /// <summary>The database Discord's updater writes when it has installed something.</summary>
        public static IEnumerable<string> UpdateMarks(Places places) => Channels.Select(c => Path.Combine(places.AppData, c.Folder, "installer.db"));

        private IEnumerable<string> Roots(IEnumerable<string>? extra) => Channels
            .Select(c => Path.Combine(_places.AppData, c.Folder))
            .Concat((extra ?? Enumerable.Empty<string>()).Select(p => Path.GetFullPath(p).TrimEnd('/')).Where(Directory.Exists))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(r => Launcher(r) != null || Directory.Exists(r) && (NewestApp(r) != null || Directory.GetDirectories(r, "phoenix-*").Length > 0));

        /// <summary>The newest version folder that has Discord's modules, or null.</summary>
        public static string? NewestApp(string root) => Directory.Exists(root) ? AppFolders(root).FirstOrDefault() : null;

        public static IEnumerable<string> AppFolders(string root) => Directory.GetDirectories(root)
            .Where(d => VersionFolder.IsMatch(Path.GetFileName(d)) && StockPatch.CoreFiles(d).Count > 0)
            .OrderByDescending(d => Version.Parse(VersionFolder.Match(Path.GetFileName(d)).Groups[1].Value));

        private Target Describe(string root)
        {
            string channel = Channel(root), name = DisplayName(channel);
            string? app = NewestApp(root), launcher = Launcher(root), host = app == null ? null : Bundle(app);
            var target = new Target { Id = "discord-" + channel, Title = name, Folder = root, LaunchFolder = launcher ?? host ?? "", ProcessFolders = { root } };
            if (launcher != null) target.ProcessFolders.Add(launcher);
            if (app == null)
                return Unsupported(target, Directory.Exists(root) && Directory.GetDirectories(root, "phoenix-*").Length > 0
                    ? "Discord's new Phoenix build. Themes cannot be added to it yet."
                    : "Open Discord once so it can finish setting up, then open this program again.");

            target.Detail = "Version " + VersionFolder.Match(Path.GetFileName(app)).Groups[1].Value;
            target.Kind = TargetKind.Stock;
            if (StockPatch.IsOurs(app)) return target;
            string? shim = new[] { host, launcher }.OfType<string>().Select(b => ShimText(Resources(b))).FirstOrDefault(t => t != null);
            if (shim == null && StockPatch.IsStock(app)) return target;
            shim ??= string.Concat(StockPatch.CoreFiles(app).Select(File.ReadAllText));
            return KnownMod(target, shim, channel) ?? Unsupported(target, "Another client mod is installed that this program does not know, or Discord has not finished updating.");
        }

        private void AddStandalone(List<Target> found, string app, string folder, string name)
        {
            if (InApplications(app) is not { } bundle) return;
            found.Add(new Target { Id = folder, Kind = TargetKind.Vencord, Title = name, Detail = "Standalone client", Folder = Path.Combine(_places.AppData, folder), ProcessFolders = { bundle }, LaunchFolder = bundle });
        }

        private string? Launcher(string root) => Channels.Where(c => string.Equals(c.Folder, Path.GetFileName(root), StringComparison.OrdinalIgnoreCase)).Select(c => InApplications(c.App)).FirstOrDefault();

        private string? InApplications(string app) => new[] { _places.Applications, _places.UserApplications }.Select(a => Path.Combine(a, app)).FirstOrDefault(Directory.Exists);

        private static string? Bundle(string app) => Directory.GetDirectories(app, "Discord*.app").FirstOrDefault();

        private static string Resources(string bundle) => Path.Combine(bundle, "Contents", "Resources");

        private static string Channel(string root)
        {
            string info = NewestApp(root) is { } app && Bundle(app) is { } bundle ? Path.Combine(Resources(bundle), "build_info.json") : "";
            if (File.Exists(info) && Json.ParseObject(File.ReadAllText(info)).TryGetValue("releaseChannel", out object? channel)) return ((string)channel).ToLowerInvariant();
            string name = Path.GetFileName(root).ToLowerInvariant();
            return name.StartsWith("discord", StringComparison.Ordinal) && name.Length > 7 ? name.Substring(7) : "stable";
        }
    }
}
