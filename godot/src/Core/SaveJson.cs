using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceGarden.Core;

// The save's JSON options (the widget's SaveFile writes with these; tests round-trip with them): enums by name, and part
// kinds read through LegacyKinds, so a save from before a rename still loads.
public static class SaveJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        Converters = { new NodeKindConverter(), new JsonStringEnumConverter() },
    };

    // Kind names a save may hold from before a rename (step 7a, Dec 4): the grove's berry became Watts, and wood became
    // the Berries. Read before the current names, so an old "Berry" is Watts, not the new Berries (which save as
    // "Berries").
    static readonly Dictionary<string, NodeKind> LegacyKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Berry"] = NodeKind.Watts,
        ["Wood"] = NodeKind.Berries,
    };

    public static NodeKind ParseKind(string name) =>
        LegacyKinds.TryGetValue(name, out var kind) ? kind
        : Enum.TryParse<NodeKind>(name, ignoreCase: true, out kind) && Enum.IsDefined(kind) ? kind
        : throw new JsonException($"Unknown part kind \"{name}\"");

    // A NodeKind by name, as JsonStringEnumConverter writes it, read through LegacyKinds (also as a dictionary key).
    sealed class NodeKindConverter : JsonConverter<NodeKind>
    {
        public override NodeKind Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Number ? (NodeKind)reader.GetInt32() : ParseKind(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, NodeKind value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());

        public override NodeKind ReadAsPropertyName(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            ParseKind(reader.GetString()!);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, NodeKind value, JsonSerializerOptions options) =>
            writer.WritePropertyName(value.ToString());
    }
}
