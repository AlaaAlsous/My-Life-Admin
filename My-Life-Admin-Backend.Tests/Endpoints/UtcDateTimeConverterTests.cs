using System.Text.Json;
using My_Life_Admin.Endpoints;

namespace MyLife_Admin.Tests.Endpoints;

public class UtcDateTimeConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new UtcDateTimeConverter() } };

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void Write_ValueFromDatabase_IsMarkedAsUtc(DateTimeKind kind)
    {
        DateTime? value = new DateTime(2027, 1, 13, 8, 51, 0, kind);

        Assert.Equal("\"2027-01-13T08:51:00Z\"", JsonSerializer.Serialize(value, Options));
    }

    [Fact]
    public void Write_LocalValue_IsConvertedToUtc()
    {
        var utc = new DateTime(2027, 7, 13, 8, 51, 0, DateTimeKind.Utc);

        Assert.Equal("\"2027-07-13T08:51:00Z\"", JsonSerializer.Serialize(utc.ToLocalTime(), Options));
    }

    [Fact]
    public void Read_ReturnsTheSameInstant()
    {
        var value = JsonSerializer.Deserialize<DateTime>("\"2027-01-13T08:51:00Z\"", Options);

        Assert.Equal(new DateTime(2027, 1, 13, 8, 51, 0, DateTimeKind.Utc), value.ToUniversalTime());
    }
}
