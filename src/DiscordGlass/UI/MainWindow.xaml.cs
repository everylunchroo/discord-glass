using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using DiscordGlass.Core;

namespace DiscordGlass.UI
{
    internal partial class MainWindow : Window
    {
        private readonly Func<IReadOnlyCollection<string>, Engine> _createEngine;
        private readonly List<string> _folders;
        private Engine _engine;
        /// <summary>What "Close and continue" will do once the user agrees.</summary>
        private Func<Task>? _confirmed;

        public MainWindow(Func<IReadOnlyCollection<string>, Engine> createEngine, IEnumerable<string> folders)
        {
            InitializeComponent();
            _createEngine = createEngine;
            _folders = folders.ToList();
            _engine = createEngine(_folders);
            Mark.Source = BitmapFrame.Create(new Uri("pack://application:,,,/DiscordGlass;component/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
            ShowTargets(_engine.Scan());
        }

        private IEnumerable<TargetCard> AllCards => Cards.Children.OfType<TargetCard>();
        private List<Target> Selected => AllCards.Where(c => c.IsSelected).Select(c => c.Target).ToList();

        private void ShowTargets(List<Target> targets)
        {
            Cards.Children.Clear();
            foreach (Target target in targets) Cards.Children.Add(new TargetCard(target, target.Status != TargetStatus.Installed, Resources, ShowButtons, OpenDiscord));
            if (targets.Count == 0) Cards.Children.Add(new System.Windows.Controls.TextBlock { Text = "No Discord was found on this PC.", Foreground = (Brush)Resources["InkSoft"], Margin = new Thickness(2, 4, 0, 0) });
            ShowUpdates();
            ShowButtons();
        }

        private void ShowUpdates()
        {
            State state = _engine.State;
            VersionText.Text = "Theme " + (state.ThemeVersion == "" ? Project.Version : state.ThemeVersion);
            CheckedText.Text = state.LastCheck == "" ? "Not checked for updates yet" : "Last checked " + DateTime.Parse(state.LastCheck, null, DateTimeStyles.RoundtripKind).ToLocalTime().ToString("g");
            AutoUpdate.IsChecked = state.AutoUpdate;
            bool installed = state.Targets.Count > 0;
            CheckNow.IsEnabled = AutoUpdate.IsEnabled = installed;
            GoBack.Visibility = _engine.CanGoBack ? Visibility.Visible : Visibility.Collapsed;
            GoBack.Content = "Go back to " + state.PreviousVersion;
        }

        private void ShowButtons()
        {
            if (_confirmed != null) { EndQuestion(); return; } // the answer was for the old choice
            List<Target> chosen = Selected;
            Primary.Content = chosen.Count > 0 && chosen.All(t => t.Status != TargetStatus.NotInstalled) ? "Repair theme" : "Install theme";
            Primary.IsEnabled = chosen.Count > 0;
            Remove.IsEnabled = chosen.Any(HasTheme) || OnlyHiddenLeft;
        }

        private static bool HasTheme(Target t) => t.Status is TargetStatus.Installed or TargetStatus.NeedsRepair;

        /// <summary>The theme is still noted for a Discord that is gone, unknown or taken over by a mod. No card can remove that.</summary>
        private bool OnlyHiddenLeft => _engine.State.Targets.Count > 0 && !AllCards.Any(c => HasTheme(c.Target));

        private async void OnPrimary(object sender, RoutedEventArgs e)
        {
            if (_confirmed is { } go) { EndQuestion(); await go(); return; }
            List<Target> chosen = Selected;
            await AskToClose(chosen, close => _engine.Install(chosen, close));
        }

        private async void OnRemove(object sender, RoutedEventArgs e)
        {
            if (OnlyHiddenLeft) { await AskToClose(AllCards.Select(c => c.Target).ToList(), _engine.UninstallAll); return; }
            List<Target> chosen = Selected.Where(HasTheme).ToList();
            await AskToClose(chosen, close => _engine.Uninstall(chosen, close));
        }

        private async Task AskToClose(List<Target> chosen, Func<bool, List<Outcome>> action)
        {
            List<Target> open = _engine.Running(chosen);
            if (open.Count == 0) { await Change(() => action(false)); return; }
            _confirmed = () => Change(() => action(true));
            Say(string.Join(" and ", open.Select(t => t.Kind == TargetKind.Stock ? t.Title : "Discord with " + t.Title)) + (open.Count == 1 ? " is" : " are") + " open and has to close first. An unsent message or a call would be lost.", "Warn");
            Primary.Content = "Close Discord and continue";
            Primary.IsEnabled = true;
            Cancel.Visibility = Visibility.Visible;
            Remove.Visibility = Visibility.Collapsed;
        }

        private void EndQuestion()
        {
            _confirmed = null;
            Cancel.Visibility = Message.Visibility = Visibility.Collapsed;
            Remove.Visibility = Visibility.Visible;
            ShowButtons();
        }

        private void OnCancel(object sender, RoutedEventArgs e) => EndQuestion();

        private Task Change(Func<List<Outcome>> action) => Work(() =>
        {
            List<Outcome> results = action();
            bool ok = results.All(r => r.Ok);
            string text = ok && results.Count > 0 ? results[0].Message + ". Open Discord to see it." : string.Join("\n", results.Where(r => !r.Ok).Select(r => r.Title + ": " + r.Message));
            bool removed = ok && results.Any(r => r.Message.StartsWith("Theme removed", StringComparison.Ordinal));
            return Report.From(removed ? "Theme removed. Discord is as it was before." : text, ok);
        });

        /// <summary>Runs work off the window's thread, then shows one line about it and the new state.</summary>
        private async Task Work(Func<Report> work)
        {
            if (_confirmed != null) EndQuestion();
            Busy.Visibility = Visibility.Visible;
            Message.Visibility = Visibility.Collapsed;
            Root.IsEnabled = false;
            try
            {
                Report report = await Task.Run(work);
                Say(report.Text, report.Ok ? "Good" : "Bad");
            }
            catch (Exception error) { Say(error is System.Net.Http.HttpRequestException ? "The download failed. Check your internet connection and try again." : error.Message, "Bad"); }
            finally
            {
                Busy.Visibility = Visibility.Collapsed;
                Root.IsEnabled = true;
                ShowTargets(_engine.Scan());
            }
        }

        private readonly struct Report
        {
            private Report(string text, bool ok) { Text = text; Ok = ok; }
            public string Text { get; }
            public bool Ok { get; }
            public static Report Good(string text) => new Report(text, true);
            public static Report From(string text, bool ok) => new Report(text, ok);
        }

        private void Say(string text, string color)
        {
            Message.Text = text;
            Message.Foreground = (Brush)Resources[color];
            Message.Visibility = Visibility.Visible;
        }

        private async void OnCheckNow(object sender, RoutedEventArgs e) => await Work(() => Report.Good(_engine.Update() is { } version ? "Theme " + version + " is in use. Open Discords change by themselves." : "You have the newest version."));

        private async void OnGoBack(object sender, RoutedEventArgs e) => await Work(() => Report.Good("Now using " + _engine.GoBack() + "."));

        private async void OnAutoUpdate(object sender, RoutedEventArgs e)
        {
            bool on = AutoUpdate.IsChecked == true;
            await Work(() => { _engine.SetAutoUpdate(on); return Report.Good("Automatic theme updates are " + (on ? "on." : "off.")); });
        }

        private void OnAddFolder(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Title = "Choose Discord's program file", Filter = "Discord|Discord*.exe" };
            if (dialog.ShowDialog(this) != true) return;
            // The file is in Discord\app-x.y.z or in Discord itself.
            string folder = Path.GetDirectoryName(dialog.FileName)!;
            string root = Path.GetFileName(folder).StartsWith("app-", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(folder)! : folder;
            if (Scanner.NewestApp(root) == null) { Say("That folder does not contain a Discord this program knows.", "Bad"); return; }
            _folders.Add(root);
            _engine = _createEngine(_folders);
            ShowTargets(_engine.Scan());
        }

        private void OpenDiscord(Target target)
        {
            try
            {
                if (target.Status == TargetStatus.NeedsRepair && _engine.Running(new[] { target }).Count == 0) _engine.Install(new[] { target }, false);
                Programs.Launch(target);
            }
            catch (Exception error) { Say(error.Message, "Bad"); }
        }

        private void OnHelp(object sender, RoutedEventArgs e) => Process.Start(Project.HomePage + "#readme");
        private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
