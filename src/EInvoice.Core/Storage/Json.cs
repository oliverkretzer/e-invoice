using System.Text.Json;
using System.Text.Json.Serialization;

namespace EInvoice.Core;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException();
    public static T Clone<T>(T value) => Deserialize<T>(Serialize(value));
}
