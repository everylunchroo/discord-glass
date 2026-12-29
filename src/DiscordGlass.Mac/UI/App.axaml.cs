using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DiscordGlass.Core;

namespace DiscordGlass.UI
{
    internal sealed partial class App : Application
    {
        private readonly Options _options;

        /// <summary>For the XAML loader.</summary>
        public App() : this(new Options()) { }
        public App(Options options) { _options = options; }

        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var window = new MainWindow(folders => new Engine(new Places(_options.Root), useTask: !_options.NoTask, extraFolders: folders), _options.Folders);
                Dispatcher.UIThread.UnhandledException += (_, e) => { window.Say(e.Exception.Message, "Bad"); e.Handled = true; };
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
                desktop.MainWindow = window;
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
