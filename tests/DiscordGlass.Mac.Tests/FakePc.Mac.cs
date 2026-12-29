using System.IO;

namespace DiscordGlass.Tests
{
    /// <summary>Discord the way it is laid out on a Mac, copied from Stable 0.0.429 and Canary 0.0.1681.</summary>
    internal sealed partial class FakePc
    {
        public const string StockCore = "module.exports = require('./core.asar');\n";

        /// <summary>Returns the core module's index.js.</summary>
        public string Discord(string folder = "discord", string version = "0.0.429", int module = 1)
        {
            string channel = folder == "discord" ? "stable" : folder.Substring(7);
            string name = channel switch { "stable" => "Discord", "ptb" => "Discord PTB", _ => "Discord " + char.ToUpperInvariant(channel[0]) + channel.Substring(1) };
            string app = Path.Combine(Places.AppData, folder, "app-" + version), resources = Resources(app, name);
            Directory.CreateDirectory(resources);
            File.WriteAllBytes(Path.Combine(resources, "app.asar"), Asar("{\"name\":\"discord\",\"main\":\"bundle.js\"}", "// discord " + version));
            File.WriteAllText(Path.Combine(resources, "build_info.json"), "{\"releaseChannel\":\"" + channel + "\",\"version\":\"" + version + "\"}");
            Launcher(name);
            return Core(Path.Combine(app, "modules", "discord_desktop_core-" + module, "discord_desktop_core"));
        }

        public void Launcher(string name) => Write($"SharedApplications/{name}.app/Contents/Resources/launcher.conf", "channel");

        public static string Resources(string app, string name = "Discord") => Path.Combine(app, name + ".app", "Contents", "Resources");

        public static string Core(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "core.asar"), "core");
            File.WriteAllText(Path.Combine(folder, "index.js"), StockCore);
            return Path.Combine(folder, "index.js");
        }

        /// <summary>Vencord and its relatives put their shim where Discord's app.asar was.</summary>
        public static void AddMod(string core, string shim)
        {
            string app = Path.GetFullPath(Path.Combine(core, "..", "..", "..", ".."));
            string resources = Resources(app, Path.GetFileNameWithoutExtension(Directory.GetDirectories(app, "*.app")[0]));
            File.Move(Path.Combine(resources, "app.asar"), Path.Combine(resources, "_app.asar"));
            Directory.CreateDirectory(Path.Combine(resources, "app.asar"));
            File.WriteAllText(Path.Combine(resources, "app.asar", "index.js"), shim);
        }
    }
}
