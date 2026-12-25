using System.IO;
using System.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    public class StockTests
    {
        [Theory]
        [InlineData("Discord", "discord-stable")]
        [InlineData("DiscordPTB", "discord-ptb")]
        [InlineData("DiscordCanary", "discord-canary")]
        [InlineData("DiscordDevelopment", "discord-development")]
        [InlineData("DiscordSomethingNew", "discord-somethingnew")]
        public void Install_then_uninstall_leaves_every_file_as_it_was(string folder, string id)
        {
            using var pc = new FakePc();
            string resources = pc.Discord(folder);
            var before = pc.Snapshot();
            Engine engine = pc.Engine();

            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            Target installed = Assert.Single(engine.Scan());
            Assert.Equal((id, TargetStatus.Installed), (installed.Id, installed.Status));
            Assert.True(File.Exists(Path.Combine(resources, "_app.asar")));
            Assert.DoesNotContain("@import", File.ReadAllText(pc.Places.ActiveCss));

            Assert.All(pc.Engine().UninstallAll(false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(before, pc.Snapshot());
            Assert.False(Directory.Exists(pc.Places.Home));
        }

        [Fact]
        public void A_Discord_update_is_noticed_and_repaired()
        {
            using var pc = new FakePc();
            pc.Discord(version: "1.0.9");
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            string updated = pc.Discord(version: "1.0.10");

            Assert.Equal(TargetStatus.NeedsRepair, pc.Engine().Scan().Single().Status);
            pc.Engine().Background();
            Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);
            Assert.True(StockPatch.IsOurs(updated));

            pc.Engine().UninstallAll(false);
            Assert.False(Directory.EnumerateFileSystemEntries(pc.Root, "_app.asar", SearchOption.AllDirectories).Any());
        }

        [Theory]
        [InlineData(FakePc.FusesIntegrity, "44.0.0", "blocks theme loaders")]
        [InlineData(FakePc.FusesOnlyAsar, "44.0.0", "blocks theme loaders")]
        [InlineData("001", "44.0.0", "not known")]
        [InlineData(null, "44.0.0", "not known")]
        [InlineData(null, "?", "not known")]
        public void An_unknown_or_locked_Discord_is_left_alone(string? fuses, string electron, string reason)
        {
            using var pc = new FakePc();
            pc.Discord(fuses: fuses, electron: electron);
            var before = pc.Snapshot();
            Engine engine = pc.Engine();
            Target target = Assert.Single(engine.Scan());
            Assert.Equal(TargetStatus.Unsupported, target.Status);
            Assert.Contains(reason, target.Note);
            Assert.False(engine.Install(new[] { target }, false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void An_old_Discord_from_before_fuses_works()
        {
            using var pc = new FakePc();
            pc.Discord(version: "0.0.309", fuses: null, electron: "9.3.5");
            Engine engine = pc.Engine();
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
        }

        [Fact]
        public void A_half_finished_Discord_update_is_left_alone()
        {
            using var pc = new FakePc();
            pc.Discord(cutShort: true);
            Assert.Contains("not finished updating", pc.Engine().Scan().Single().Note);
        }

        [Fact]
        public void Phoenix_only_and_unknown_mods_are_left_alone()
        {
            using var pc = new FakePc();
            Directory.CreateDirectory(Path.Combine(pc.Places.LocalAppData, "DiscordPTB", "phoenix-2.0.1"));
            FakePc.AddMod(pc.Discord(), "require('something-else')");
            Assert.All(pc.Engine().Scan(), t => Assert.Equal(TargetStatus.Unsupported, t.Status));
        }

        [Fact]
        public void A_locked_file_fails_without_changes()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            Engine engine = pc.Engine();
            var targets = engine.Scan();
            var before = pc.Snapshot();
            using (File.Open(Path.Combine(resources, "app.asar"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.False(engine.Install(targets, false).Single().Ok);
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void A_damaged_loader_is_repaired()
        {
            using var pc = new FakePc();
            string resources = pc.Discord();
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            File.WriteAllText(Path.Combine(resources, "app.asar", "index.js"), "broken");
            Assert.Equal(TargetStatus.NeedsRepair, engine.Scan().Single().Status);
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            Assert.Equal(TargetStatus.Installed, engine.Scan().Single().Status);
        }
    }
}
