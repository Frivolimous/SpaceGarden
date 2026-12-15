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
        Converters =
        {
            new NodeKindConverter(),
            // (The Chieftain became the Elite, Jeremy, Dec 10: its skill nodes were bought, inert, since 7d.)
            new Legacy<Skill>(new() { ["Chieftain"] = Skill.Elite, ["ChiefSpeed"] = Skill.EliteSpeed,
                ["ChiefHealth"] = Skill.EliteHealth, ["ExtraChief"] = Skill.ExtraElite }),
            new Legacy<CrawlerKind>(new() { ["Chieftain"] = CrawlerKind.Elite }),
            // (The seedling became the Bloomling, Jeremy, Dec 15: its checklist items too.)
            new Legacy<ChecklistItem>(new() { ["Seedlings"] = ChecklistItem.Bloomlings, ["Seedling"] = ChecklistItem.Bloomling }),
            new JsonStringEnumConverter(),
        },
    };

    // An enum by name, as JsonStringEnumConverter writes it, reading names from before a rename too.
    sealed class Legacy<T>(Dictionary<string, T> old) : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number) return (T)Enum.ToObject(typeof(T), reader.GetInt32());
            string name = reader.GetString()!;
            return old.TryGetValue(name, out var value) ? value
                : Enum.TryParse<T>(name, ignoreCase: true, out value) && Enum.IsDefined(value) ? value
                : throw new JsonException($"Unknown {typeof(T).Name} \"{name}\"");
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());

        // (Also as a dictionary key: Tracking.CrawlersFound, step 7f.)
        public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            Read(ref reader, type, options);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WritePropertyName(value.ToString());
    }

    // Kind names a save may hold from before a rename (step 7a, Dec 4): the grove's berry became Watts, and wood became
    // the Berries. Read before the current names, so an old "Berry" is Watts, not the new Berries (which save as
    // "Berries").
    static readonly Dictionary<string, NodeKind> LegacyKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Berry"] = NodeKind.Watts,
        ["Wood"] = NodeKind.Berries,
        ["LumberGrove"] = NodeKind.Orchard, // (renamed Dec 10, the 7g design)
        ["Seedling"] = NodeKind.Bloomling, // (renamed Dec 15, freeing "seedling" for the prestige plant)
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
