using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    public class MacTests
    {
        private const string Library = "Library/Application Support/";

        [Theory]
        [InlineData("discord", "discord-stable", "Discord")]
        [InlineData("discordptb", "discord-ptb", "Discord PTB")]
        [InlineData("discordcanary", "discord-canary", "Discord Canary")]
        [InlineData("discorddevelopment", "discord-development", "Discord Development")]
        public void Install_then_uninstall_leaves_every_file_as_it_was(string folder, string id, string title)
        {
            using var pc = new FakePc();
            string core = pc.Discord(folder);
            var before = pc.Snapshot();
            Engine engine = pc.Engine();

            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            Target installed = Assert.Single(engine.Scan());
            Assert.Equal((id, title, TargetStatus.Installed), (installed.Id, installed.Title, installed.Status));
            Assert.EndsWith(title + ".app", installed.LaunchFolder);
            Assert.EndsWith("\n" + FakePc.StockCore, File.ReadAllText(core));
            Assert.Equal(new[] { core }, pc.Snapshot().Where(f => !before.Contains(f)).Select(f => pc.Root + f.Key)); // nothing inside a signed app changed

            Assert.All(pc.Engine().UninstallAll(false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(before, pc.Snapshot());
            Assert.False(Directory.Exists(pc.Places.Home));
        }

        [Theory]
        [InlineData("0.0.430", 1)] // a new Discord
        [InlineData("0.0.429", 2)] // a new core module for the same Discord
        public void A_Discord_update_is_noticed_and_repaired(string version, int module)
        {
            using var pc = new FakePc();
            string old = pc.Discord();
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            string updated = pc.Discord(version: version, module: module);

            Assert.Equal(TargetStatus.NeedsRepair, pc.Engine().Scan().Single().Status);
            pc.Engine().Background();
            Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);
            Assert.StartsWith("/*discord-glass*/", File.ReadAllText(updated));

            pc.Engine().UninstallAll(false);
            Assert.All(new[] { old, updated }, f => Assert.Equal(FakePc.StockCore, File.ReadAllText(f)));
        }

        [Fact]
        public void The_layout_from_before_app_folders_works()
        {
            using var pc = new FakePc();
            string core = FakePc.Core(Path.Combine(pc.Places.AppData, "discord", "0.0.309", "modules", "discord_desktop_core"));
            Engine engine = pc.Engine();
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.StartsWith("/*discord-glass*/", File.ReadAllText(core));
        }

        [Fact]
        public void A_damaged_loader_is_repaired()
        {
            using var pc = new FakePc();
            pc.Discord();
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            File.WriteAllText(Path.Combine(pc.Places.Home, "loader", "index.js"), "broken");
            Assert.Equal(TargetStatus.NeedsRepair, engine.Scan().Single().Status);
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.Equal(TargetStatus.Installed, engine.Scan().Single().Status);
        }

        [Fact]
        public void What_this_program_does_not_know_is_left_alone()
        {
            using var pc = new FakePc();
            File.WriteAllText(pc.Discord(), "require('something-else');\n" + FakePc.StockCore);
            File.Delete(Path.Combine(Path.GetDirectoryName(pc.Discord("discordptb"))!, "core.asar")); // still updating
            Directory.CreateDirectory(Path.Combine(pc.Places.AppData, "discordcanary", "phoenix-2.0.1"));
            pc.Launcher("Discord Development"); // never opened
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            List<Target> targets = engine.Scan();
            Assert.Equal(4, targets.Count);
            Assert.All(targets, t => Assert.Equal(TargetStatus.Unsupported, t.Status));
            Assert.Contains("Phoenix", targets[2].Note);
            Assert.Contains("Open Discord once", targets[3].Note);
            Assert.All(engine.Install(targets, false), r => Assert.False(r.Ok));
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void This_programs_own_folder_is_not_a_Discord()
        {
            using var pc = new FakePc();
            Directory.CreateDirectory(pc.Places.Home);
            Assert.Empty(pc.Engine().Scan());
        }

        [Theory]
        [InlineData("Vencord")]
        [InlineData("Equicord")]
        public void Vencord_family_round_trip_is_byte_exact(string mod)
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), $"require(\"/Users/x/{Library}{mod}/dist/patcher.js\")");
            string settings = pc.Write($"{Library}{mod}/settings/settings.json", "{\n    \"enabledThemes\": [\"mine.css\"],\n    \"café\": 1\n}");
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            Target target = Assert.Single(engine.Scan());
            Assert.Equal((mod, TargetKind.Vencord), (target.Title, target.Kind));
            Assert.True(engine.Install(new[] { target }, false).Single().Ok);
            Assert.Equal(new[] { "mine.css", Project.ThemeFile }, Json.StringList(Json.RawValue(File.ReadAllText(settings), "enabledThemes")!));
            pc.Engine().UninstallAll(false);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void BetterDiscord_in_the_core_module_is_recognised()
        {
            using var pc = new FakePc();
            File.WriteAllText(pc.Discord("discordcanary"), $"require(\"/Users/x/{Library}BetterDiscord/data/betterdiscord.asar\");\n" + FakePc.StockCore);
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            Assert.Equal("betterdiscord-canary", engine.Scan().Single().Id);
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.True(ModTheme.IsEnabled(engine.Scan().Single()));
            engine.UninstallAll(false);
            Assert.Equal(before, pc.Snapshot());
        }

        [Theory]
        [InlineData("vesktop", "Vesktop")]
        [InlineData("equibop", "Equibop")]
        public void Standalone_clients_are_found(string folder, string name)
        {
            using var pc = new FakePc();
            pc.Write($"Applications/{name}.app/Contents/Info.plist", "");
            Engine engine = pc.Engine();
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.True(File.Exists(Path.Combine(pc.Places.AppData, folder, "themes", Project.ThemeFile)));
        }

        [Fact]
        public void The_launchd_task_is_valid_and_watches_every_Discord()
        {
            using var pc = new FakePc();
            const string program = "/Users/a & b/Applications/Discord Glass.app/Contents/MacOS/DiscordGlass";
            var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore };
            using var reader = System.Xml.XmlReader.Create(new StringReader(new BackgroundTask(pc.Places).Plist(program)), settings);
            List<XElement> dict = XDocument.Load(reader).Root!.Element("dict")!.Elements().ToList();
            string[] Strings(string key) => dict[dict.FindIndex(e => e.Value == key) + 1].Elements().Select(e => e.Value).ToArray();
            Assert.Equal(new[] { program, "background", "--root", pc.Root }, Strings("ProgramArguments"));
            Assert.Equal(4, Strings("WatchPaths").Count(p => p.EndsWith("installer.db")));
        }

        [Fact]
        public void The_task_goes_online_only_when_a_check_is_due()
        {
            using var pc = new FakePc();
            pc.Discord();
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            engine.Update();
            pc.Publish("9.1.0");
            pc.Engine().Background();
            Assert.Equal("9.0.0", pc.Engine().State.ThemeVersion);

            State state = pc.Engine().State;
            state.LastCheck = DateTime.UtcNow.AddHours(-6).ToString("o");
            File.WriteAllText(pc.Places.StateFile, Json.Write(state));
            pc.Engine().Background();
            Assert.Equal("9.1.0", pc.Engine().State.ThemeVersion);
        }
    }
}
