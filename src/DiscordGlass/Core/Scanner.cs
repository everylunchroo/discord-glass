using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>Finds every Discord on the PC and what already runs inside it. Reads only.</summary>
    internal sealed partial class Scanner
    {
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

        /// <summary>Which client mod a shim belongs to, or null when this program does not know it.</summary>
        private Target? KnownMod(Target discord, string shim, string channel)
        {
            if (Has(shim, "equicord")) return Mod(discord, TargetKind.Vencord, "Equicord");
            if (Has(shim, "vencord")) return Mod(discord, TargetKind.Vencord, "Vencord");
            return Has(shim, "betterdiscord") ? Mod(discord, TargetKind.BetterDiscord, "BetterDiscord", channel) : null;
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
                ProcessFolders = discord.ProcessFolders.ToList(),
                LaunchFolder = discord.LaunchFolder,
            };
        }

        private static Target Unsupported(Target target, string why)
        {
            target.Kind = TargetKind.Unsupported;
            target.Status = TargetStatus.Unsupported;
            target.Note = why;
            return target;
        }

        /// <summary>The start of whatever replaced app.asar, or null when Discord is untouched.</summary>
        private static string? ShimText(string resources)
        {
            string asar = Path.Combine(resources, "app.asar"), folder = Path.Combine(resources, "app");
            if (File.Exists(Path.Combine(folder, "index.js"))) return File.ReadAllText(Path.Combine(folder, "index.js")) + (File.Exists(Path.Combine(resources, "betterdiscord.app.asar")) ? " betterdiscord" : "");
            if (Directory.Exists(asar)) return File.Exists(Path.Combine(asar, "index.js")) ? File.ReadAllText(Path.Combine(asar, "index.js")) : "unknown";
            if (!File.Exists(Path.Combine(resources, "_app.asar"))) return null;
            return File.Exists(asar) && new FileInfo(asar).Length < MaxShimBytes ? Encoding.UTF8.GetString(File.ReadAllBytes(asar)) : "unknown";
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
