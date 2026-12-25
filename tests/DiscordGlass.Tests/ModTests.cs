using System.IO;
using System.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    public class ModTests
    {
        private const string Settings = "{\n    \"plugins\": { \"enabledThemes\": [\"decoy\"] },\n    \"enabledThemes\": [\n        \"mine.css\"\n    ],\n    \"note\": \"a \\\"quoted\\\" } brace\"\n}";

        [Theory]
        [InlineData("Vencord")]
        [InlineData("Equicord")]
        public void Vencord_family_round_trip_is_byte_exact(string mod)
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), $"require(\"C:\\\\x\\\\{mod}\\\\dist\\\\patcher.js\")");
            FakePc.AddMod(pc.Discord("DiscordPTB"), $"require(\"C:\\\\x\\\\{mod}\\\\dist\\\\patcher.js\")");
            string settings = pc.Write($"Roaming/{mod}/settings/settings.json", Settings);
            pc.Write($"Roaming/{mod}/themes/DiscordGlass.theme.css", "/* the user's own copy */");
            var before = pc.Snapshot();
            Engine engine = pc.Engine();

            Target target = Assert.Single(engine.Scan());
            Assert.True(engine.Install(new[] { target }, false).Single().Ok);
            Assert.Equal(new[] { "mine.css", Project.ThemeFile }, Json.StringList(Json.RawValue(File.ReadAllText(settings), "enabledThemes")!));
            Assert.Contains("decoy", File.ReadAllText(settings));
            Assert.Equal(TargetStatus.Installed, engine.Scan().Single().Status);

            engine.Install(engine.Scan(), false); // a repair must not overwrite the backup
            pc.Engine().UninstallAll(false);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void Settings_changed_since_keep_the_change()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "vencord");
            string file = pc.Write("Roaming/Vencord/settings/settings.json", Settings);
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            File.WriteAllText(file, File.ReadAllText(file).Replace("a \\\"quoted\\\" } brace", "changed later"));
            engine.UninstallAll(false);
            string after = File.ReadAllText(file);
            Assert.Contains("changed later", after);
            Assert.Equal(new[] { "mine.css" }, Json.StringList(Json.RawValue(after, "enabledThemes")!));
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\n    \"Other\": true\n}")]
        [InlineData(null)]
        public void BetterDiscord_round_trip(string? themes)
        {
            using var pc = new FakePc();
            string resources = pc.Discord("DiscordCanary");
            File.Move(Path.Combine(resources, "app.asar"), Path.Combine(resources, "betterdiscord.app.asar"));
            Directory.CreateDirectory(Path.Combine(resources, "app"));
            File.WriteAllText(Path.Combine(resources, "app", "index.js"), "// loader");
            if (themes != null) pc.Write("Roaming/BetterDiscord/data/canary/themes.json", themes);
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            Assert.Equal("betterdiscord-canary", engine.Scan().Single().Id);
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.True(ModTheme.IsEnabled(engine.Scan().Single()));
            engine.UninstallAll(false);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void Background_never_switches_a_theme_back_on()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "vencord");
            string file = pc.Write("Roaming/Vencord/settings/settings.json", Settings);
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            File.WriteAllText(file, Settings);
            pc.Publish("9.1.0");
            pc.Engine().Background();
            Assert.Equal(Settings, File.ReadAllText(file));
            Assert.Contains("9.1.0", File.ReadAllText(Path.Combine(pc.Places.AppData, "Vencord", "themes", Project.ThemeFile)));
        }

        [Fact]
        public void Broken_settings_are_not_touched()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "vencord");
            string file = pc.Write("Roaming/Vencord/settings/settings.json", "{ \"enabledThemes\": [");
            Engine engine = pc.Engine();
            Target target = Assert.Single(engine.Scan());
            Assert.Equal(TargetStatus.Unsupported, target.Status);
            Assert.False(engine.Install(new[] { target }, false).Single().Ok);
            Assert.Equal("{ \"enabledThemes\": [", File.ReadAllText(file));
        }

        [Theory]
        [InlineData("vesktop", "Vesktop")]
        [InlineData("equibop", "Equibop")]
        public void Standalone_clients_are_found(string folder, string name)
        {
            using var pc = new FakePc();
            pc.Write($"Local/{folder}/{name}.exe", "MZ");
            Engine engine = pc.Engine();
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.True(File.Exists(Path.Combine(pc.Places.AppData, folder, "themes", Project.ThemeFile)));
            engine.UninstallAll(false);
            Assert.False(File.Exists(Path.Combine(pc.Places.AppData, folder, "settings", "settings.json")));
        }
    }
}
