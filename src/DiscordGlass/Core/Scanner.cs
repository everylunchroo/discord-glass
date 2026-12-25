using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DiscordGlass.Core
{
    /// <summary>Finds every Discord on the PC and what already runs inside it. Reads only.</summary>
    internal sealed class Scanner
    {
        private static readonly Regex AppFolder = new Regex(@"^app-(\d+(?:\.\d+)+)$", RegexOptions.IgnoreCase);
        /// <summary>Program below LocalAppData, data folder below AppData, name.</summary>
        private static readonly string[][] Standalone =
        {
            new[] { "vesktop\\Vesktop.exe", "vesktop", "Vesktop" },
            new[] { "equibop\\Equibop.exe", "equibop", "Equibop" },
        };
        private const int MaxShimBytes = 1024 * 1024;

        private readonly Places _places;
        public Scanner(Places places) { _places = places; }

        public List<Target> Scan(IEnumerable<string>? extraFolders = null)
        {
            var found = new List<Target>();
            foreach (string root in Roots(extraFolders)) Add(found, Describe(root));
            foreach (string[] client in Standalone) AddStandalone(found, client[0], client[1], client[2]);
            return found;
        }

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

        private static void Add(List<Target> found, Target next)
        {
            Target? same = found.FirstOrDefault(t => t.Id == next.Id);
            if (same == null) { found.Add(next); return; }
            if (next.Kind is TargetKind.Stock or TargetKind.Unsupported || same.Kind != next.Kind)
            {
                next.Id += "-" + (found.Count + 1); // a second copy of the same channel
                found.Add(next);
                return;
            }
            same.Detail += ", " + next.Detail;
            same.ProcessFolders.AddRange(next.ProcessFolders);
        }

        private Target Describe(string root)
        {
            string channel = Channel(root), name = DisplayName(channel);
            string? app = NewestApp(root);
            var target = new Target { Id = "discord-" + channel, Title = name, Folder = root, LaunchFolder = root, ProcessFolders = { root } };
            if (app == null) return Unsupported(target, "Discord's new Phoenix build. Themes cannot be added to it yet.");

            target.Detail = "Version " + Path.GetFileName(app).Substring(4);
            string resources = Path.Combine(app, "resources");
            if (StockPatch.IsOurs(resources) || StockPatch.IsCutOff(resources)) { target.Kind = TargetKind.Stock; return target; }
            string? shim = ShimText(resources);
            if (shim == null) return DescribeStock(target, app);
            if (Has(shim, "equicord")) return Mod(target, TargetKind.Vencord, "Equicord");
            if (Has(shim, "vencord")) return Mod(target, TargetKind.Vencord, "Vencord");
            if (Has(shim, "betterdiscord")) return Mod(target, TargetKind.BetterDiscord, "BetterDiscord", channel);
            return Unsupported(target, "Another client mod is installed that this program does not know.");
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

        private Target Mod(Target discord, TargetKind kind, string mod, string channel = "")
        {
            return new Target
            {
                Id = (mod + (channel == "" ? "" : "-" + channel)).ToLowerInvariant(),
                Kind = kind,
                Title = mod,
                Detail = discord.Title + " " + discord.Detail.Replace("Version ", ""),
                Folder = Path.Combine(_places.AppData, mod),
                Channel = channel,
                ProcessFolders = { discord.Folder },
                LaunchFolder = discord.Folder,
            };
        }

        private static Target Unsupported(Target target, string why)
        {
            target.Kind = TargetKind.Unsupported;
            target.Status = TargetStatus.Unsupported;
            target.Note = why;
            return target;
        }

        private void AddStandalone(List<Target> found, string exe, string folder, string name)
        {
            string program = new[] { Path.Combine(_places.LocalAppData, exe), Path.Combine(_places.LocalAppData, "Programs", exe) }.FirstOrDefault(File.Exists) ?? "";
            if (program == "") return;
            string home = Path.GetDirectoryName(program)!;
            found.Add(new Target { Id = folder, Kind = TargetKind.Vencord, Title = name, Detail = "Standalone client", Folder = Path.Combine(_places.AppData, folder), ProcessFolders = { home }, LaunchFolder = program });
        }

        /// <summary>The start of whatever replaced app.asar, or null when Discord is untouched.</summary>
        private static string? ShimText(string resources)
        {
            string asar = Path.Combine(resources, "app.asar"), folder = Path.Combine(resources, "app");
            if (File.Exists(Path.Combine(folder, "index.js"))) return File.ReadAllText(Path.Combine(folder, "index.js")) + (File.Exists(Path.Combine(resources, "betterdiscord.app.asar")) ? " betterdiscord" : "");
            if (Directory.Exists(asar)) return File.Exists(Path.Combine(asar, "index.js")) ? File.ReadAllText(Path.Combine(asar, "index.js")) : "unknown";
            if (!File.Exists(Path.Combine(resources, "_app.asar"))) return OldBetterDiscord(Path.GetDirectoryName(resources)!) ? "betterdiscord" : null;
            return File.Exists(asar) && new FileInfo(asar).Length < MaxShimBytes ? Encoding.UTF8.GetString(File.ReadAllBytes(asar)) : "unknown";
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

        private static string DisplayName(string channel) => channel switch
        {
            "stable" => "Discord",
            "ptb" => "Discord PTB",
            _ => "Discord " + char.ToUpperInvariant(channel[0]) + channel.Substring(1),
        };

        private static bool Has(string text, string word) => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
