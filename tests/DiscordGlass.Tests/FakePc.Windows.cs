using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DiscordGlass.Tests
{
    /// <summary>Discord the way it is laid out on Windows.</summary>
    internal sealed partial class FakePc
    {
        public const string Sentinel = "dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX";
        public const string FusesOpen = "001000011", FusesIntegrity = "001010011", FusesOnlyAsar = "001001011";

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

        private static byte[] Exe(string? fuses, string electron)
        {
            var bytes = new List<byte>(Encoding.ASCII.GetBytes("MZ" + new string('d', 5000) + "Electron/" + electron + new string('.', 300)));
            if (fuses != null) bytes.AddRange(Encoding.ASCII.GetBytes(Sentinel).Concat(new byte[] { 1, (byte)fuses.Length }).Concat(Encoding.ASCII.GetBytes(fuses)));
            bytes.AddRange(new byte[200]);
            return bytes.ToArray();
        }
    }
}
