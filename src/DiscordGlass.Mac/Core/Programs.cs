using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DiscordGlass.Core
{
    /// <summary>Finds, closes and starts Discord. A program counts only by the folder it runs from, never by its name.</summary>
    internal static class Programs
    {
        private const int CloseTimeoutMs = 10_000, Terminate = 15;

        public static List<Process> RunningFrom(IEnumerable<string> folders)
        {
            string[] roots = folders.Select(f => f.TrimEnd('/') + "/").ToArray();
            return Process.GetProcesses().Where(p => PathOf(p) is { } path && roots.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        /// <summary>Asks the main program first and leaves its helpers to it, the way logging out does, so Discord can save. What is left after ten seconds is ended.</summary>
        public static void Close(IEnumerable<string> folders)
        {
            List<Process> running = RunningFrom(folders);
            List<Process> main = running.Where(p => PathOf(p)?.Contains("/Frameworks/", StringComparison.Ordinal) == false).ToList();
            foreach (Process process in main) Signal(process.Id, Terminate);
            var clock = Stopwatch.StartNew();
            foreach (Process process in running)
            {
                try
                {
                    if (process.WaitForExit((int)Math.Max(0, CloseTimeoutMs - clock.ElapsedMilliseconds))) continue;
                    process.Kill();
                    process.WaitForExit(CloseTimeoutMs);
                }
                catch (InvalidOperationException) { /* already gone */ }
                catch (Win32Exception) when (process.HasExited) { /* already gone */ }
            }
        }

        /// <summary>By path: Discord.app and the program it starts share one bundle id.</summary>
        public static void Launch(Target target)
        {
            if (!Directory.Exists(target.LaunchFolder)) throw new InvalidOperationException("Discord was not found.");
            if (MacApp.Run("/usr/bin/open", target.LaunchFolder) != 0) throw new InvalidOperationException("macOS could not open " + target.Title + ".");
        }

        private static string? PathOf(Process process)
        {
            try { return process.MainModule?.FileName; }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException) { return null; } // another user's, or gone
        }

        [DllImport("libc", EntryPoint = "kill")] private static extern int Signal(int process, int signal);
    }
}
