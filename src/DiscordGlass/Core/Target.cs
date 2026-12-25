using System.Collections.Generic;

namespace DiscordGlass.Core
{
    internal enum TargetKind { Stock, Vencord, BetterDiscord, Unsupported }

    internal enum TargetStatus { NotInstalled, Installed, NeedsRepair, Unsupported }

    /// <summary>One row in the program: a stock Discord, or one client mod that may serve several Discords.</summary>
    internal sealed class Target
    {
        public string Id = "";
        public string Title = "";
        public string Detail = "";
        public TargetKind Kind;
        public TargetStatus Status;
        public string Note = "";
        /// <summary>Stock: Discord's root folder. Mods: the mod's data folder.</summary>
        public string Folder = "";
        /// <summary>BetterDiscord keeps one theme list per channel.</summary>
        public string Channel = "";
        /// <summary>Folders whose running programs must be closed first.</summary>
        public List<string> ProcessFolders = new List<string>();
        public string LaunchFolder = "";
    }

    /// <summary>What was changed for one target, so it can be put back.</summary>
    public sealed class TargetRecord
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Folder { get; set; } = "";
        public string Channel { get; set; } = "";
        public string SettingsFile { get; set; } = "";
        public bool SettingsExisted { get; set; }
        public string SettingsBefore { get; set; } = "";
        public string SettingsAfter { get; set; } = "";
        public bool WasEnabledBefore { get; set; }
        public string ThemeBackup { get; set; } = "";
    }

    public sealed class State
    {
        public string ThemeVersion { get; set; } = "";
        public string PreviousVersion { get; set; } = "";
        /// <summary>A version the user went back from; only something newer replaces it.</summary>
        public string SkippedVersion { get; set; } = "";
        public bool AutoUpdate { get; set; } = true;
        public string LastCheck { get; set; } = "";
        public List<TargetRecord> Targets { get; set; } = new List<TargetRecord>();
    }
}
