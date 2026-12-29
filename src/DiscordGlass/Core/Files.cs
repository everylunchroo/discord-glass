using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DiscordGlass.Core
{
    internal static class Files
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
#if NETFRAMEWORK
        private const int ReplaceExisting = 1, WriteThrough = 8;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool MoveFileEx(string from, string to, int flags);
#endif

        /// <summary>Writes next to the target, waits for the disk and swaps, so a crash or power cut never leaves a half-written file.</summary>
        public static void WriteAtomic(string file, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string temp = file + ".discord-glass-new";
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }
                // One rename. File.Replace takes two steps and can lose the old file when the second one fails.
#if NETFRAMEWORK
                if (!MoveFileEx(temp, file, ReplaceExisting | WriteThrough)) throw new IOException(file + ": " + new Win32Exception().Message);
#else
                File.Move(temp, file, overwrite: true);
#endif
            }
            finally { File.Delete(temp); }
        }

        public static void WriteAtomic(string file, string text) => WriteAtomic(file, Utf8.GetBytes(text));

        public static string Sha256(byte[] bytes)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        public static void DeleteIfEmpty(string dir)
        {
            if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
        }
    }

    internal sealed class Log
    {
        private const long MaxBytes = 512 * 1024;
        private readonly string _file;
        public Log(string file) { _file = file; }

        public void Write(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                if (File.Exists(_file) && new FileInfo(_file).Length > MaxBytes) File.Delete(_file);
                File.AppendAllText(_file, $"{DateTime.UtcNow:s}Z {message}{Environment.NewLine}");
            }
            catch (IOException) { /* the log must not break an install */ }
            catch (UnauthorizedAccessException) { /* same */ }
        }
    }
}
