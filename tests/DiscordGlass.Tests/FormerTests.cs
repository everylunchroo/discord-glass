using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiscordGlass.Core;
using Xunit;

namespace DiscordGlass.Tests
{
    /// <summary>Moving over from Smokeglass, the first name of this program. The old program is played by <see cref="OldUninstall"/>.</summary>
    public class FormerTests
    {
        private const string OldLoader = "// Smokeglass theme loader\nvar id='smokeglass'";
        private readonly List<string> _asked = new List<string>();

        private static string OldState(FakePc pc) => Path.Combine(pc.Places.LocalAppData, "Smokeglass", "state.json");

        private static void OldInstall(FakePc pc, bool autoUpdate, params TargetRecord[] targets) =>
            pc.Write("Local/Smokeglass/state.json", Json.Write(new State { ThemeVersion = "1.4.1", AutoUpdate = autoUpdate, Targets = targets.ToList() }));

        private static TargetRecord Stock(FakePc pc, string id, string folder) => new TargetRecord { Id = id, Kind = "Stock", Folder = Path.Combine(pc.Places.LocalAppData, folder) };

        /// <summary>What Smokeglass.exe uninstall --target does: undo one Discord, and leave nothing behind after the last one.</summary>
        private void OldUninstall(FakePc pc, string id)
        {
            _asked.Add(id);
            State state = Json.Read<State>(File.ReadAllText(OldState(pc)))!;
            foreach (TargetRecord record in state.Targets.Where(r => id == "" || r.Id == id).ToList())
            {
                state.Targets.Remove(record);
                if (record.Kind != "Stock")
                {
                    File.WriteAllText(record.SettingsFile, record.SettingsBefore);
                    File.Delete(Path.Combine(record.Folder, "themes", "Smokeglass.theme.css"));
                    continue;
                }
                if (!Directory.Exists(record.Folder)) continue;
                string resources = Path.Combine(Scanner.NewestApp(record.Folder)!, "resources");
                Directory.Delete(Path.Combine(resources, "app.asar"), true);
                File.Move(Path.Combine(resources, "_app.asar"), Path.Combine(resources, "app.asar"));
            }
            if (state.Targets.Count == 0) Directory.Delete(Path.GetDirectoryName(OldState(pc))!, true);
            else File.WriteAllText(OldState(pc), Json.Write(state));
        }

        private Engine NewEngine(FakePc pc, Action<string>? old = null) => new Engine(pc.Places, pc, useTask: false, former: old ?? (id => OldUninstall(pc, id)));

        private static string Loader(string resources) => File.ReadAllText(Path.Combine(resources, "app.asar", "index.js"));

        [Fact]
        public void An_old_install_is_shown_and_moves_over()
        {
            using var pc = new FakePc();
            string stable = pc.Discord(), ptb = pc.Discord("DiscordPTB");
            Dictionary<string, string> clean = pc.Snapshot();
            FakePc.AddMod(stable, OldLoader);
            FakePc.AddMod(ptb, OldLoader);
            OldInstall(pc, autoUpdate: false, Stock(pc, "discord-stable", "Discord"), Stock(pc, "discord-ptb", "DiscordPTB"));

            Engine engine = NewEngine(pc);
            List<Target> shown = engine.Scan();
            Assert.All(shown, t => Assert.Equal(TargetStatus.NeedsRepair, t.Status));
            Assert.All(shown, t => Assert.Contains("Smokeglass", t.Note));

            Assert.All(engine.Install(shown.Where(t => t.Id == "discord-ptb").ToList(), false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(new[] { "discord-ptb" }, _asked); // the other one was not chosen, so it stays with the old program
            Assert.DoesNotContain("smokeglass", Loader(ptb), StringComparison.OrdinalIgnoreCase); // or the old program would take it for its own
            Assert.Equal(OldLoader, Loader(stable));
            Assert.False(engine.State.AutoUpdate);

            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            Assert.False(File.Exists(OldState(pc)));
            Assert.All(engine.Scan(), t => Assert.Equal(TargetStatus.Installed, t.Status));
            Assert.False(NewEngine(pc).State.AutoUpdate);

            engine.UninstallAll(false);
            Assert.Equal(clean, pc.Snapshot());
        }

        [Fact]
        public void When_the_old_program_fails_nothing_new_is_added()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), OldLoader);
            OldInstall(pc, true, Stock(pc, "discord-stable", "Discord"));
            Dictionary<string, string> before = pc.Snapshot();

            Engine engine = NewEngine(pc, _ => throw new InvalidOperationException("no luck"));
            Outcome result = Assert.Single(engine.Install(engine.Scan(), false));
            Assert.False(result.Ok);
            Assert.Equal("no luck", result.Message);
            Assert.Equal(before, pc.Snapshot());
            Assert.Empty(NewEngine(pc).State.Targets);
        }

        [Fact]
        public void A_failed_download_leaves_the_old_theme_alone()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), OldLoader);
            OldInstall(pc, true, Stock(pc, "discord-stable", "Discord"));
            pc.Web.Clear();
            Engine engine = NewEngine(pc);
            Assert.ThrowsAny<Exception>(() => engine.Install(engine.Scan(), false));
            Assert.Empty(_asked);
        }

        [Fact]
        public void In_a_client_mod_only_the_new_theme_and_the_users_own_stay_on()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), "require('vencord')");
            const string before = "{\n    \"enabledThemes\": [\"mine.css\"],\n    \"x\": 1\n}";
            string settings = pc.Write("Roaming/Vencord/settings/settings.json", before.Replace("[\"mine.css\"]", "[\"mine.css\",\"Smokeglass.theme.css\"]"));
            string folder = Path.Combine(pc.Places.AppData, "Vencord"), oldTheme = pc.Write("Roaming/Vencord/themes/Smokeglass.theme.css", "/* old */");
            OldInstall(pc, true, new TargetRecord { Id = "vencord", Kind = "Vencord", Folder = folder, SettingsFile = settings, SettingsBefore = before });

            Engine engine = NewEngine(pc);
            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(new[] { "mine.css", "DiscordGlass.theme.css" }, Json.StringList(Json.RawValue(File.ReadAllText(settings), "enabledThemes")!));
            Assert.False(File.Exists(oldTheme));

            engine.UninstallAll(false);
            Assert.Equal(before, File.ReadAllText(settings));
        }

        [Fact]
        public void Removing_also_removes_an_old_install()
        {
            using var pc = new FakePc();
            string stable = pc.Discord();
            Dictionary<string, string> clean = pc.Snapshot();
            FakePc.AddMod(stable, OldLoader);
            OldInstall(pc, true, Stock(pc, "discord-stable", "Discord"), Stock(pc, "discord-canary", "DiscordCanary")); // Canary is gone from this PC

            Assert.All(NewEngine(pc).UninstallAll(false), r => Assert.True(r.Ok, r.Message));
            Assert.Equal(new[] { "discord-stable", "" }, _asked);
            Assert.Equal(clean, pc.Snapshot());
        }

        [Fact]
        public void An_old_loader_without_its_program_is_replaced_and_can_be_undone()
        {
            using var pc = new FakePc();
            string stable = pc.Discord();
            Dictionary<string, string> clean = pc.Snapshot();
            FakePc.AddMod(stable, OldLoader);

            Engine engine = NewEngine(pc);
            Assert.All(engine.Install(engine.Scan(), false), r => Assert.True(r.Ok, r.Message));
            Assert.DoesNotContain("smokeglass", Loader(stable), StringComparison.OrdinalIgnoreCase);
            engine.UninstallAll(false);
            Assert.Equal(clean, pc.Snapshot());
            Assert.Empty(_asked);
        }

        [Fact]
        public void Without_the_old_exe_the_person_is_told_what_to_do()
        {
            using var pc = new FakePc();
            FakePc.AddMod(pc.Discord(), OldLoader);
            OldInstall(pc, true, Stock(pc, "discord-stable", "Discord"));
            Engine engine = pc.Engine(); // the real way: starts the old exe
            Outcome result = Assert.Single(engine.Install(engine.Scan(), false));
            Assert.False(result.Ok);
            Assert.Contains("releases/tag/v1.4.1", result.Message);
        }
    }
}
