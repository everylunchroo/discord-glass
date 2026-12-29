using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>Read-only checks on Discord's own files that decide whether a loader is safe.</summary>
    internal static class DiscordBuild
    {
        private const string FuseSentinel = "dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX";
        private const int FuseAsarIntegrity = 4, FuseOnlyAsar = 5;
        private const int FirstElectronWithFuses = 12;

        /// <summary>Null when the file is a complete asar that starts Discord, otherwise the reason it is not.</summary>
        public static string? AsarProblem(string file)
        {
            try
            {
                using FileStream stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new BinaryReader(stream);
                if (stream.Length < 16) return "app.asar is empty";
                reader.ReadUInt32();
                long filesStart = 8L + reader.ReadUInt32();
                reader.ReadUInt32();
                uint headerLength = reader.ReadUInt32();
                if (headerLength > stream.Length) return "app.asar is damaged";
                var root = Json.ParseObject(Encoding.UTF8.GetString(reader.ReadBytes((int)headerLength)));
                if (EndOf(root, filesStart) > stream.Length) return "Discord has not finished updating";

                var files = (IDictionary<string, object>)root["files"];
                if (!files.TryGetValue("package.json", out object? entry)) return "app.asar has no package.json";
                var package = (IDictionary<string, object>)entry;
                stream.Position = filesStart + long.Parse((string)package["offset"]);
                var data = Json.ParseObject(Encoding.UTF8.GetString(reader.ReadBytes((int)package["size"])));
                return data.TryGetValue("name", out object? name) && (string)name == "discord" && data.ContainsKey("main") ? null : "app.asar is not Discord";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidCastException or KeyNotFoundException or InvalidOperationException)
            {
                return "app.asar cannot be read (" + e.Message + ")";
            }
        }

        private static long EndOf(IDictionary<string, object> node, long filesStart)
        {
            long end = 0;
            foreach (var item in ((IDictionary<string, object>)node["files"]).Values.Cast<IDictionary<string, object>>())
            {
                if (item.ContainsKey("files")) end = Math.Max(end, EndOf(item, filesStart));
                else if (item.TryGetValue("offset", out object? offset)) end = Math.Max(end, filesStart + long.Parse((string)offset) + Convert.ToInt64(item["size"]));
            }
            return end;
        }

        /// <summary>
        /// Null when this Discord.exe starts with a loader folder. Electron records in the exe whether it checks or
        /// insists on app.asar; a build that does, or one that answers in an unknown way, is refused.
        /// </summary>
        public static string? LoaderProblem(string exe)
        {
            const string refuse = "This Discord version blocks theme loaders";
            byte[] sentinel = Encoding.ASCII.GetBytes(FuseSentinel);
            byte[]? found = ReadAfter(exe, sentinel, 16);
            if (found == null) return ElectronMajor(exe) is > 0 and < FirstElectronWithFuses ? null : "This Discord version is not known";
            if (found[0] != 1 || found[1] <= FuseOnlyAsar) return "This Discord version is not known";
            return found[2 + FuseAsarIntegrity] == '1' || found[2 + FuseOnlyAsar] == '1' ? refuse : null;
        }

        private static int ElectronMajor(string exe)
        {
            byte[]? digits = ReadAfter(exe, Encoding.ASCII.GetBytes("Electron/"), 3, after => after[0] >= '1' && after[0] <= '9');
            return digits == null ? 0 : int.Parse(new string(digits.TakeWhile(b => b >= '0' && b <= '9').Select(b => (char)b).ToArray()));
        }

        private static byte[]? ReadAfter(string file, byte[] needle, int count, Func<byte[], bool>? accept = null)
        {
            using FileStream stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[4 * 1024 * 1024];
            int overlap = needle.Length + count, kept = 0;
            while (true)
            {
                int read = stream.Read(buffer, kept, buffer.Length - kept);
                int length = kept + read;
                for (int at = Array.IndexOf(buffer, needle[0], 0, length); at >= 0 && at + overlap <= length; at = Array.IndexOf(buffer, needle[0], at + 1, length - at - 1))
                {
                    if (!Matches(buffer, at, needle)) continue;
                    byte[] after = buffer.Skip(at + needle.Length).Take(count).ToArray();
                    if (accept == null || accept(after)) return after;
                }
                if (read == 0) return null;
                kept = Math.Min(overlap, length);
                Buffer.BlockCopy(buffer, length - kept, buffer, 0, kept);
            }
        }

        private static bool Matches(byte[] buffer, int at, byte[] needle)
        {
            for (int i = 1; i < needle.Length; i++) if (buffer[at + i] != needle[i]) return false;
            return true;
        }
    }
}
