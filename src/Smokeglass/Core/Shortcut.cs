using System;
using System.IO;

namespace Smokeglass.Core
{
    internal static class Shortcut
    {
        public static void Create(string file, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(file);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.Description = "Smokeglass theme for Discord";
            link.Save();
        }
    }
}
