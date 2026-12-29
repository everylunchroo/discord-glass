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
            LocalAppData = TestRoot == null ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : Path.Combine(TestRoot, "Local");
            AppData = TestRoot == null ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) : Path.Combine(TestRoot, "Roaming");
            ProgramData = TestRoot == null ? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) : Path.Combine(TestRoot, "ProgramData");
        }

        public string? TestRoot { get; }
        public string LocalAppData { get; }
        public string AppData { get; }
        public string ProgramData { get; }

        public string Home => Path.Combine(LocalAppData, "DiscordGlass");
        public string ThemeDir => Path.Combine(Home, "theme");
        public string PreviousDir => Path.Combine(Home, "previous");
        public string BackupDir => Path.Combine(Home, "backup");
        public string HealthDir => Path.Combine(Home, "health");
        public string StateFile => Path.Combine(Home, "state.json");
        public string LogFile => Path.Combine(Home, "installer.log");
        public string InstalledExe => Path.Combine(Home, "DiscordGlass.exe");

        public string StartMenuShortcut => Path.Combine(AppData, "Microsoft", "Windows", "Start Menu", "Programs", "Discord Glass.lnk");

        /// <summary>The theme as one plain file for stock Discord: base and own rules together.</summary>
        public string ActiveCss => Path.Combine(ThemeDir, "active.css");
        /// <summary>The standalone theme file that client mods load.</summary>
        public string ThemeFile => Path.Combine(ThemeDir, Project.ThemeFile);
    }
}
