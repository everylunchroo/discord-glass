using System;
using System.IO;

namespace DiscordGlass.Core
{
    /// <summary>Every folder the program reads or writes. "--root" moves all of them, so tests never reach a real Discord.</summary>
    internal sealed class Places
    {
        public Places(string? testRoot = null)
        {
            TestRoot = testRoot == null ? null : Path.GetFullPath(testRoot);
            string user = TestRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AppData = Path.Combine(user, "Library", "Application Support");
            LaunchAgents = Path.Combine(user, "Library", "LaunchAgents");
            UserApplications = Path.Combine(user, "Applications");
            Applications = TestRoot == null ? "/Applications" : Path.Combine(TestRoot, "SharedApplications");
        }

        public string? TestRoot { get; }
        /// <summary>macOS has one folder where Windows has two; the shared code uses both names.</summary>
        public string AppData { get; }
        public string LocalAppData => AppData;
        public string LaunchAgents { get; }
        public string Applications { get; }
        public string UserApplications { get; }

        public string Home => Path.Combine(AppData, "DiscordGlass");
        public string ThemeDir => Path.Combine(Home, "theme");
        public string PreviousDir => Path.Combine(Home, "previous");
        public string BackupDir => Path.Combine(Home, "backup");
        public string HealthDir => Path.Combine(Home, "health");
        public string StateFile => Path.Combine(Home, "state.json");
        public string LogFile => Path.Combine(Home, "installer.log");
        /// <summary>The copy the update task runs, when the program was not put in an Applications folder by hand.</summary>
        public string InstalledApp => Path.Combine(UserApplications, "Discord Glass.app");

        /// <summary>The theme as one plain file for stock Discord: base and own rules together.</summary>
        public string ActiveCss => Path.Combine(ThemeDir, "active.css");
        /// <summary>The standalone theme file that client mods load.</summary>
        public string ThemeFile => Path.Combine(ThemeDir, Project.ThemeFile);
    }
}
