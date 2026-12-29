using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace DiscordGlass.Core
{
    /// <summary>What the engine does differently on Windows.</summary>
    internal sealed partial class Engine
    {
        /// <summary>Windows locks the files of a running Discord.</summary>
        private static readonly bool ChangesWhileOpen = false;
        /// <summary>The task itself runs every six hours.</summary>
        private static bool UpdateIsDue => true;
        private string LockName => "DiscordGlass-" + _places.Home.ToLowerInvariant().Replace('\\', '/');

        private void SetStockStatus(Target t, string app, bool known)
        {
            string resources = Path.Combine(app, "resources");
            bool ours = StockPatch.IsOurs(resources), cutOff = StockPatch.IsCutOff(resources);
            if (!ours && !cutOff && !known) return;
            t.Status = ours && _theme.HasTheme && StockPatch.IsHealthy(app, _places.Home, t.Id) ? TargetStatus.Installed : TargetStatus.NeedsRepair;
            if (cutOff) t.Note = "The last change was cut off, so Discord cannot start. Repair fixes it.";
            else if (!ours) t.Note = "Discord updated itself. Repair puts the theme back.";
        }

        /// <summary>Keeps a copy of the program for the update task, and a Start menu entry to open it again.</summary>
        private void SettleIn()
        {
            string self = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(self, _places.InstalledExe, StringComparison.OrdinalIgnoreCase)) File.Copy(self, _places.InstalledExe, overwrite: true);
            Shortcut.Create(_places.StartMenuShortcut, _places.InstalledExe);
            _task?.Create();
        }

        private void RemoveSelf()
        {
            _task?.Remove();
            if (File.Exists(_places.StartMenuShortcut)) File.Delete(_places.StartMenuShortcut);
            State = new State();
            string self = Assembly.GetExecutingAssembly().Location;
            bool runsFromHome = self.StartsWith(_places.Home + "\\", StringComparison.OrdinalIgnoreCase);
            if (runsFromHome)
            {
                File.Delete(_places.StateFile);
                AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteHomeAfterExit();
            }
            else if (Directory.Exists(_places.Home)) Directory.Delete(_places.Home, true);
        }

        /// <summary>A running exe cannot delete itself, so cmd does it a moment later, unless the theme was installed again by then.</summary>
        internal Process DeleteHomeAfterExit() => Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 3 127.0.0.1 >nul & if not exist \"{_places.StateFile}\" rmdir /s /q \"{_places.Home}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
    }
}
