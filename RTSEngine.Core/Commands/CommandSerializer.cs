using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RTSEngine.Core.Commands;

/// <summary>
/// JSON wire contract for commands (envelope form: {"type":..., "payload":...}).
/// The type tag is a closed, versioned vocabulary - adding a command means
/// adding a tag here and a round-trip test. The envelope's version field is
/// intentionally deferred until the wire format is frozen.
/// </summary>
public static class CommandSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(ICommand command)
    {
        if (command is null) // NOT ThrowIfNull - .NET 6+, absent on netstandard2.1
            throw new ArgumentNullException(nameof(command));

        var payload = JsonSerializer.SerializeToElement(
            command, command.GetType(), Options);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("type", TypeTag(command));
            writer.WritePropertyName("payload");
            payload.WriteTo(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static ICommand Deserialize(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (!root.TryGetProperty("type", out var typeProperty))
            throw new JsonException("Command envelope is missing 'type'.");

        var typeTag = typeProperty.GetString()
            ?? throw new JsonException("Command 'type' is null.");

        var targetType = FromTag(typeTag);

        if (!root.TryGetProperty("payload", out var payload))
            throw new JsonException("Command envelope is missing 'payload'.");

        return (ICommand)JsonSerializer.Deserialize(
            payload.GetRawText(), targetType, Options)!;
    }

    private static string TypeTag(ICommand command) => command switch
    {
        MoveCommand      => "move",
        AttackCommand    => "attack",
        GatherCommand    => "gather",
        BuildCommand     => "build",
        StopCommand      => "stop",
        ProductionCommand => "production",
        _ => throw new JsonException(
            $"Unknown command type '{command.GetType().Name}'.")
    };

    // Closed registry: tag -> CLR type. Returns the Type instead of a dummy
    // instance because the 6 commands use `required` members (a throwaway
    // `new MoveCommand()` would not compile).
    private static Type FromTag(string tag) => tag switch
    {
        "move"       => typeof(MoveCommand),
        "attack"     => typeof(AttackCommand),
        "gather"     => typeof(GatherCommand),
        "build"      => typeof(BuildCommand),
        "stop"       => typeof(StopCommand),
        "production" => typeof(ProductionCommand),
        _ => throw new JsonException($"Unknown command tag '{tag}'.")
    };
}
