using System.IO;
using System.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    /// <summary>Cut-off runs, other programs in between, and repairs: Discord and the user's settings must come out whole.</summary>
    public class SafetyTests
    {
        private const string Settings = "{\n    \"enabledThemes\": [\n        \"mine.css\"\n    ],\n    \"note\": \"first\"\n}";

        private static Engine Installed(FakePc pc)
        {
            Engine engine = pc.Engine();
            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            return engine;
        }

        [Theory]
        [InlineData(".discord-glass-new", true)]
        [InlineData(".discord-glass-new", false)]
        [InlineData(".discord-glass-old", true)]
        [InlineData(".discord-glass-old", false)]
        public void A_change_cut_off_between_the_renames_can_be_finished_or_undone(string leftover, bool repairFirst)
        {
            using var pc = new FakePc();
            string resources = pc.Discord(), asar = Path.Combine(resources, "app.asar");
            var before = pc.Snapshot();
            File.Move(asar, Path.Combine(resources, "_app.asar"));
            Directory.CreateDirectory(asar + leftover);
            File.WriteAllText(Path.Combine(asar + leftover, "index.js"), "half");

            Assert.Equal(TargetStatus.NeedsRepair, pc.Engine().Scan().Single().Status);
            if (repairFirst) Assert.Equal(TargetStatus.Installed, Installed(pc).Scan().Single().Status);
            Assert.True(pc.Engine().UninstallAll(false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void A_loader_that_cannot_be_written_changes_nothing()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            File.WriteAllText(Path.Combine(resources, "app.asar.discord-glass-new"), "a file where the new folder should go");
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            Assert.False(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
            Assert.Empty(pc.Engine().State.Targets);
        }

        [Fact]
        public void A_half_written_loader_file_does_not_block_uninstall()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            var before = pc.Snapshot();
            Engine engine = Installed(pc);
            File.WriteAllText(Path.Combine(resources, "app.asar", "index.js.discord-glass-new"), "half");
            Assert.True(engine.UninstallAll(false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void Files_of_another_program_stop_the_uninstall_before_it_starts()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            Engine engine = Installed(pc);
            File.WriteAllText(Path.Combine(resources, "app.asar", "notes.txt"), "not ours");
            var before = pc.Snapshot();
            Assert.False(engine.UninstallAll(false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void A_loader_without_its_config_is_still_ours()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            Engine engine = Installed(pc);
            File.Delete(Path.Combine(resources, "app.asar", "config.json"));
            Target target = engine.Scan().Single();
            Assert.Equal((TargetKind.Stock, TargetStatus.NeedsRepair), (target.Kind, target.Status));
            Assert.Equal(TargetStatus.Installed, Installed(pc).Scan().Single().Status);
        }

        [Fact]
        public void Uninstall_restores_Discord_when_its_newest_build_is_unknown()
        {
            using var pc = new FakePc();
            pc.Discord();
            var before = pc.Snapshot();
            Installed(pc);
            string newer = pc.Discord(version: "1.0.9200", fuses: FakePc.FusesIntegrity);
            Assert.Equal(TargetStatus.Unsupported, pc.Engine().Scan().Single().Status);
            Assert.True(pc.Engine().UninstallAll(false).Single().Ok);
            Directory.Delete(Path.GetDirectoryName(newer)!, true);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void A_mod_installed_over_the_theme_does_not_block_uninstall()
        {
            using var pc = new FakePc();
            string old = pc.Discord();
            Installed(pc);
            string resources = pc.Discord(version: "1.0.9200");
            FakePc.AddMod(resources, "vencord");
            Assert.Equal("vencord", pc.Engine().Scan().Single().Id);

            Assert.True(pc.Engine().UninstallAll(false).Single().Ok);
            Assert.False(Directory.Exists(pc.Places.Home));
            Assert.True(File.Exists(Path.Combine(old, "app.asar")));
            Assert.Equal("vencord", File.ReadAllText(Path.Combine(resources, "app.asar", "index.js")));
        }

        [Theory]
        [InlineData(Settings)]
        [InlineData(null)]
        public void Settings_changed_before_a_repair_survive_the_uninstall(string? settings)
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "vencord");
            string file = Path.Combine(pc.Places.AppData, "Vencord", "settings", "settings.json");
            if (settings != null) pc.Write("Roaming/Vencord/settings/settings.json", settings);
            Installed(pc);
            File.WriteAllText(file, Json.SetRawValue(File.ReadAllText(file), "plugins", "{ \"new\": true }"));
            Installed(pc);
            pc.Engine().UninstallAll(false);
            string after = File.ReadAllText(file);
            Assert.Contains("\"new\": true", after);
            Assert.DoesNotContain(Project.ThemeFile, after);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Two_BetterDiscord_channels_share_one_backup(bool oneAtATime)
        {
            using var pc = new FakePc();
            foreach (string folder in new[] { "DiscordCanary", "DiscordPTB" })
            {
                string resources = pc.Discord(folder);
                Directory.CreateDirectory(Path.Combine(resources, "app"));
                File.WriteAllText(Path.Combine(resources, "app", "index.js"), "// betterdiscord");
            }
            string theme = pc.Write("Roaming/BetterDiscord/themes/" + Project.ThemeFile, "/* the user's own copy */");
            var before = pc.Snapshot();
            Engine engine = Installed(pc);
            if (oneAtATime)
            {
                Assert.True(engine.Uninstall(new[] { engine.Scan()[0] }, false).Single().Ok);
                Assert.Contains("9.0.0", File.ReadAllText(theme)); // the other channel still uses it
            }
            Assert.All(engine.UninstallAll(false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void A_mod_whose_settings_are_locked_is_left_as_it_was()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "vencord");
            string file = pc.Write("Roaming/Vencord/settings/settings.json", Settings);
            pc.Write("Roaming/Vencord/themes/" + Project.ThemeFile, "/* the user's own copy */");
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            var targets = engine.Scan();
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.False(engine.Install(targets, false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
            Assert.Empty(pc.Engine().State.Targets);
        }

        [Fact]
        public void A_second_copy_of_the_program_does_not_lose_records()
        {
            using var pc = new FakePc();
            pc.Discord();
            pc.Discord("DiscordPTB");
            Engine first = pc.Engine(), second = pc.Engine();
            var targets = first.Scan();
            first.Install(new[] { targets[0] }, false);
            second.Install(new[] { targets[1] }, false);
            Assert.Equal(2, pc.Engine().State.Targets.Count);
            pc.Publish("9.1.0");
            Assert.Equal("9.1.0", first.Update());
            Assert.Equal(2, pc.Engine().State.Targets.Count);
        }

        [Fact]
        public void Installing_again_before_the_program_closes_keeps_the_new_install()
        {
            using var pc = new FakePc();
            pc.Discord();
            Engine engine = Installed(pc);
            engine.DeleteHomeAfterExit().WaitForExit();
            Assert.Equal(TargetStatus.Installed, engine.Scan().Single().Status);
            File.Delete(pc.Places.StateFile); // what a removal does first
            engine.DeleteHomeAfterExit().WaitForExit();
            Assert.False(Directory.Exists(pc.Places.Home));
        }
    }
}
