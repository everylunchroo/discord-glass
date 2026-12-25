using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace DiscordGlass.Core
{
    /// <summary>JSON reading, and edits that touch one value and leave every other byte of a settings file alone.</summary>
    internal static class Json
    {
        private static JavaScriptSerializer Serializer => new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 256 };

        public static IDictionary<string, object> ParseObject(string text) =>
            Serializer.DeserializeObject(text.TrimStart('\uFEFF')) as IDictionary<string, object> ?? throw new FormatException("Expected a JSON object.");

        public static T Read<T>(string text) => Serializer.Deserialize<T>(text);
        public static string Write(object value) => Serializer.Serialize(value);

        public static List<string> StringList(string arrayText) =>
            (Serializer.DeserializeObject(arrayText) as object[] ?? throw new FormatException("Expected a JSON array.")).OfType<string>().ToList();

        /// <summary>The raw text of a top-level value, or null when the key is missing.</summary>
        public static string? RawValue(string text, string key)
        {
            ParseObject(text); // the scan below expects valid JSON
            return Find(text, key) is { } span ? text.Substring(span.Start, span.Length) : null;
        }

        /// <summary>Replaces a top-level value, or adds the key as the first one.</summary>
        public static string SetRawValue(string text, string key, string rawValue)
        {
            ParseObject(text); // never edit a file that is not valid JSON
            if (Find(text, key) is { } span) return text.Substring(0, span.Start) + rawValue + text.Substring(span.Start + span.Length);
            int open = text.IndexOf('{') + 1;
            bool empty = text[SkipSpace(text, open)] == '}';
            return text.Substring(0, open) + "\n    " + Write(key) + ": " + rawValue + (empty ? "\n" : ",") + text.Substring(open);
        }

        /// <summary>Removes a top-level key together with one comma.</summary>
        public static string RemoveKey(string text, string key)
        {
            if (Find(text, key) is not { } span) return text;
            int start = span.KeyStart, end = SkipSpace(text, span.Start + span.Length);
            if (text[end] == ',') end++;
            else
            {
                int before = start - 1;
                while (char.IsWhiteSpace(text[before])) before--;
                if (text[before] == ',') start = before;
            }
            while (start > 0 && char.IsWhiteSpace(text[start - 1]) && text[end] != '}') start--;
            return text.Substring(0, start) + text.Substring(end);
        }

        private readonly struct Span
        {
            public Span(int keyStart, int start, int length) { KeyStart = keyStart; Start = start; Length = length; }
            public int KeyStart { get; }
            public int Start { get; }
            public int Length { get; }
        }

        private static Span? Find(string text, string key)
        {
            int i = SkipSpace(text, text.IndexOf('{') + 1);
            while (i < text.Length && text[i] == '"')
            {
                int keyStart = i, keyEnd = EndOfString(text, i);
                string name = Serializer.Deserialize<string>(text.Substring(keyStart, keyEnd - keyStart));
                int start = SkipSpace(text, SkipSpace(text, keyEnd) + 1);
                int end = EndOfValue(text, start);
                if (name == key) return new Span(keyStart, start, end - start);
                i = SkipSpace(text, end);
                if (i < text.Length && text[i] == ',') i = SkipSpace(text, i + 1);
            }
            return null;
        }

        private static int SkipSpace(string text, int i)
        {
            while (i < text.Length && (char.IsWhiteSpace(text[i]) || text[i] == '\uFEFF')) i++;
            return i;
        }

        private static int EndOfString(string text, int i)
        {
            for (i++; text[i] != '"'; i++) if (text[i] == '\\') i++;
            return i + 1;
        }

        private static int EndOfValue(string text, int i)
        {
            if (text[i] == '"') return EndOfString(text, i);
            if (text[i] != '{' && text[i] != '[')
            {
                while (i < text.Length && ",]} \t\r\n".IndexOf(text[i]) < 0) i++;
                return i;
            }
            int depth = 0;
            do
            {
                if (text[i] == '"') { i = EndOfString(text, i); continue; }
                if (text[i] == '{' || text[i] == '[') depth++;
                if (text[i] == '}' || text[i] == ']') depth--;
                i++;
            } while (depth > 0);
            return i;
        }
    }
}
