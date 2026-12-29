using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>What the engine does differently on a Mac.</summary>
    internal sealed partial class Engine
    {
        private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(5.5);

        /// <summary>Only a script is changed, and Discord has long read it by then. The theme shows after a restart.</summary>
        private static readonly bool ChangesWhileOpen = true;
        /// <summary>launchd also starts the task when Discord updates itself, which is no reason to go online each time.</summary>
        private bool UpdateIsDue => !DateTime.TryParse(State.LastCheck, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime last) || DateTime.UtcNow - last > CheckEvery || last > DateTime.UtcNow;
        /// <summary>Global, because the window, Terminal and launchd are different sessions. Hashed, because a name may not contain a slash.</summary>
        private string LockName => "Global\\DiscordGlass-" + Files.Sha256(Encoding.UTF8.GetBytes(_places.Home));

        private void SetStockStatus(Target t, string app, bool known)
        {
            bool ours = StockPatch.IsOurs(app);
            if (!ours && !known) return;
            t.Status = ours && _theme.HasTheme && StockPatch.IsHealthy(app, _places.Home, t.Id) ? TargetStatus.Installed : TargetStatus.NeedsRepair;
            if (!ours) t.Note = "Discord updated itself. Repair puts the theme back.";
        }

        /// <summary>The update task needs a program that stays where it is, so one opened from Downloads is copied to ~/Applications.</summary>
        private void SettleIn()
        {
            if (MacApp.Bundle is not { } self) return; // started from the build folder
            bool stays = Path.GetDirectoryName(self) is { } folder && (folder == _places.Applications || folder == _places.UserApplications);
            if (!stays) MacApp.CopyTo(self, _places.InstalledApp);
            _task?.Create(MacApp.Program(stays ? self : _places.InstalledApp));
        }

        /// <summary>An app the user put in Applications stays there; our own folder and our own copy go.</summary>
        private void RemoveSelf()
        {
            State = new State();
            _task?.Remove();
            if (MacApp.Bundle == _places.InstalledApp)
            {
                File.Delete(_places.StateFile);
                DeleteAfterExit(Environment.ProcessId);
                return;
            }
            foreach (string folder in new[] { _places.Home, _places.InstalledApp }) if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        /// <summary>A running app still reads its own files, so sh waits until it has quit and deletes them then, unless the theme was installed again.</summary>
        internal Process DeleteAfterExit(int process)
        {
            var start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, WorkingDirectory = "/" };
            foreach (string argument in new[] { "-c", "while kill -0 \"$4\" 2>/dev/null; do sleep 1; done; [ -e \"$1\" ] || rm -rf \"$2\" \"$3\"", "sh", _places.StateFile, _places.Home, _places.InstalledApp, process.ToString(CultureInfo.InvariantCulture) }) start.ArgumentList.Add(argument);
            return Process.Start(start)!;
        }
    }
}
