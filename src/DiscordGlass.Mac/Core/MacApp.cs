using System;
using System.Diagnostics;
using System.IO;

namespace DiscordGlass.Core
{
    /// <summary>This program as an app bundle, and the system tools it uses.</summary>
    internal static class MacApp
    {
        /// <summary>The .app this program runs from, or null when it was started some other way.</summary>
        public static string? Bundle { get; } = Find(AppContext.BaseDirectory);

        public static string Program(string bundle) => Path.Combine(bundle, "Contents", "MacOS", "DiscordGlass");

        private static string? Find(string folder)
        {
            string macOS = folder.TrimEnd('/'), contents = Path.GetDirectoryName(macOS) ?? "";
            return macOS.EndsWith(".app/Contents/MacOS", StringComparison.Ordinal) ? Path.GetDirectoryName(contents) : null;
        }

        /// <summary>ditto keeps the signature. The copy is made by a program the user has already allowed, so it does not ask again.</summary>
        public static void CopyTo(string bundle, string target)
        {
            string incoming = target + ".new";
            if (Directory.Exists(incoming)) Directory.Delete(incoming, true);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (Run("/usr/bin/ditto", "--noqtn", bundle, incoming) != 0) throw new IOException("The program could not be copied to " + target + ".");
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(incoming, target);
        }

        public static int Run(string file, params string[] arguments)
        {
            var start = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string argument in arguments) start.ArgumentList.Add(argument);
            using Process process = Process.Start(start)!;
            process.StandardOutput.ReadToEndAsync();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode;
        }
    }
}
