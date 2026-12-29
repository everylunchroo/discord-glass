using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiscordGlass.Core
{
    /// <summary>Where Discord and the standalone clients live on Windows.</summary>
    internal sealed partial class Scanner
    {
        private static readonly Regex AppFolder = new Regex(@"^app-(\d+(?:\.\d+)+)$", RegexOptions.IgnoreCase);
        /// <summary>Program below LocalAppData, data folder below AppData, name.</summary>
        private static readonly string[][] Standalone =
        {
            new[] { "vesktop\\Vesktop.exe", "vesktop", "Vesktop" },
            new[] { "equibop\\Equibop.exe", "equibop", "Equibop" },
        };

        private IEnumerable<string> Roots(IEnumerable<string>? extra)
        {
            var parents = new List<string> { _places.LocalAppData, _places.ProgramData };
            // Managed PCs: Discord's machine-wide installer uses ProgramData\<user>\Discord.
            parents.Add(Path.Combine(_places.ProgramData, Environment.UserName));
            return parents.Where(Directory.Exists).SelectMany(p => Directory.GetDirectories(p, "Discord*"))
                .Concat(extra ?? Enumerable.Empty<string>())
                .Select(p => Path.GetFullPath(p).TrimEnd('\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(r => Directory.Exists(r) && (NewestApp(r) != null || Directory.GetDirectories(r, "phoenix-*").Length > 0));
        }

        /// <summary>The newest app-x.y.z folder that has resources, or null.</summary>
        public static string? NewestApp(string root) => AppFolders(root).FirstOrDefault();

        public static IEnumerable<string> AppFolders(string root) => Directory.GetDirectories(root)
            .Where(d => AppFolder.IsMatch(Path.GetFileName(d)) && Directory.Exists(Path.Combine(d, "resources")))
            .OrderByDescending(d => Version.Parse(AppFolder.Match(Path.GetFileName(d)).Groups[1].Value));

        private Target Describe(string root)
        {
            string channel = Channel(root), name = DisplayName(channel);
            string? app = NewestApp(root);
            var target = new Target { Id = "discord-" + channel, Title = name, Folder = root, LaunchFolder = root, ProcessFolders = { root } };
            if (app == null) return Unsupported(target, "Discord's new Phoenix build. Themes cannot be added to it yet.");

            target.Detail = "Version " + Path.GetFileName(app).Substring(4);
            string resources = Path.Combine(app, "resources");
            if (StockPatch.IsOurs(resources) || StockPatch.IsCutOff(resources)) { target.Kind = TargetKind.Stock; return target; }
            string? shim = ShimText(resources) ?? (OldBetterDiscord(app) ? "betterdiscord" : null);
            if (shim == null) return DescribeStock(target, app);
            return KnownMod(target, shim, channel) ?? Unsupported(target, "Another client mod is installed that this program does not know.");
        }

        private static Target DescribeStock(Target target, string app)
        {
            target.Kind = TargetKind.Stock;
            string? problem = DiscordBuild.AsarProblem(Path.Combine(app, "resources", "app.asar"));
            if (problem == null)
            {
                string? exe = StockPatch.MainExe(app);
                problem = exe == null ? "Discord's program file was not found" : DiscordBuild.LoaderProblem(exe);
            }
            return problem == null ? target : Unsupported(target, problem + ". Nothing was changed.");
        }

        private void AddStandalone(List<Target> found, string exe, string folder, string name)
        {
            string program = new[] { Path.Combine(_places.LocalAppData, exe), Path.Combine(_places.LocalAppData, "Programs", exe) }.FirstOrDefault(File.Exists) ?? "";
            if (program == "") return;
            string home = Path.GetDirectoryName(program)!;
            found.Add(new Target { Id = folder, Kind = TargetKind.Vencord, Title = name, Detail = "Standalone client", Folder = Path.Combine(_places.AppData, folder), ProcessFolders = { home }, LaunchFolder = program });
        }

        /// <summary>Older BetterDiscord versions start from Discord's desktop_core module instead.</summary>
        private static bool OldBetterDiscord(string app)
        {
            string modules = Path.Combine(app, "modules");
            return Directory.Exists(modules) && Directory.GetDirectories(modules, "discord_desktop_core*")
                .Select(d => Path.Combine(d, "discord_desktop_core", "index.js"))
                .Any(f => File.Exists(f) && Has(File.ReadAllText(f), "betterdiscord"));
        }

        private static string Channel(string root)
        {
            string info = NewestApp(root) is { } app ? Path.Combine(app, "resources", "build_info.json") : "";
            if (File.Exists(info) && Json.ParseObject(File.ReadAllText(info)).TryGetValue("releaseChannel", out object? channel)) return ((string)channel).ToLowerInvariant();
            string name = Path.GetFileName(root).ToLowerInvariant();
            return name.StartsWith("discord") && name.Length > 7 ? name.Substring(7) : "stable";
        }
    }
}
