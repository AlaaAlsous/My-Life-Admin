using System.Web;
using Npgsql;

namespace My_Life_Admin.Data;

public static class PostgresConnection
{
    public static string FromUrl(string databaseUrl)
    {
        if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql"))
        {
            throw new InvalidOperationException(
                "DATABASE_URL must look like postgres://user:password@host:5432/database.");
        }

        var userInfo = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            GssEncryptionMode = GssEncryptionMode.Disable
        };

        var sslMode = HttpUtility.ParseQueryString(uri.Query)["sslmode"];
        if (!string.IsNullOrWhiteSpace(sslMode))
        {
            builder.SslMode = Enum.Parse<SslMode>(sslMode.Replace("-", ""), ignoreCase: true);
        }

        return builder.ConnectionString;
    }
}
