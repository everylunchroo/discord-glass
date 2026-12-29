using System;
using System.Threading;
using Avalonia;
using DiscordGlass.Core;
using DiscordGlass.UI;

namespace DiscordGlass
{
    internal static class Program
    {
        private const int SecondLookMs = 30_000;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Options options = Options.Parse(args);
                if (options.Command == "") return ShowWindow(options);
                int code = CommandLine.Run(options);
                if (options.Command != "background" || options.Root != null) return code;
                // Discord's updater may still have been writing, and launchd does not promise to start this again for that.
                Thread.Sleep(SecondLookMs);
                return CommandLine.Run(options);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine("Error: " + e.Message);
                return 2;
            }
        }

        private static int ShowWindow(Options options)
        {
            try { return AppBuilder.Configure(() => new App(options)).UsePlatformDetect().StartWithClassicDesktopLifetime(Array.Empty<string>()); }
            catch (Exception e)
            {
                MacApp.Run("/usr/bin/osascript", "-e", "on run argv", "-e", "display alert \"Discord Glass\" message (item 1 of argv) as critical", "-e", "end run", e.Message);
                return 1;
            }
        }
    }
}
