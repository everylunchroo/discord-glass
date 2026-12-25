using System;
using System.IO;
using System.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    public class UpdateTests
    {
        private static Engine Installed(FakePc pc)
        {
            pc.Discord();
            Engine engine = pc.Engine();
            Assert.True(engine.Install(engine.Scan(), false).Single().Ok);
            return engine;
        }

        [Fact]
        public void A_newer_release_is_used_and_can_be_undone()
        {
            using var pc = new FakePc();
            Engine engine = Installed(pc);
            Assert.Null(engine.Update());
            pc.Publish("9.1.0");
            Assert.Equal("9.1.0", engine.Update());
            Assert.Contains("9.1.0", File.ReadAllText(pc.Places.ActiveCss));

            Assert.Equal("9.0.0", engine.GoBack());
            Assert.Contains("9.0.0", File.ReadAllText(pc.Places.ActiveCss));
            pc.Engine().Background();
            Assert.Equal("9.0.0", pc.Engine().State.ThemeVersion); // the version the user left does not come back by itself
            Assert.Equal("9.1.0", pc.Engine().Update()); // but it does when they ask for it
            Assert.Equal("9.0.0", pc.Engine().GoBack());
            pc.Publish("9.2.0");
            Assert.Equal("9.2.0", pc.Engine().Update());
        }

        [Theory]
        [InlineData("active.css")]
        [InlineData("DiscordGlass.theme.css")]
        public void A_damaged_theme_file_is_noticed_and_repaired(string name)
        {
            using var pc = new FakePc();
            Engine engine = Installed(pc);
            pc.Publish("9.1.0");
            engine.Update();
            string file = Path.Combine(pc.Places.ThemeDir, name), good = File.ReadAllText(file);
            File.WriteAllText(file, good.Substring(0, good.Length - 5));

            Assert.Equal(TargetStatus.NeedsRepair, pc.Engine().Scan().Single().Status);
            pc.Engine().Background();
            Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);
            Assert.Equal(good, File.ReadAllText(file));
            Assert.Equal("9.0.0", pc.Engine().GoBack());
        }

        [Fact]
        public void An_older_release_is_ignored()
        {
            using var pc = new FakePc();
            Engine engine = Installed(pc);
            pc.Publish("8.9.9");
            Assert.Null(engine.Update());
        }

        [Fact]
        public void A_wrong_checksum_changes_nothing()
        {
            using var pc = new FakePc();
            Engine engine = Installed(pc);
            string before = File.ReadAllText(pc.Places.ActiveCss);
            pc.Publish("9.1.0", themeHash: new string('0', 64));
            Assert.Throws<FormatException>(() => engine.Update());
            Assert.Equal(before, File.ReadAllText(pc.Places.ActiveCss));
            Assert.Equal("9.0.0", pc.Engine().State.ThemeVersion);
            pc.Engine().Background(); // the scheduled run logs it and carries on
        }

        [Theory]
        [InlineData("https://example.com/base.css")]
        [InlineData("http://raw.githubusercontent.com/CapnKitten/BetterDiscord/a/b.css")]
        [InlineData("https://raw.githubusercontent.com/someone/else/a/b.css")]
        public void Other_addresses_are_refused(string url)
        {
            using var pc = new FakePc();
            Engine engine = Installed(pc);
            pc.Publish("9.1.0", baseUrl: url);
            Assert.Throws<FormatException>(() => engine.Update());
        }

        [Fact]
        public void Off_means_off()
        {
            using var pc = new FakePc();
            Installed(pc).SetAutoUpdate(false);
            pc.Publish("9.1.0");
            pc.Engine().Background();
            Assert.Equal("9.0.0", pc.Engine().State.ThemeVersion);
        }

        [Fact]
        public void Plain_http_is_refused() => Assert.Throws<InvalidOperationException>(() => new HttpsDownloader().Get("http://example.com/"));
    }

    public class JsonTests
    {
        [Theory]
        [InlineData("{}", "{\n    \"k\": 1\n}")]
        [InlineData("{\"a\":[1,\"]\"]}", "{\n    \"k\": 1,\"a\":[1,\"]\"]}")]
        [InlineData("{\"k\" : {\"x\":\"}\"} , \"z\":2}", "{\"k\" : 1 , \"z\":2}")]
        public void Set_edits_one_value(string before, string after) => Assert.Equal(after, Json.SetRawValue(before, "k", "1"));

        [Theory]
        [InlineData("{\"a\":1,\"k\":2,\"b\":3}")]
        [InlineData("{\"k\":2,\"a\":1,\"b\":3}")]
        [InlineData("{\n  \"a\": 1,\n  \"b\": 3,\n  \"k\": 2\n}")]
        public void Remove_keeps_the_rest_valid(string text)
        {
            var rest = Json.ParseObject(Json.RemoveKey(text, "k"));
            Assert.Equal(new[] { "a", "b" }, rest.Keys.OrderBy(k => k));
        }
    }
}
