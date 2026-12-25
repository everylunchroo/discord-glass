using System;
using System.Windows;
using DiscordGlass.Core;
using DiscordGlass.UI;

namespace DiscordGlass
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Options options = Options.Parse(args);
                return options.Command == "" ? ShowWindow(options) : CommandLine.Run(options);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine("Error: " + e.Message);
                return 2;
            }
        }

        private static int ShowWindow(Options options)
        {
            var app = new Application();
            app.DispatcherUnhandledException += (_, e) =>
            {
                MessageBox.Show(e.Exception.Message, "Discord Glass", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };
            try { return app.Run(new MainWindow(folders => new Engine(new Places(options.Root), useTask: !options.NoTask, extraFolders: folders), options.Folders)); }
            catch (InvalidOperationException e)
            {
                MessageBox.Show(e.Message, "Discord Glass", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
