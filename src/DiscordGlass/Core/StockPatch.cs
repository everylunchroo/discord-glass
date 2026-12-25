using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DiscordGlass.Core
{
    /// <summary>
    /// Puts the loader in front of a stock Discord: app.asar is renamed to _app.asar, never edited, and a small folder
    /// named app.asar takes its place. Vencord and Equicord use the same names, so their installers can take over cleanly.
    /// The loader is finished under another name first, so only two renames stand between one working Discord and the other.
    /// </summary>
    internal static class StockPatch
    {
        private const string Owner = "discord-glass";
        /// <summary>Our folder before it goes in and after it came out. Either one marks a change that was cut off.</summary>
        private const string Incoming = ".discord-glass-new", Outgoing = ".discord-glass-old";
        private static readonly string[] Leftovers = Former.Leftovers.Concat(new[] { Incoming, Outgoing }).ToArray();
        private static readonly string[] LoaderFiles = { "index.js", "package.json", "config.json" };

        public static bool IsOurs(string resources) => LoaderFiles.Select(f => Path.Combine(Asar(resources), f)).Any(f => File.Exists(f) && File.ReadAllText(f) is { } text && (text.Contains(Owner) || text.Contains(Former.Owner)));

        /// <summary>A run stopped between the two renames: Discord cannot start, but its own file is still there as _app.asar.</summary>
        public static bool IsCutOff(string resources)
        {
            string asar = Asar(resources);
            return !File.Exists(asar) && !Directory.Exists(asar) && File.Exists(Original(resources)) && Leftovers.Any(l => Directory.Exists(asar + l));
        }

        public static string? MainExe(string app)
        {
            string root = Path.GetFileName(Path.GetDirectoryName(app)!);
            string named = Path.Combine(app, root + ".exe");
            return File.Exists(named) ? named : Directory.GetFiles(app, "Discord*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
        }

        public static bool IsHealthy(string app, string home, string targetId)
        {
            string resources = Path.Combine(app, "resources");
            return IsOurs(resources) && File.Exists(Original(resources))
                && Loader(home, targetId).All(f => File.Exists(Path.Combine(Asar(resources), f.Key)) && File.ReadAllBytes(Path.Combine(Asar(resources), f.Key)).SequenceEqual(f.Value));
        }

        public static void Install(string app, string home, string targetId)
        {
            string resources = Path.Combine(app, "resources"), asar = Asar(resources), original = Original(resources);
            CleanUp(resources);
            if (IsOurs(resources))
            {
                RequireOriginal(original);
                WriteLoader(asar, home, targetId);
                return;
            }

            string? problem = DiscordBuild.AsarProblem(asar) ?? DiscordBuild.LoaderProblem(MainExe(app) ?? throw new InvalidOperationException("Discord's program file was not found."));
            if (problem != null) throw new InvalidOperationException(problem + ". Nothing was changed.");
            if (File.Exists(original)) throw new InvalidOperationException("Another mod's _app.asar is in the way. Nothing was changed.");

            try
            {
                WriteLoader(asar + Incoming, home, targetId);
                Swap(asar, original, asar + Incoming);
            }
            catch
            {
                if (File.Exists(asar)) Discard(asar + Incoming); // otherwise it is the mark that lets the next run undo this
                throw;
            }
        }

        /// <summary>Restores every version folder that has our loader.</summary>
        public static void Uninstall(string root)
        {
            foreach (string resources in Scanner.AppFolders(root).Select(a => Path.Combine(a, "resources")))
            {
                CleanUp(resources);
                if (!IsOurs(resources)) continue;
                string asar = Asar(resources), original = Original(resources);
                RequireOriginal(original);
                if (Directory.GetFileSystemEntries(asar).Select(Path.GetFileName).Any(n => !LoaderFiles.Contains(n) && !n.EndsWith(Incoming, StringComparison.Ordinal)))
                    throw new InvalidOperationException("Another program put files in " + asar + ". Move them away first. Nothing was changed.");
                Swap(asar, asar + Outgoing, original);
                Discard(asar + Outgoing);
            }
        }

        private static string Asar(string resources) => Path.Combine(resources, "app.asar");
        private static string Original(string resources) => Path.Combine(resources, "_app.asar");

        private static void RequireOriginal(string original)
        {
            if (!File.Exists(original)) throw new InvalidOperationException("Discord's original app.asar is missing. Reinstall Discord to fix it.");
        }

        /// <summary>Moves what is at app.asar aside and the next one in. When the second move fails, the first is undone.</summary>
        private static void Swap(string asar, string aside, string next)
        {
            Directory.Move(asar, aside); // also moves files
            try { Directory.Move(next, asar); }
            catch
            {
                Directory.Move(aside, asar);
                throw;
            }
        }

        /// <summary>Puts Discord's own file back after a change that was cut off, and clears what that change left behind.</summary>
        private static void CleanUp(string resources)
        {
            string asar = Asar(resources);
            if (IsCutOff(resources)) File.Move(Original(resources), asar);
            foreach (string left in Leftovers) Discard(asar + left);
        }

        private static Dictionary<string, byte[]> Loader(string home, string targetId) => new Dictionary<string, byte[]>
        {
            ["index.js"] = Project.Resource("loader/index.js"),
            ["package.json"] = Project.Resource("loader/package.json"),
            ["config.json"] = System.Text.Encoding.UTF8.GetBytes(Json.Write(new { owner = Owner, home, target = targetId })),
        };

        private static void WriteLoader(string folder, string home, string targetId)
        {
            foreach (var file in Loader(home, targetId)) Files.WriteAtomic(Path.Combine(folder, file.Key), file.Value);
        }

        /// <summary>Only for our own folders under their two other names. Discord does not read them, so a locked one may stay until next time.</summary>
        private static void Discard(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException) { /* see above */ }
            catch (UnauthorizedAccessException) { /* see above */ }
        }
    }
}
