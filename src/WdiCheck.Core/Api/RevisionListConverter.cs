using System.Text.Json;
using System.Text.Json.Serialization;

namespace WdiCheck.Core.Api;

/// <summary>
/// Reads a board's <c>revisions</c> and <c>revision</c>: a list of the revisions the listing covers (<c>["1.0", "1.1"]</c>), a single
/// string, or null. Any other shape reads as null rather than failing the whole file, so a change to this one
/// field can't stop the catalogue loading.
/// </summary>
public sealed class RevisionListConverter : JsonConverter<string[]?>
{
    public override string[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString() is { Length: > 0 } one ? new[] { one } : null;
            case JsonTokenType.StartArray:
                var list = new List<string>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType == JsonTokenType.String)
                    {
                        if (reader.GetString() is { Length: > 0 } s)
                            list.Add(s);
                    }
                    else
                    {
                        reader.Skip();
                    }
                }
                return list.Count > 0 ? list.ToArray() : null;
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string[]? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        writer.WriteStartArray();
        foreach (var s in value)
            writer.WriteStringValue(s);
        writer.WriteEndArray();
    }
}
