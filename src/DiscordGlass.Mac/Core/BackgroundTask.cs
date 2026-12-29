using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;

namespace DiscordGlass.Core
{
    /// <summary>
    /// A launchd agent for this user only. It runs a few seconds, four times a day and when Discord's updater has installed
    /// something, without a window.
    /// </summary>
    internal sealed class BackgroundTask
    {
        private const string BundleId = "io.github.everylunchroo.discord-glass";
        private const int Every = 6 * 60 * 60, LeastSecondsBetweenRuns = 2, Tries = 10, WaitMs = 300;
        private readonly Places _places;
        public BackgroundTask(Places places) { _places = places; }

        private string Label => BundleId + ".update" + (_places.TestRoot == null ? "" : ".test-" + Files.Sha256(System.Text.Encoding.UTF8.GetBytes(_places.TestRoot)).Substring(0, 8));
        private string PlistFile => Path.Combine(_places.LaunchAgents, Label + ".plist");
        private static string Domain => "gui/" + UserId();

        public bool Exists => File.Exists(PlistFile);

        public void Create(string program)
        {
            Files.WriteAtomic(PlistFile, Plist(program));
            MacApp.Run("/bin/launchctl", "bootout", Domain + "/" + Label); // fails when it was not loaded, which is fine
            // bootout answers before the old task is gone, and until then macOS refuses the new one
            for (int left = Tries; MacApp.Run("/bin/launchctl", "bootstrap", Domain, PlistFile) != 0; System.Threading.Thread.Sleep(WaitMs))
                if (--left == 0) throw new InvalidOperationException("macOS did not accept the update task. Allow Discord Glass in System Settings, General, Login Items.");
        }

        /// <summary>The file goes first: when the task removes itself, bootout ends this very program.</summary>
        public void Remove()
        {
            if (!Exists) return;
            File.Delete(PlistFile);
            MacApp.Run("/bin/launchctl", "bootout", Domain + "/" + Label);
        }

        internal string Plist(string program)
        {
            string[] arguments = _places.TestRoot == null ? new[] { program, "background" } : new[] { program, "background", "--root", _places.TestRoot };
            string List(System.Collections.Generic.IEnumerable<string> items) => "<array>" + string.Concat(items.Select(i => $"<string>{SecurityElement.Escape(i)}</string>")) + "</array>";
            return $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<!DOCTYPE plist PUBLIC ""-//Apple//DTD PLIST 1.0//EN"" ""http://www.apple.com/DTDs/PropertyList-1.0.dtd"">
<plist version=""1.0"">
<dict>
  <key>Label</key><string>{SecurityElement.Escape(Label)}</string>
  <key>AssociatedBundleIdentifiers</key><string>{BundleId}</string>
  <key>ProgramArguments</key>{List(arguments)}
  <key>StartInterval</key><integer>{Every}</integer>
  <key>WatchPaths</key>{List(Scanner.UpdateMarks(_places))}
  <key>ThrottleInterval</key><integer>{LeastSecondsBetweenRuns}</integer>
  <key>ProcessType</key><string>Background</string>
</dict>
</plist>
";
        }

        [DllImport("libc", EntryPoint = "getuid")] private static extern uint UserId();
    }
}
