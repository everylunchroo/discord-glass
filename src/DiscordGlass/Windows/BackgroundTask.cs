using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>A Windows scheduled task for this user only. It runs a few seconds, four times a day, without a window.</summary>
    internal sealed class BackgroundTask
    {
        private readonly Places _places;
        public BackgroundTask(Places places) { _places = places; }

        private string Name => "Discord Glass Update" + (_places.TestRoot == null ? "" : " (test " + Math.Abs(_places.TestRoot.ToLowerInvariant().GetHashCode()) + ")");

        public bool Exists => Run("/Query /TN \"" + Name + "\"") == 0;

        public void Create()
        {
            string file = Path.Combine(_places.Home, "task.xml");
            File.WriteAllText(file, Xml(), Encoding.Unicode);
            try { if (Run($"/Create /F /TN \"{Name}\" /XML \"{file}\"") != 0) throw new InvalidOperationException("Windows did not accept the update task."); }
            finally { File.Delete(file); }
        }

        public void Remove() { if (Exists) Run("/Delete /F /TN \"" + Name + "\""); }

        private string Xml()
        {
            string user = SecurityElement.Escape(WindowsIdentity.GetCurrent().User!.Value)!;
            string arguments = SecurityElement.Escape("background" + (_places.TestRoot == null ? "" : $" --root \"{_places.TestRoot}\""))!;
            string start = DateTime.Now.AddMinutes(30).ToString("yyyy-MM-dd'T'HH:mm:ss");
            return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Keeps the Discord Glass theme up to date. Turn it off in Discord Glass.</Description></RegistrationInfo>
  <Triggers><CalendarTrigger><Repetition><Interval>PT6H</Interval><Duration>P1D</Duration></Repetition><StartBoundary>{start}</StartBoundary><ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><StartWhenAvailable>true</StartWhenAvailable><ExecutionTimeLimit>PT5M</ExecutionTimeLimit></Settings>
  <Actions Context=""Author""><Exec><Command>{SecurityElement.Escape(_places.InstalledExe)}</Command><Arguments>{arguments}</Arguments></Exec></Actions>
</Task>";
        }

        private static int Run(string arguments)
        {
            string schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            using Process process = Process.Start(new ProcessStartInfo(schtasks, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            process.StandardOutput.ReadToEndAsync();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode;
        }
    }
}
