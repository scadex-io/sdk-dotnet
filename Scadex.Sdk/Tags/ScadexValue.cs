using System.Text.Json;

namespace Scadex.Sdk.Tags;

public enum ScadexValueKind
{
    Null,
    Boolean,
    Int64,
    UInt64,
    Double,
    String,
    Bytes,
    Json,
}

public sealed record ScadexValue
{
    private ScadexValue(ScadexValueKind kind, object? value)
    {
        Kind = kind;
        Value = value;
    }

    public ScadexValueKind Kind { get; }
    public object? Value { get; }

    public static ScadexValue Null() => new(ScadexValueKind.Null, null);
    public static ScadexValue From(bool value) => new(ScadexValueKind.Boolean, value);
    public static ScadexValue From(long value) => new(ScadexValueKind.Int64, value);
    public static ScadexValue From(ulong value) => new(ScadexValueKind.UInt64, value);
    public static ScadexValue From(double value) => new(ScadexValueKind.Double, value);
    public static ScadexValue From(string value) => new(ScadexValueKind.String, value);
    public static ScadexValue From(byte[] value) => new(ScadexValueKind.Bytes, value.ToArray());
    public static ScadexValue FromJson(string value)
    {
        using var _ = JsonDocument.Parse(value);
        return new(ScadexValueKind.Json, value);
    }

    public static ScadexValue FromJsonElement(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => Null(),
        JsonValueKind.True => From(true),
        JsonValueKind.False => From(false),
        JsonValueKind.String => From(value.GetString() ?? string.Empty),
        JsonValueKind.Number when value.TryGetInt64(out var signed) => From(signed),
        JsonValueKind.Number when value.TryGetUInt64(out var unsigned) => From(unsigned),
        JsonValueKind.Number => From(value.GetDouble()),
        _ => FromJson(value.GetRawText()),
    };
}
