using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace DiscordGlass.Core
{
    /// <summary>
    /// Versions 1.4.0 and 1.4.1 of this program were called Smokeglass and used other files, folders and a task of their own.
    /// That program knows best how to undo its changes, so it is asked to, one Discord at a time. A Discord that is not
    /// moved over stays as it is, and the old program keeps getting theme updates for it.
    /// </summary>
    internal sealed class Former
    {
        public const string Name = "Smokeglass", Owner = "smokeglass";
        public static readonly string[] Leftovers = { ".smokeglass-new", ".smokeglass-old" };
        public const string Note = "Has the theme from " + Name + ", the earlier name of this program. Repair moves it over.";
        private const int TimeoutMs = 60_000;

        private readonly string _home, _options;
        private readonly Action<string> _uninstall;

        public Former(Places places, bool useTask, Action<string>? uninstall)
        {
            _home = Path.Combine(places.LocalAppData, Name);
            _options = (places.TestRoot == null ? "" : $" --root \"{places.TestRoot}\"") + (useTask ? "" : " --no-task");
            _uninstall = uninstall ?? RunOldProgram;
        }

        /// <summary>Read each time, because the old program changes it. A damaged file counts as none: its loader is still recognised.</summary>
        public State State
        {
            get
            {
                string file = Path.Combine(_home, "state.json");
                try { return File.Exists(file) ? Json.Read<State>(File.ReadAllText(file)) ?? new State() : new State(); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException) { return new State(); }
            }
        }

        public bool Has(Target t) => Engine.Find(State, t) != null;

        public void Remove(Target t) => _uninstall(Engine.Find(State, t)!.Id);

        /// <summary>What is left when none of the Discords on this PC has it any more.</summary>
        public void RemoveRest() => _uninstall("");

        private void RunOldProgram(string id)
        {
            string exe = Path.Combine(_home, Name + ".exe");
            if (!File.Exists(exe))
                throw new InvalidOperationException($"This Discord has the theme from {Name}, the earlier name of this program, but {Name}.exe is missing. Get it from {Project.HomePage}/releases/tag/v1.4.1, remove the theme with it, then try again.");
            var start = new ProcessStartInfo(exe, "uninstall" + (id == "" ? "" : $" --target \"{id}\"") + _options)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetTempPath(),
            };
            using Process old = Process.Start(start)!;
            string said = old.StandardOutput.ReadToEnd().Trim();
            if (!old.WaitForExit(TimeoutMs)) throw new InvalidOperationException(Name + ", the earlier version of this program, does not answer. Try again in a moment.");
            if (old.ExitCode != 0) throw new InvalidOperationException($"{Name}, the earlier version of this program, could not be removed. {said}");
        }
    }
}
