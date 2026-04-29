using System.Text.Json;

namespace Squads.Core.Contracts.Json;

public static class JsonElementReader
{
    public static JsonElement? FindObject(JsonElement? element, string name)
    {
        return element is null ? null : FindObject(element.Value, name);
    }

    public static JsonElement? FindObject(JsonElement element, string name)
    {
        return TryGetProperty(element, name, out var value) && value.ValueKind == JsonValueKind.Object
            ? value
            : null;
    }

    public static string? FindString(JsonElement? element, string name)
    {
        return element is null ? null : FindString(element.Value, name);
    }

    public static string? FindString(JsonElement element, string name)
    {
        if (!TryGetProperty(element, name, out var value))
        {
            return null;
        }

        return ToStringValue(value);
    }

    public static DateTimeOffset? FindDateTimeOffset(JsonElement element, string name)
    {
        var raw = FindString(element, name);
        return DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
    }

    public static string? FirstString(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    public static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(name))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    public static string? ToStringValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}
