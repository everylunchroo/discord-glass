using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DiscordGlass.Core
{
    /// <summary>
    /// Client mods already load theme files. This adds one file and switches it on, without touching Discord, the mod,
    /// or any other setting. Other themes stay as they are.
    /// </summary>
    internal static class ModTheme
    {
        private const string VencordKey = "enabledThemes";

        public static string ThemeFile(Target t) => Path.Combine(t.Folder, "themes", Project.ThemeFile);

        private static string SettingsFile(Target t) => t.Kind == TargetKind.BetterDiscord
            ? Path.Combine(t.Folder, "data", t.Channel, "themes.json")
            : Path.Combine(t.Folder, "settings", "settings.json");

        public static bool IsEnabled(Target t)
        {
            string file = SettingsFile(t);
            return File.Exists(file) && IsEnabled(t.Kind, File.ReadAllText(file));
        }

        private static bool IsEnabled(TargetKind kind, string settings) => kind == TargetKind.BetterDiscord
            ? Json.RawValue(settings, Project.Name) == "true"
            : Json.RawValue(settings, VencordKey) is { } list && Json.StringList(list).Contains(Project.ThemeFile);

        public static int OtherThemes(Target t)
        {
            string file = SettingsFile(t);
            if (!File.Exists(file)) return 0;
            string text = File.ReadAllText(file);
            if (t.Kind == TargetKind.BetterDiscord) return Json.ParseObject(text).Count(p => p.Key != Project.Name && p.Value is true);
            return Json.RawValue(text, VencordKey) is { } list ? Json.StringList(list).Count(n => n != Project.ThemeFile) : 0;
        }

        /// <summary>
        /// Notes how things are before they change. The record from the first install is kept, so a repair never overwrites
        /// the backup. BetterDiscord's channels share one theme folder: the neighbour already has the only true backup.
        /// </summary>
        public static TargetRecord Prepare(Target t, TargetRecord? earlier, TargetRecord? neighbour, string backupDir)
        {
            string settingsFile = SettingsFile(t);
            bool existed = File.Exists(settingsFile);
            string before = existed ? File.ReadAllText(settingsFile) : "";
            string after = Enable(t.Kind, existed ? before : "{}");
            if (earlier == null) return new TargetRecord { Id = t.Id, Kind = t.Kind.ToString(), Folder = t.Folder, Channel = t.Channel, SettingsFile = settingsFile, SettingsExisted = existed, SettingsBefore = before, SettingsAfter = after, WasEnabledBefore = existed && IsEnabled(t.Kind, before), ThemeBackup = neighbour != null ? neighbour.ThemeBackup : BackUp(ThemeFile(t), t.Id, backupDir) };

            // Settings the user changed since then must survive the uninstall: without SettingsAfter only our entry is taken out.
            bool unchanged = before == earlier.SettingsAfter || before == earlier.SettingsBefore;
            earlier.SettingsAfter = unchanged ? after : "";
            return earlier;
        }

        public static void Install(Target t, byte[] theme)
        {
            string settingsFile = SettingsFile(t), before = File.Exists(settingsFile) ? File.ReadAllText(settingsFile) : "";
            string after = Enable(t.Kind, before == "" ? "{}" : before);
            Files.WriteAtomic(ThemeFile(t), theme);
            if (after != before) Files.WriteAtomic(settingsFile, after);
        }

        public static void Uninstall(TargetRecord record, bool themeStillUsed)
        {
            string themeFile = Path.Combine(record.Folder, "themes", Project.ThemeFile);
            if (File.Exists(record.SettingsFile)) RestoreSettings(record);
            if (themeStillUsed) return;
            if (record.ThemeBackup != "" && File.Exists(record.ThemeBackup))
            {
                Files.WriteAtomic(themeFile, File.ReadAllBytes(record.ThemeBackup));
                File.Delete(record.ThemeBackup);
            }
            else if (File.Exists(themeFile)) File.Delete(themeFile);
        }

        /// <summary>Byte for byte when nothing else changed since; otherwise only our own entry goes.</summary>
        private static void RestoreSettings(TargetRecord record)
        {
            string now = File.ReadAllText(record.SettingsFile);
            if (now == record.SettingsAfter)
            {
                if (!record.SettingsExisted) File.Delete(record.SettingsFile);
                else if (now != record.SettingsBefore) Files.WriteAtomic(record.SettingsFile, record.SettingsBefore);
                return;
            }
            if (record.WasEnabledBefore) return;
            string cleaned = Disable(record.Kind, now);
            if (cleaned != now) Files.WriteAtomic(record.SettingsFile, cleaned);
        }

        private static string Enable(TargetKind kind, string settings)
        {
            if (IsEnabled(kind, settings)) return settings;
            if (kind == TargetKind.BetterDiscord) return Json.SetRawValue(settings, Project.Name, "true");
            List<string> list = Json.RawValue(settings, VencordKey) is { } raw ? Json.StringList(raw) : new List<string>();
            return Json.SetRawValue(settings, VencordKey, Json.Write(list.Concat(new[] { Project.ThemeFile })));
        }

        private static string Disable(string kind, string settings)
        {
            if (kind == nameof(TargetKind.BetterDiscord)) return Json.RemoveKey(settings, Project.Name);
            if (Json.RawValue(settings, VencordKey) is not { } raw) return settings;
            List<string> list = Json.StringList(raw);
            return list.Contains(Project.ThemeFile) ? Json.SetRawValue(settings, VencordKey, Json.Write(list.Where(n => n != Project.ThemeFile))) : settings;
        }

        private static string BackUp(string themeFile, string id, string backupDir)
        {
            if (!File.Exists(themeFile)) return "";
            string backup = Path.Combine(backupDir, id + "-" + Project.ThemeFile);
            Directory.CreateDirectory(backupDir);
            File.Copy(themeFile, backup, overwrite: true);
            return backup;
        }
    }
}
