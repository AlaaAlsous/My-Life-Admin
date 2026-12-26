using System.Text.Json;
using System.Text.Json.Serialization;
using My_Life_Admin.Services;

namespace My_Life_Admin.Endpoints;

// The database returns UTC without a kind. Without the Z, browsers read the value as local time.
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(EventDates.ToUtc(value));
}
