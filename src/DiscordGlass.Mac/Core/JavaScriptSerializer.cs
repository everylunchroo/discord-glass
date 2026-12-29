using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace System.Web.Script.Serialization
{
    /// <summary>The part of .NET Framework's serializer that the shared Json class uses, with the same shapes: int, object[], dictionary.</summary>
    internal sealed class JavaScriptSerializer
    {
        public int MaxJsonLength { get; set; }
        public int RecursionLimit { get; set; }
        private JsonSerializerOptions Options => new JsonSerializerOptions { MaxDepth = RecursionLimit, PropertyNameCaseInsensitive = true };

        public object? DeserializeObject(string text) => Plain(Deserialize<JsonElement>(text));

        public T Deserialize<T>(string text)
        {
            if (text.Length > MaxJsonLength) throw new ArgumentException("The JSON text is too long.");
            try { return JsonSerializer.Deserialize<T>(text, Options)!; }
            catch (JsonException e) { throw new ArgumentException("The JSON text is not valid. " + e.Message, e); }
        }

        public string Serialize(object value) => JsonSerializer.Serialize(value, Options);

        private static object? Plain(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Object => Members(value),
            JsonValueKind.Array => value.EnumerateArray().Select(Plain).ToArray(),
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => value.TryGetInt32(out int small) ? small : value.TryGetInt64(out long large) ? (object)large : value.GetDouble(),
            _ => null,
        };

        private static Dictionary<string, object?> Members(JsonElement value)
        {
            var members = new Dictionary<string, object?>();
            foreach (JsonProperty member in value.EnumerateObject()) members[member.Name] = Plain(member.Value);
            return members;
        }
    }
}
