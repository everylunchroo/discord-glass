using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DiscordGlass.Core
{
    /// <summary>
    /// Adds one line to the top of discord_desktop_core/index.js. That file is next to Discord.app, not inside it, so
    /// Discord's code signature, its updates and its camera and microphone permissions stay intact, and macOS does not ask
    /// for the right to change other apps. One atomic write separates a Discord with the theme from one without.
    /// </summary>
    internal static class StockPatch
    {
        private const string Mark = "/*discord-glass*/", StockLine = "module.exports = require('./core.asar');";

        /// <summary>
        /// Discord keeps its modules in app-x.y.z/modules/discord_desktop_core-N/discord_desktop_core, and may have several N.
        /// Versions before that used x.y.z/modules/discord_desktop_core.
        /// </summary>
        public static List<string> CoreFiles(string app)
        {
            string modules = Path.Combine(app, "modules");
            if (!Directory.Exists(modules)) return new List<string>();
            return Directory.GetDirectories(modules, "discord_desktop_core*")
                .SelectMany(d => new[] { Path.Combine(d, "index.js"), Path.Combine(d, "discord_desktop_core", "index.js") })
                .Where(File.Exists).ToList();
        }

        public static bool IsOurs(string app) => CoreFiles(app).Any(f => IsOurText(File.ReadAllText(f)));

        /// <summary>True when nothing but this program has changed how Discord starts.</summary>
        public static bool IsStock(string app) => CoreFiles(app).All(f => File.Exists(Path.Combine(Path.GetDirectoryName(f)!, "core.asar")) && Original(File.ReadAllText(f)).Trim() == StockLine);

        public static bool IsHealthy(string app, string home, string targetId) =>
            CoreFiles(app).All(f => File.ReadAllText(f).StartsWith(OurLine(home, targetId), StringComparison.Ordinal))
            && File.Exists(LoaderFile(home)) && File.ReadAllBytes(LoaderFile(home)).SequenceEqual(Loader);

        public static void Install(string app, string home, string targetId)
        {
            if (!IsStock(app)) throw new InvalidOperationException("Another client mod changed how this Discord starts, or Discord has not finished updating. Nothing was changed.");
            Files.WriteAtomic(LoaderFile(home), Loader);
            foreach (string file in CoreFiles(app)) Files.WriteAtomic(file, OurLine(home, targetId) + Original(File.ReadAllText(file)));
        }

        /// <summary>Takes our line out of every version folder that has it. The rest of the file is what Discord wrote.</summary>
        public static void Uninstall(string root)
        {
            foreach (string file in Scanner.AppFolders(root).SelectMany(CoreFiles))
            {
                string text = File.ReadAllText(file);
                if (IsOurText(text)) Files.WriteAtomic(file, Original(text));
            }
        }

        private static byte[] Loader => Project.Resource("loader/index.js");
        private static string LoaderFile(string home) => Path.Combine(home, "loader", "index.js");
        private static bool IsOurText(string text) => text.StartsWith(Mark, StringComparison.Ordinal);
        private static string Original(string text) => IsOurText(text) ? text.Substring(text.IndexOf('\n') + 1) : text;

        /// <summary>Discord starts normally when the loader is missing or fails.</summary>
        private static string OurLine(string home, string targetId) => $"{Mark}try{{require({Json.Write(LoaderFile(home))}).start({Json.Write(targetId)},__dirname)}}catch(_){{}}\n";
    }
}
