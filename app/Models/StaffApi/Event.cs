using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Amichiamoci.App.Models;

public sealed record ScheduledEvent(
    int Id,
    string Name,
    string Place,
    [property: JsonPropertyName("starts_at"), JsonConverter(typeof(StaffApiDateTimeConverter))] DateTime StartsAt,
    string? Description,
    int Registration,
    [property: JsonPropertyName("registration_label")] string? RegistrationLabel,
    [property: JsonPropertyName("show_food_needs")] int ShowFoodNeeds
)
{
    public bool AcceptsRegistrations => Registration == 1;
    public bool AsksFoodNeeds => ShowFoodNeeds == 1;
}

public sealed record EventSignup(int EventId, int PersonId, int Attendees, string? FoodNeeds);
public sealed record EventRegistration(bool Registered);

/// <summary>Reads the SQL date and time used by scheduled events, which has a space instead of a T.</summary>
public sealed class StaffApiDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        DateTime.TryParse(reader.GetString(), CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new JsonException("Invalid event date.");

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
}
