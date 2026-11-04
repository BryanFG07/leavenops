using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeavenOps.Api.Shared.Http;

// Money, costs and quantities travel as strings so JavaScript never rounds them.
// Reading accepts "12.50" and 12.5. Only "." is a decimal separator: "2,5" is rejected,
// never read as 25. Trailing zeros are dropped on write.
public class DecimalStringConverter : JsonConverter<decimal>
{
    private const NumberStyles Styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign
        | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number) return reader.GetDecimal();

        if (reader.TokenType == JsonTokenType.String && TryParse(reader.GetString(), out var value)) return value;

        throw new JsonException("Expected a decimal number.");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue((value / 1.000000000000000000000000000000000m).ToString(CultureInfo.InvariantCulture));

    public static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(text, Styles, CultureInfo.InvariantCulture, out value);
}

// Forms send "" for an empty optional field; it means "no value", so the endpoint can answer
// with a field error ("required") instead of a deserialization failure.
public class NullableDecimalStringConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.Number) return reader.GetDecimal();
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (DecimalStringConverter.TryParse(text, out var value)) return value;
        }
        throw new JsonException("Expected a decimal number.");
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else new DecimalStringConverter().Write(writer, value.Value, options);
    }
}

public class EmptyStringAsNullConverter<T> : JsonConverter<T?> where T : struct
{
    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String && string.IsNullOrWhiteSpace(reader.GetString())) return null;
        return JsonSerializer.Deserialize<T>(ref reader, options);
    }

    public override void Write(Utf8JsonWriter writer, T? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else JsonSerializer.Serialize(writer, value.Value, options);
    }
}
