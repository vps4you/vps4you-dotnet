using System.Buffers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vps4You.Sdk;

internal static class Redactor
{
    private const int MaxDepth = 16;
    private static readonly Regex TokenPattern = new(@"v4y_live_[0-9a-fA-F]{48}", RegexOptions.Compiled);

    public static string RedactString(string? value, string? apiKey = null)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? string.Empty;
        }

        string result = value;
        if (!string.IsNullOrEmpty(apiKey))
        {
            result = result.Replace(apiKey, "[REDACTED]", StringComparison.Ordinal);
        }

        return TokenPattern.Replace(result, "[REDACTED]");
    }

    public static JsonElement RedactElement(JsonElement element, string? apiKey = null)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteRedacted(writer, element, apiKey, 0);
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private static void WriteRedacted(Utf8JsonWriter writer, JsonElement element, string? apiKey, int depth)
    {
        if (depth > MaxDepth)
        {
            writer.WriteStringValue("[TRUNCATED]");
            return;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty prop in element.EnumerateObject())
                {
                    writer.WritePropertyName(RedactString(prop.Name, apiKey));
                    WriteRedacted(writer, prop.Value, apiKey, depth + 1);
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in element.EnumerateArray())
                {
                    WriteRedacted(writer, item, apiKey, depth + 1);
                }
                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(RedactString(element.GetString(), apiKey));
                break;

            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText(), skipInputValidation: true);
                break;

            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;

            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
            default:
                writer.WriteNullValue();
                break;
        }
    }
}
