using My_Life_Admin.Data;
using Npgsql;

namespace MyLife_Admin.Tests.Data;

public class PostgresConnectionTests
{
    [Fact]
    public void FromUrl_FullAddress_ReadsAllParts()
    {
        var result = new NpgsqlConnectionStringBuilder(
            PostgresConnection.FromUrl("postgres://my%40user:p%3Aa%2Fss@db-host:6543/mylife?sslmode=require"));

        Assert.Equal("db-host", result.Host);
        Assert.Equal(6543, result.Port);
        Assert.Equal("mylife", result.Database);
        Assert.Equal("my@user", result.Username);
        Assert.Equal("p:a/ss", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void FromUrl_NoPort_UsesDefaultPort()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnection.FromUrl("postgresql://user:pw@host/db"));

        Assert.Equal(5432, result.Port);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("https://host/db")]
    [InlineData("Host=localhost;Database=db")]
    public void FromUrl_OtherFormat_Throws(string value)
    {
        Assert.Throws<InvalidOperationException>(() => PostgresConnection.FromUrl(value));
    }
}
