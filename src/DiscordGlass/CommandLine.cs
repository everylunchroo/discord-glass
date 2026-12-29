using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using DiscordGlass.Core;

namespace DiscordGlass
{
    internal sealed class Options
    {
        private static readonly string[] Commands = { "list", "install", "repair", "uninstall", "update", "back", "auto-update", "launch", "background", "help" };

        public string Command = "";
        public string Value = "";
        public string? Root;
        public bool Close, Json, NoTask;
        public List<string> Targets = new List<string>();
        public List<string> Folders = new List<string>();

        public static Options Parse(string[] args)
        {
            var options = new Options();
            var rest = new Queue<string>(args);
            string Next(string name) => rest.Count > 0 ? rest.Dequeue() : throw new ArgumentException(name + " needs a value.");
            while (rest.Count > 0)
            {
                string arg = rest.Dequeue();
                switch (arg)
                {
                    case "--root": options.Root = Next(arg); break;
                    case "--target": options.Targets.Add(Next(arg)); break;
                    case "--folder": options.Folders.Add(Next(arg)); break;
                    case "--close": options.Close = true; break;
                    case "--json": options.Json = true; break;
                    case "--no-task": options.NoTask = true; break;
                    case "--help": case "-h": case "/?": options.Command = "help"; break;
                    default:
                        if (options.Command == "" && Commands.Contains(arg)) options.Command = arg;
                        else if (options.Command is "auto-update" or "launch" && options.Value == "") options.Value = arg;
                        else throw new ArgumentException("Unknown option: " + arg);
                        break;
                }
            }
            return options;
        }
    }

    internal static class CommandLine
    {
#if NETFRAMEWORK
        private const string ProgramFile = "DiscordGlass.exe";
#else
        private const string ProgramFile = "DiscordGlass";
#endif
        private const string Help = @"Discord Glass

  DiscordGlass.exe                       open the window
  DiscordGlass.exe list [--json]         show every Discord and its state
  DiscordGlass.exe install               add the theme to every supported Discord
  DiscordGlass.exe repair                put it back where a Discord update removed it
  DiscordGlass.exe uninstall             remove it everywhere and restore Discord
  DiscordGlass.exe update                get a newer theme now
  DiscordGlass.exe back                  go back to the previous theme version
  DiscordGlass.exe auto-update on|off    switch automatic theme updates
  DiscordGlass.exe launch <id>           start a Discord, repaired first if needed

  --target <id>    only this Discord or mod (repeatable, ids come from list)
  --folder <path>  also look in this Discord folder
  --close          close Discord first if it is running
  --no-task        do not create the update task";

        public static int Run(Options options)
        {
#if NETFRAMEWORK
            AttachConsole(-1);
#endif
            try
            {
                var engine = new Engine(new Places(options.Root), useTask: !options.NoTask, extraFolders: options.Folders);
                return Execute(engine, options);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("Error: " + e.Message);
                return 1;
            }
        }

        private static int Execute(Engine engine, Options o)
        {
            switch (o.Command)
            {
                case "help": Console.WriteLine(Help.Replace("DiscordGlass.exe", ProgramFile)); return 0;
                case "list": return List(engine, o.Json);
                case "install": return Report(engine.Install(Pick(engine, o, t => t.Kind != TargetKind.Unsupported), o.Close));
                case "repair": return Report(engine.Install(Pick(engine, o, t => t.Status == TargetStatus.NeedsRepair), o.Close), "Nothing needs repair.");
                case "uninstall": return Report(o.Targets.Count == 0 ? engine.UninstallAll(o.Close) : engine.Uninstall(Pick(engine, o, _ => true), o.Close));
                case "update": Console.WriteLine(engine.Update() is { } version ? "Updated to " + version : "Already up to date (" + engine.State.ThemeVersion + ")"); return 0;
                case "back": Console.WriteLine("Now using " + engine.GoBack()); return 0;
                case "auto-update": return AutoUpdate(engine, o.Value);
                case "launch": return Launch(engine, o);
                case "background": engine.Background(); return 0;
                default: throw new ArgumentException("Unknown command. Try --help.");
            }
        }

        private static int AutoUpdate(Engine engine, string value)
        {
            if (value is not ("on" or "off")) throw new ArgumentException("Use: auto-update on, or: auto-update off");
            engine.SetAutoUpdate(value == "on");
            Console.WriteLine("Automatic updates are " + value);
            return 0;
        }

        private static int Launch(Engine engine, Options o)
        {
            Target target = engine.Scan().FirstOrDefault(t => t.Id == o.Value) ?? throw new ArgumentException("No Discord with the id " + o.Value + ". See: list");
            if (target.Status == TargetStatus.NeedsRepair && engine.Running(new[] { target }).Count == 0) Report(engine.Install(new[] { target }, false));
            Programs.Launch(target);
            return 0;
        }

        private static List<Target> Pick(Engine engine, Options o, Func<Target, bool> byDefault)
        {
            List<Target> all = engine.Scan();
            string? unknown = o.Targets.FirstOrDefault(id => all.All(t => t.Id != id));
            if (unknown != null) throw new ArgumentException("No Discord with the id " + unknown + ". See: list");
            return o.Targets.Count > 0 ? all.Where(t => o.Targets.Contains(t.Id)).ToList() : all.Where(byDefault).ToList();
        }

        private static int List(Engine engine, bool json)
        {
            List<Target> all = engine.Scan();
            if (json)
            {
                Console.WriteLine(Json.Write(new { theme = engine.State.ThemeVersion, previous = engine.State.PreviousVersion, autoUpdate = engine.State.AutoUpdate, targets = all.Select(t => new { id = t.Id, title = t.Title, detail = t.Detail, kind = t.Kind.ToString(), status = t.Status.ToString(), note = t.Note }) }));
                return 0;
            }
            if (all.Count == 0) Console.WriteLine("No Discord found.");
            foreach (Target t in all) Console.WriteLine($"{t.Id,-24} {t.Status,-13} {t.Title} ({t.Detail}) {t.Note}");
            return 0;
        }

        private static int Report(List<Outcome> results, string none = "Nothing to do.")
        {
            if (results.Count == 0) Console.WriteLine(none);
            foreach (Outcome r in results) Console.WriteLine($"{(r.Ok ? "ok    " : "failed")} {r.Title}: {r.Message}");
            return results.All(r => r.Ok) ? 0 : 1;
        }

#if NETFRAMEWORK
        [DllImport("kernel32.dll")] private static extern bool AttachConsole(int processId);
#endif
    }
}
