using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>Finds, closes and starts Discord. A program counts only by the folder it runs from, never by its name.</summary>
    internal static class Programs
    {
        private const uint QueryLimitedInformation = 0x1000;
        private const int CloseTimeoutMs = 10_000;

        public static List<Process> RunningFrom(IEnumerable<string> folders)
        {
            string[] roots = folders.Select(f => f.TrimEnd('\\') + "\\").ToArray();
            return Process.GetProcesses().Where(p => PathOf(p.Id) is { } path && roots.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        public static void Close(IEnumerable<string> folders)
        {
            foreach (Process process in RunningFrom(folders))
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(CloseTimeoutMs);
                }
                catch (InvalidOperationException) { /* already gone */ }
                catch (Win32Exception) when (process.HasExited) { /* already gone */ }
            }
        }

        public static void Launch(Target target)
        {
            if (File.Exists(target.LaunchFolder)) { Start(target.LaunchFolder, ""); return; }
            string root = target.LaunchFolder;
            string app = Scanner.NewestApp(root) ?? throw new InvalidOperationException("Discord was not found.");
            string exe = Path.GetFileName(StockPatch.MainExe(app) ?? throw new InvalidOperationException("Discord was not found."));
            string starter = Path.Combine(root, exe), update = Path.Combine(root, "Update.exe");
            if (File.Exists(starter)) Start(starter, "");
            else if (File.Exists(update)) Start(update, "--processStart " + exe);
            else Start(Path.Combine(app, exe), "");
        }

        private static void Start(string file, string arguments) =>
            Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file)! })?.Dispose();

        private static string? PathOf(int id)
        {
            IntPtr handle = OpenProcess(QueryLimitedInformation, false, id);
            if (handle == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(1024);
                int size = path.Capacity;
                return QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : null;
            }
            finally { CloseHandle(handle); }
        }

        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
    }
}
