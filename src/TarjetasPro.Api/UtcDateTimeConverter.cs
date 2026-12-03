using System.Text.Json;
using System.Text.Json.Serialization;

namespace TarjetasPro.Api;

/// <summary>
/// Todas las fechas se guardan en UTC. EF las devuelve sin «Kind», y sin zona el navegador las leería como hora local
/// (un día de diferencia). Al escribirlas se marcan como UTC («…Z»); al leerlas se respeta lo que mande el cliente.
/// </summary>
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Utc => value,
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
        writer.WriteStringValue(utc);
    }
}
