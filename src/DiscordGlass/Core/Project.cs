using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace DiscordGlass.Core
{
    /// <summary>Facts from project.json, built into the exe.</summary>
    internal static class Project
    {
        private static readonly IDictionary<string, object> Data = Json.ParseObject(ResourceText("project.json"));
        private static readonly IDictionary<string, object> Base = (IDictionary<string, object>)Data["base"];

        public static string Name => (string)Data["name"];
        public static string Version => (string)Data["version"];
        public static string Repo => (string)Data["repo"];
        public static string ThemeFile => (string)Data["themeFile"];
        public static string BaseRepo => (string)Base["repo"];
        public static string HomePage => "https://github.com/" + Repo;
        public static string Manifest => (string)Data["manifest"];
        public static string LatestManifest => HomePage + "/releases/latest/download/" + Manifest;
        public static string ReleaseFile(string version, string file) => $"{HomePage}/releases/download/v{version}/{file}";

        public static byte[] Resource(string name)
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException("Missing resource " + name);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }

        public static string ResourceText(string name) => Encoding.UTF8.GetString(Resource(name));
    }
}
