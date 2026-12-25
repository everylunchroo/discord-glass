using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;

namespace DiscordGlass.Core
{
    internal sealed class Outcome
    {
        public Outcome(string title, bool ok, string message) { Title = title; Ok = ok; Message = message; }
        public string Title { get; }
        public bool Ok { get; }
        public string Message { get; }
    }

    /// <summary>Everything the window and the command line can do.</summary>
    internal sealed class Engine
    {
        private readonly Places _places;
        private readonly Scanner _scanner;
        private readonly ThemeStore _theme;
        private readonly BackgroundTask? _task;
        private readonly Former _former;
        private readonly Log _log;
        private readonly List<string> _extraFolders;

        public Engine(Places places, IDownloader? downloader = null, bool useTask = true, IEnumerable<string>? extraFolders = null, Action<string>? former = null)
        {
            _places = places;
            _scanner = new Scanner(places);
            _theme = new ThemeStore(places, downloader ?? new HttpsDownloader());
            _task = useTask ? new BackgroundTask(places) : null;
            _former = new Former(places, useTask, former);
            _log = new Log(places.LogFile);
            _extraFolders = (extraFolders ?? Enumerable.Empty<string>()).ToList();
            State = LoadState();
        }

        public State State { get; private set; }
        public bool CanGoBack => _theme.HasPrevious && State.PreviousVersion != "";

        public List<Target> Scan()
        {
            // A folder the user added by hand is remembered through its record.
            var folders = _extraFolders.Concat(State.Targets.Concat(_former.State.Targets).Where(t => t.Kind == nameof(TargetKind.Stock)).Select(t => t.Folder));
            List<Target> targets = _scanner.Scan(folders);
            foreach (Target target in targets.Where(t => t.Kind != TargetKind.Unsupported))
            {
                try { SetStatus(target); }
                catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    target.Status = TargetStatus.Unsupported;
                    target.Note = "Its settings cannot be read, so nothing is changed. " + e.Message;
                }
            }
            return targets;
        }

        private void SetStatus(Target t)
        {
            if (_former.Has(t)) { t.Status = TargetStatus.NeedsRepair; t.Note = Former.Note; return; }
            TargetRecord? record = Record(t);
            if (t.Kind == TargetKind.Stock)
            {
                string app = Scanner.NewestApp(t.Folder)!;
                bool ours = StockPatch.IsOurs(Path.Combine(app, "resources")), cutOff = StockPatch.IsCutOff(Path.Combine(app, "resources"));
                if (!ours && !cutOff && record == null) return;
                t.Status = ours && _theme.HasTheme && StockPatch.IsHealthy(app, _places.Home, t.Id) ? TargetStatus.Installed : TargetStatus.NeedsRepair;
                if (cutOff) t.Note = "The last change was cut off, so Discord cannot start. Repair fixes it.";
                else if (!ours) t.Note = "Discord updated itself. Repair puts the theme back.";
                return;
            }
            string file = ModTheme.ThemeFile(t);
            int others = ModTheme.OtherThemes(t);
            if (record == null) t.Note = File.Exists(file) ? "Your own copy of this theme is backed up first." : others > 0 ? OthersNote(others, t) : "";
            else
            {
                bool current = File.Exists(file) && _theme.HasTheme && File.ReadAllBytes(file).SequenceEqual(_theme.ThemeBytes);
                bool on = ModTheme.IsEnabled(t);
                t.Status = current && on ? TargetStatus.Installed : TargetStatus.NeedsRepair;
                t.Note = !on ? "The theme is switched off in " + t.Title + "." : others > 0 ? OthersNote(others, t) : "";
            }
        }

        private static string OthersNote(int others, Target t) => $"{others} other theme{(others == 1 ? " is" : "s are")} also on in {t.Title}. The looks may mix.";

        public List<Target> Running(IEnumerable<Target> targets) => targets.Where(t => Programs.RunningFrom(t.ProcessFolders).Count > 0).ToList();

        public List<Outcome> Install(IReadOnlyList<Target> targets, bool closeRunning) => Locked(() =>
        {
            EnsureTheme();
            List<Outcome> results = Each(targets, closeRunning, InstallOne);
            if (results.Any(r => r.Ok)) SettleIn();
            LeaveFormer();
            return results;
        });

        private string InstallOne(Target t)
        {
            if (t.Kind == TargetKind.Unsupported) throw new InvalidOperationException(t.Note);
            bool moved = _former.Has(t);
            if (moved)
            {
                if (State.Targets.Count == 0) State.AutoUpdate = _former.State.AutoUpdate;
                _former.Remove(t);
            }
            TargetRecord? earlier = Record(t);
            TargetRecord record = t.Kind == TargetKind.Stock
                ? earlier ?? new TargetRecord { Id = t.Id, Kind = t.Kind.ToString(), Folder = t.Folder }
                : ModTheme.Prepare(t, earlier, Neighbour(t.Folder, t.Id), _places.BackupDir);
            Remember(record); // before the change, so a run that is cut off can still be undone
            try
            {
                if (t.Kind == TargetKind.Stock) StockPatch.Install(Scanner.NewestApp(t.Folder)!, _places.Home, t.Id);
                else ModTheme.Install(t, _theme.ThemeBytes);
            }
            catch when (earlier == null)
            {
                RemoveOne(t);
                throw;
            }
            return moved ? "Theme moved over from " + Former.Name : earlier == null ? "Theme installed" : "Theme repaired";
        }

        public List<Outcome> Uninstall(IReadOnlyList<Target> targets, bool closeRunning) => Locked(() =>
        {
            List<Outcome> results = Each(targets, closeRunning, t => { RemoveOne(t); return "Theme removed, Discord is as it was"; });
            LeaveFormer();
            if (State.Targets.Count == 0) RemoveSelf();
            return results;
        });

        /// <summary>Everything, including records the list no longer shows: a Discord that is gone, or that now runs a mod.</summary>
        public List<Outcome> UninstallAll(bool closeRunning) => Locked(() =>
        {
            List<Target> found = Scan();
            var shown = found.Where(t => Record(t) != null || _former.Has(t) || t.Status != TargetStatus.NotInstalled && t.Kind == TargetKind.Stock);
            var hidden = State.Targets.Where(r => found.All(t => Record(t) != r)).Select(r => new Target { Id = r.Id, Title = r.Id, Folder = r.Folder, ProcessFolders = { r.Folder } });
            return Uninstall(shown.Concat(hidden).ToList(), closeRunning);
        });

        /// <summary>Goes by the record: what the scan sees now may be another mod, or a build this program does not know.</summary>
        private void RemoveOne(Target t)
        {
            if (_former.Has(t)) _former.Remove(t);
            TargetRecord? record = Record(t);
            bool stock = record == null ? t.Kind == TargetKind.Stock : record.Kind == nameof(TargetKind.Stock);
            if (stock && Directory.Exists(t.Folder)) StockPatch.Uninstall(t.Folder);
            else if (!stock && record != null && Directory.Exists(t.Folder)) ModTheme.Uninstall(record, Neighbour(record.Folder, record.Id) != null);
            if (record == null) return;
            State.Targets.Remove(record);
            SaveState();
        }

        /// <summary>The old program and its task go once no Discord here uses them. Not worth failing over: the next run tries again.</summary>
        private void LeaveFormer()
        {
            if (_former.State.Targets.Count == 0 || Scan().Any(_former.Has)) return;
            try { _former.RemoveRest(); }
            catch (Exception e) when (e is InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { _log.Write(e.Message); }
        }

        /// <summary>Another channel of the same mod, with the same theme folder.</summary>
        private TargetRecord? Neighbour(string folder, string id) => State.Targets.FirstOrDefault(r => r.Id != id && SamePath(r.Folder, folder));

        /// <summary>Installs a newer release into every Discord that has the theme. Returns the new version, or null.
        /// The scheduled run leaves out a version the user went back from; asking by hand brings it back.</summary>
        public string? Update(bool scheduled = false)
        {
            Manifest latest = _theme.Latest();
            return Locked(() =>
            {
                if (State.Targets.Count == 0) return null; // removed while this was downloading
                State.LastCheck = DateTime.UtcNow.ToString("o");
                if (!scheduled) State.SkippedVersion = "";
                bool newer = Newer(latest.Version, State.ThemeVersion) && (State.SkippedVersion == "" || Newer(latest.Version, State.SkippedVersion));
                if (newer) Take(latest);
                SaveState();
                return newer ? latest.Version : null;
            });
        }

        private void Take(Manifest manifest)
        {
            string before = _theme.HasTheme ? State.ThemeVersion : "";
            _theme.Use(manifest);
            if (before != "") State.PreviousVersion = before;
            State.ThemeVersion = manifest.Version;
            SaveState();
            RefreshMods();
            _log.Write("theme " + manifest.Version + " in use");
        }

        public string GoBack() => Locked(() =>
        {
            _theme.GoBack();
            string left = State.ThemeVersion;
            State.ThemeVersion = State.PreviousVersion;
            State.PreviousVersion = left;
            State.SkippedVersion = Newer(left, State.ThemeVersion) ? left : "";
            SaveState();
            RefreshMods();
            _log.Write($"went back from {left} to {State.ThemeVersion}");
            return State.ThemeVersion;
        });

        /// <summary>Mods watch their theme folder, so replacing the file is safe while Discord runs. Stock Discord reads active.css itself.</summary>
        private void RefreshMods()
        {
            foreach (TargetRecord record in State.Targets.Where(t => t.Kind != nameof(TargetKind.Stock)))
            {
                string file = Path.Combine(record.Folder, "themes", Project.ThemeFile);
                if (File.Exists(file)) Files.WriteAtomic(file, _theme.ThemeBytes);
            }
        }

        public void SetAutoUpdate(bool on) => Locked(() =>
        {
            State.AutoUpdate = on;
            SaveState();
            return on;
        });

        /// <summary>The scheduled run: update the theme if allowed, and repair stock Discords that updated themselves.</summary>
        public void Background()
        {
            if (State.Targets.Count == 0) { _task?.Remove(); return; }
            if (State.AutoUpdate) TryOnline(() => Update(scheduled: true));
            Locked(() =>
            {
                var broken = Scan().Where(t => t.Kind == TargetKind.Stock && t.Status == TargetStatus.NeedsRepair && Record(t) != null && Programs.RunningFrom(t.ProcessFolders).Count == 0).ToList();
                if (broken.Count > 0) TryOnline(EnsureTheme);
                return Each(broken, false, InstallOne);
            });
        }

        private void TryOnline(Action action)
        {
            try { action(); }
            catch (Exception e) when (e is HttpRequestException or IOException or FormatException or InvalidOperationException or KeyNotFoundException or InvalidCastException or ArgumentException) { _log.Write("update skipped: " + e.Message); }
        }

        private void EnsureTheme()
        {
            if (_theme.HasTheme && State.ThemeVersion != "") return;
            Manifest manifest = ThemeStore.BuiltIn();
            try
            {
                Manifest latest = _theme.Latest();
                if (Newer(latest.Version, manifest.Version) && latest.Version != State.SkippedVersion) manifest = latest;
            }
            catch (Exception e) when (e is HttpRequestException or FormatException) { _log.Write("using the built-in theme: " + e.Message); }
            Take(manifest);
        }

        /// <summary>One change at a time, and on the newest state: the window and the update task may both be running.</summary>
        private T Locked<T>(Func<T> change)
        {
            using var mutex = new Mutex(false, "DiscordGlass-" + _places.Home.ToLowerInvariant().Replace('\\', '/'));
            if (!TryEnter(mutex)) throw new InvalidOperationException("Another copy of this program is busy. Try again in a moment.");
            try
            {
                State = LoadState();
                return change();
            }
            finally { mutex.ReleaseMutex(); }
        }

        private List<Outcome> Each(IReadOnlyList<Target> targets, bool closeRunning, Func<Target, string> action) => targets.Select(t => One(t, closeRunning, action)).ToList();

        private Outcome One(Target target, bool closeRunning, Func<Target, string> action)
        {
            try
            {
                if (closeRunning) Programs.Close(target.ProcessFolders);
                if (Programs.RunningFrom(target.ProcessFolders).Count > 0) return new Outcome(target.Title, false, "Close it first, also in the tray next to the clock.");
                string message = action(target);
                _log.Write($"{target.Id}: {message}");
                return new Outcome(target.Title, true, message);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException)
            {
                _log.Write($"{target.Id}: failed: {e}");
                return new Outcome(target.Title, false, e.Message);
            }
        }

        private static bool TryEnter(Mutex mutex)
        {
            try { return mutex.WaitOne(TimeSpan.FromSeconds(15)); }
            catch (AbandonedMutexException) { return true; }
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

        /// <summary>A Discord goes by its folder: its id and what runs in it can change. BetterDiscord's channels share a folder, so mods go by both.</summary>
        private TargetRecord? Record(Target t) => Find(State, t);

        internal static TargetRecord? Find(State state, Target t) => state.Targets.FirstOrDefault(r => SamePath(r.Folder, t.Folder) && (r.Kind == nameof(TargetKind.Stock) || r.Id == t.Id));

        private static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private void Remember(TargetRecord record)
        {
            if (!State.Targets.Contains(record)) State.Targets.Add(record);
            SaveState();
        }

        public static bool Newer(string a, string b) => b == "" || Version.Parse(a) > Version.Parse(b);

        private void SaveState() => Files.WriteAtomic(_places.StateFile, Json.Write(State));

        private State LoadState()
        {
            if (!File.Exists(_places.StateFile)) return new State();
            try { return Json.Read<State>(File.ReadAllText(_places.StateFile)) ?? new State(); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException) { throw new InvalidOperationException($"{_places.StateFile} is damaged. It lists what was changed, so it was not overwritten.", e); }
        }
    }
}
